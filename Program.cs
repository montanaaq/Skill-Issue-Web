using System.Globalization;
using FluentValidation;
using Npgsql;
using SkillIssue.Configuration;
using SkillIssue.Http;
using SkillIssue.Http.Errors;
using SkillIssue.Http.Middleware;
using SkillIssue.Http.Routing;
using SkillIssue.Modules.Admin.Repositories;
using SkillIssue.Modules.Teams.Repositories;
using SkillIssue.Modules.Teams.Services;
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

        using var httpClient = new HttpClient { Timeout = TimeSpan.FromSeconds(20) };
        var server = new HttpServer(settings.Url, CreatePipeline(settings, dataSource, httpClient));
        await server.RunAsync(cancellation.Token);
    }

    internal static RequestDelegate CreatePipeline(
        AppSettings settings,
        NpgsqlDataSource dataSource,
        HttpClient httpClient
    )
    {
        var userRepository = new UserRepository(dataSource);
        var sessionRepository = new SessionRepository(dataSource);
        var authService = new AuthService(userRepository, sessionRepository);

        var aiClient = new AiClient(
            httpClient,
            settings.LlmApiKey,
            settings.LlmEndpoint,
            settings.LlmModel
        );

        var router = new Router();
        var catalogCache = new TeamCatalogCache(dataSource);
        router.MapPages();
        router.MapAdminApi(new AdminCatalogRepository(dataSource, catalogCache));
        router.MapUserApi(authService, userRepository);
        router.MapTeamsApi(
            new TeamRepository(dataSource, catalogCache),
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

        return new MiddlewarePipeline()
            .Use(ErrorMiddleware.InvokeAsync)
            .Use(staticFilesMiddleware.InvokeAsync)
            .Use(csrfMiddleware.InvokeAsync)
            .Use(authenticationMiddleware.InvokeAsync)
            .Use(routingMiddleware.InvokeAsync)
            .Build(_ => throw new HttpException(ApiError.NotFound));
    }
}
