using SkillIssue.Modules.Admin;
using SkillIssue.Modules.Admin.Repositories;
using SkillIssue.Modules.Teams;
using SkillIssue.Modules.Teams.Repositories;
using SkillIssue.Modules.Teams.Services.Ai;
using SkillIssue.Modules.Users;
using SkillIssue.Modules.Users.Models;
using SkillIssue.Modules.Users.Repositories;
using SkillIssue.Modules.Users.Services;

namespace SkillIssue.Http.Routing;

internal static class RouteMappings
{
    private static readonly UserRole[] _publicRoles =
    [
        UserRole.Guest,
        UserRole.User,
        UserRole.Admin,
    ];

    public static void MapPages(this Router router)
    {
        router.Map("GET", "/", PagesController.HomeAsync, _publicRoles);
        router.Map("GET", "/projects", PagesController.ProjectsAsync, _publicRoles);
        router.Map("GET", "/signin", PagesController.SignInAsync, _publicRoles);
        router.Map("GET", "/signup", PagesController.SignUpAsync, _publicRoles);

        router.Map("GET", "/profile", PagesController.ProfileAsync);
        router.Map("GET", "/my-projects", PagesController.MyProjectsAsync);
        router.Map("GET", "/my-projects/{teamId}", PagesController.ProjectAsync);
        router.Map("GET", "/admin", PagesController.AdminAsync, UserRole.Admin);
    }

    public static void MapAdminApi(this Router router, AdminCatalogRepository repository)
    {
        var admin = new AdminController(repository);

        router.Map("GET", "/api/admin/catalog", admin.CatalogAsync, UserRole.Admin);
        router.Map(
            "POST",
            "/api/admin/catalog/skills/{id}",
            context => admin.UpdateCatalogItemAsync(context, "skills"),
            UserRole.Admin
        );
        router.Map(
            "POST",
            "/api/admin/catalog/position-categories/{id}",
            context => admin.UpdateCatalogItemAsync(context, "position-categories"),
            UserRole.Admin
        );
    }

    public static void MapUserApi(
        this Router router,
        IAuthService authService,
        IUserRepository repository
    )
    {
        var users = new UserController(authService, repository);

        router.Map("POST", "/api/user/signin", users.SignInAsync, _publicRoles);
        router.Map("POST", "/api/user/signup", users.SignUpAsync, _publicRoles);
        router.Map("POST", "/api/user/signout", users.SignOutAsync, _publicRoles);
        router.Map("GET", "/api/user/me", users.MeAsync);
        router.Map("GET", "/api/user/profile", users.ProfileAsync);
        router.Map("POST", "/api/user/skills", users.SaveSkillsAsync);
        router.Map("POST", "/api/user/social-links", users.SaveSocialLinksAsync);
    }

    public static void MapTeamsApi(
        this Router router,
        ITeamRepository repository,
        IUserRepository userRepository,
        PositionSuggestionService positionSuggestions,
        CandidateSuggestionService candidateSuggestions,
        MatchExplanationService matchExplanations
    )
    {
        var teams = new TeamController(
            repository,
            userRepository,
            positionSuggestions,
            candidateSuggestions,
            matchExplanations
        );

        router.Map("GET", "/api/teams/catalog", teams.CatalogAsync, _publicRoles);
        router.Map("GET", "/api/teams/mine", teams.MyProjectsAsync);
        router.Map("GET", "/api/teams/{teamId}", teams.ProjectAsync);
        router.Map(
            "POST",
            "/api/teams/{teamId}/positions/{positionId}/candidate-suggestion",
            teams.SuggestCandidateAsync
        );
        router.Map("POST", "/api/teams/search", teams.SearchProjectsAsync, _publicRoles);
        router.Map("POST", "/api/teams/suggest", teams.SuggestAsync);
        router.Map("GET", "/api/teams/recommendations", teams.RecommendationsAsync);
        router.Map(
            "POST",
            "/api/teams/recommendations/{positionId}/explanation",
            teams.ExplainRecommendationAsync
        );
        router.Map("POST", "/api/teams", teams.CreateAsync);
        router.Map("DELETE", "/api/teams/{teamId}", teams.DeleteAsync);
        router.Map(
            "DELETE",
            "/api/teams/{teamId}/positions/{positionId}",
            teams.DeletePositionAsync
        );
        router.Map("DELETE", "/api/teams/{teamId}/members/{memberId}", teams.RemoveMemberAsync);
        router.Map("POST", "/api/teams/{teamId}/applications", teams.ApplyAsync);
        router.Map(
            "POST",
            "/api/teams/{teamId}/applications/{applicationId}",
            teams.ResolveApplicationAsync
        );
    }
}
