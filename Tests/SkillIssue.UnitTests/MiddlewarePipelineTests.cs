using SkillIssue.Http;
using Xunit;

namespace SkillIssue.UnitTests;

public sealed class MiddlewarePipelineTests
{
    private readonly RequestContext _context = new(null!, CancellationToken.None);
    private static readonly string[] _expectedExecutionOrder =
    [
        "first.before",
        "second.before",
        "endpoint",
        "second.after",
        "first.after",
    ];
    private static readonly string[] _expectedBlockedCalls = ["blocked"];
    private static readonly string[] _expectedUpdatedPipelineCalls =
    [
        "first",
        "endpoint",
        "first",
        "second",
        "endpoint",
    ];

    [Fact]
    public async Task ShouldInvokeTheEndpointWithoutMiddleware()
    {
        int calls = 0;
        var pipeline = new MiddlewarePipeline().Build(context =>
        {
            Assert.Same(_context, context);
            calls++;
            return Task.CompletedTask;
        });

        await pipeline(_context);

        Assert.Equal(1, calls);
    }

    [Fact]
    public async Task ShouldInvokeMiddlewareInRegistrationOrderAndUnwindInReverse()
    {
        var calls = new List<string>();
        var pipeline = new MiddlewarePipeline()
            .Use(
                async (context, next) =>
                {
                    Assert.Same(_context, context);
                    calls.Add("first.before");
                    await next(context);
                    calls.Add("first.after");
                }
            )
            .Use(
                async (context, next) =>
                {
                    Assert.Same(_context, context);
                    calls.Add("second.before");
                    await next(context);
                    calls.Add("second.after");
                }
            )
            .Build(context =>
            {
                Assert.Same(_context, context);
                calls.Add("endpoint");
                return Task.CompletedTask;
            });

        await pipeline(_context);

        Assert.Equal(_expectedExecutionOrder, calls);
    }

    [Fact]
    public async Task ShouldAllowMiddlewareToShortCircuitThePipeline()
    {
        var calls = new List<string>();
        var pipeline = new MiddlewarePipeline()
            .Use(
                (_, _) =>
                {
                    calls.Add("blocked");
                    return Task.CompletedTask;
                }
            )
            .Use(
                (context, next) =>
                {
                    calls.Add("next");
                    return next(context);
                }
            )
            .Build(_ =>
            {
                calls.Add("endpoint");
                return Task.CompletedTask;
            });

        await pipeline(_context);

        Assert.Equal(_expectedBlockedCalls, calls);
    }

    [Fact]
    public async Task ShouldAwaitTheEndpointBeforeCompletingMiddleware()
    {
        var completion = new TaskCompletionSource(
            TaskCreationOptions.RunContinuationsAsynchronously
        );
        bool middlewareCompleted = false;
        var pipeline = new MiddlewarePipeline()
            .Use(
                async (context, next) =>
                {
                    await next(context);
                    middlewareCompleted = true;
                }
            )
            .Build(_ => completion.Task);

        var execution = pipeline(_context);

        try
        {
            Assert.False(execution.IsCompleted);
            Assert.False(middlewareCompleted);
        }
        finally
        {
            completion.SetResult();
            await execution;
        }

        Assert.True(middlewareCompleted);
    }

    [Fact]
    public async Task ShouldPreserveEndpointExceptionsAndRunMiddlewareCleanup()
    {
        var expected = new InvalidOperationException("Endpoint failed.");
        bool cleanedUp = false;
        var pipeline = new MiddlewarePipeline()
            .Use(
                async (context, next) =>
                {
                    try
                    {
                        await next(context);
                    }
                    finally
                    {
                        cleanedUp = true;
                    }
                }
            )
            .Build(_ => Task.FromException(expected));

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            pipeline(_context)
        );

        Assert.Same(expected, exception);
        Assert.True(cleanedUp);
    }

    [Fact]
    public async Task ShouldPreserveMiddlewareExceptions()
    {
        var expected = new InvalidOperationException("Middleware failed.");
        bool endpointCalled = false;
        var pipeline = new MiddlewarePipeline()
            .Use((_, _) => throw expected)
            .Build(_ =>
            {
                endpointCalled = true;
                return Task.CompletedTask;
            });

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            pipeline(_context)
        );

        Assert.Same(expected, exception);
        Assert.False(endpointCalled);
    }

    [Fact]
    public async Task ShouldAllowOuterMiddlewareToHandleErrors()
    {
        var expected = new InvalidOperationException("Endpoint failed.");
        Exception? handled = null;
        var pipeline = new MiddlewarePipeline()
            .Use(
                async (context, next) =>
                {
                    try
                    {
                        await next(context);
                    }
                    catch (InvalidOperationException exception)
                    {
                        handled = exception;
                    }
                }
            )
            .Build(_ => Task.FromException(expected));

        await pipeline(_context);

        Assert.Same(expected, handled);
    }

    [Fact]
    public async Task ShouldForwardCancellationThroughTheRequestContext()
    {
        using var cancellation = new CancellationTokenSource();
        var context = new RequestContext(null!, cancellation.Token);
        var pipeline = new MiddlewarePipeline()
            .Use((request, next) => next(request))
            .Build(request =>
            {
                request.CancellationToken.ThrowIfCancellationRequested();
                return Task.CompletedTask;
            });
        cancellation.Cancel();

        var exception = await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            pipeline(context)
        );

        Assert.Equal(cancellation.Token, exception.CancellationToken);
    }

    [Fact]
    public async Task ShouldKeepBuiltPipelinesIndependentOfLaterRegistrations()
    {
        var calls = new List<string>();
        var builder = new MiddlewarePipeline();
        Task endpoint(RequestContext _)
        {
            calls.Add("endpoint");
            return Task.CompletedTask;
        }

        builder.Use(
            (context, next) =>
            {
                calls.Add("first");
                return next(context);
            }
        );

        var original = builder.Build(endpoint);

        builder.Use(
            (context, next) =>
            {
                calls.Add("second");
                return next(context);
            }
        );
        var updated = builder.Build(endpoint);

        await original(_context);
        await updated(_context);

        Assert.Equal(_expectedUpdatedPipelineCalls, calls);
    }
}
