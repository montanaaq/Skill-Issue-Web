using System.Globalization;
using FluentValidation;
using SkillIssue.Configuration;
using SkillIssue.Http;
using SkillIssue.Http.Errors;
using SkillIssue.Http.Middleware;
using SkillIssue.Http.Routing;
using SkillIssue.Modules.Admin.Repositories;
using SkillIssue.Modules.Teams.Repositories;
using SkillIssue.Modules.Teams.Services.Ai;
using SkillIssue.Modules.Users.Repositories;
using SkillIssue.Modules.Users.Services;

namespace SkillIssue;

internal static class Program
{
    private static async Task Main()
    {
        ValidatorOptions.Global.LanguageManager.Culture = new CultureInfo("en");

        using var cancellation = new CancellationTokenSource();
        Console.CancelKeyPress += (_, args) =>
        {
            args.Cancel = true;
            cancellation.Cancel();
        };

        DotNetEnv.Env.NoClobber().TraversePath().Load();
        var settings = AppSettings.FromEnvironment();
        await using var dataSource = DatabaseSettings.CreateDataSource(
            settings.DatabaseConnectionString
        );

        var userRepository = new UserRepository(dataSource);
        var sessionRepository = new SessionRepository(dataSource);
        var authService = new AuthService(userRepository, sessionRepository);

        using var httpClient = new HttpClient { Timeout = TimeSpan.FromSeconds(20) };
        var aiClient = new AiClient(
            httpClient,
            settings.LlmApiKey,
            settings.LlmEndpoint,
            settings.LlmModel
        );

        var router = new Router();
        router.MapPages();
        router.MapAdminApi(new AdminCatalogRepository(dataSource));
        router.MapUserApi(authService, userRepository);
        router.MapTeamsApi(
            new TeamRepository(dataSource),
            userRepository,
            new PositionSuggestionService(aiClient),
            new CandidateSuggestionService(aiClient),
            new MatchExplanationService(aiClient)
        );

        var staticFilesMiddleware = new StaticFilesMiddleware(
            Path.Combine(AppContext.BaseDirectory, "static")
        );
        var routingMiddleware = new RoutingMiddleware(router);
        var authenticationMiddleware = new AuthenticationMiddleware(authService);
        var csrfMiddleware = new CsrfMiddleware(new Uri(settings.Url));

        var pipeline = new MiddlewarePipeline()
            .Use(ErrorMiddleware.InvokeAsync)
            .Use(staticFilesMiddleware.InvokeAsync)
            .Use(csrfMiddleware.InvokeAsync)
            .Use(authenticationMiddleware.InvokeAsync)
            .Use(routingMiddleware.InvokeAsync)
            .Build(_ => throw new HttpException(ApiError.NotFound));

        var server = new HttpServer(settings.Url, pipeline);
        await server.RunAsync(cancellation.Token);
    }
}
