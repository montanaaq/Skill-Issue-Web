using System.Net;
using System.Text.Json;
using FluentValidation;
using SkillIssue.Http;
using SkillIssue.Http.Errors;
using SkillIssue.Modules.Teams.Models;
using SkillIssue.Modules.Teams.Repositories;
using SkillIssue.Modules.Teams.Services.Ai;
using SkillIssue.Modules.Teams.Validators;
using SkillIssue.Modules.Users.Repositories;
using SkillIssue.Templates;

namespace SkillIssue.Modules.Teams;

public sealed class TeamController(
    ITeamRepository repository,
    IUserRepository userRepository,
    PositionSuggestionService positionSuggestions,
    CandidateSuggestionService candidateSuggestions,
    MatchExplanationService matchExplanations
)
{
    private const int DefaultResultLimit = 12;
    private const int MaxResultLimit = 50;
    private readonly CreateTeamRequestValidator _validator = new();
    private readonly CreateApplicationRequestValidator _applicationValidator = new();
    private readonly SuggestTeamRequestValidator _suggestRequestValidator = new();
    private readonly TeamSuggestionValidator _suggestionValidator = new();

    private static int ReadResultLimit(RequestContext context, string parameterName)
    {
        string? value = context.Request.QueryString[parameterName];
        if (value is null)
        {
            return DefaultResultLimit;
        }

        if (!int.TryParse(value, out int limit) || limit is < 1 or > MaxResultLimit)
        {
            throw new HttpException(ApiError.BadRequest);
        }

        return limit;
    }

    public async Task DeleteAsync(RequestContext context)
    {
        var user = context.AuthenticatedUser;
        if (!int.TryParse(context.RouteValues["teamId"], out int teamId) || teamId <= 0)
        {
            throw new HttpException(ApiError.BadRequest);
        }

        if (!await repository.DeleteAsync(teamId, user.Id, context.CancellationToken))
        {
            throw new HttpException(ApiError.NotFound);
        }

        context.Response.StatusCode = (int)HttpStatusCode.NoContent;
    }

    public async Task DeletePositionAsync(RequestContext context)
    {
        var user = context.AuthenticatedUser;
        if (
            !int.TryParse(context.RouteValues["teamId"], out int teamId)
            || teamId <= 0
            || !int.TryParse(context.RouteValues["positionId"], out int positionId)
            || positionId <= 0
        )
        {
            throw new HttpException(ApiError.BadRequest);
        }

        if (
            !await repository.DeletePositionAsync(
                teamId,
                positionId,
                user.Id,
                context.CancellationToken
            )
        )
        {
            throw new HttpException(ApiError.NotFound);
        }

        context.Response.StatusCode = (int)HttpStatusCode.NoContent;
    }

    public async Task RemoveMemberAsync(RequestContext context)
    {
        var user = context.AuthenticatedUser;
        if (
            !int.TryParse(context.RouteValues["teamId"], out int teamId)
            || teamId <= 0
            || !int.TryParse(context.RouteValues["memberId"], out int memberId)
            || memberId <= 0
        )
        {
            throw new HttpException(ApiError.BadRequest);
        }

        if (
            !await repository.RemoveMemberAsync(
                teamId,
                memberId,
                user.Id,
                context.CancellationToken
            )
        )
        {
            throw new HttpException(ApiError.NotFound);
        }

        context.Response.StatusCode = (int)HttpStatusCode.NoContent;
    }

    public async Task MyProjectsAsync(RequestContext context)
    {
        var user = context.AuthenticatedUser;
        var projects = await repository.GetMyProjectsAsync(user.Id, context.CancellationToken);
        await context.WriteJsonAsync(
            JsonSerializer.SerializeToElement(projects, JsonSerializerOptions.Web)
        );
    }

    public async Task ProjectAsync(RequestContext context)
    {
        var user = context.AuthenticatedUser;
        if (!int.TryParse(context.RouteValues["teamId"], out int teamId) || teamId <= 0)
        {
            throw new HttpException(ApiError.BadRequest);
        }

        var project =
            await repository.GetProjectAsync(teamId, user.Id, context.CancellationToken)
            ?? throw new HttpException(ApiError.NotFound);
        await context.WriteJsonAsync(
            JsonSerializer.SerializeToElement(project, JsonSerializerOptions.Web)
        );
    }

    public async Task SuggestCandidateAsync(RequestContext context)
    {
        var user = context.AuthenticatedUser;
        if (
            !int.TryParse(context.RouteValues["teamId"], out int teamId)
            || teamId <= 0
            || !int.TryParse(context.RouteValues["positionId"], out int positionId)
            || positionId <= 0
        )
        {
            throw new HttpException(ApiError.BadRequest);
        }

        var project =
            await repository.GetProjectAsync(teamId, user.Id, context.CancellationToken)
            ?? throw new HttpException(ApiError.NotFound);
        var incoming = project.IncomingApplications ?? throw new HttpException(ApiError.Forbidden);
        var position =
            project.Positions.FirstOrDefault(position => position.Id == positionId)
            ?? throw new HttpException(ApiError.NotFound);
        var applications = incoming
            .Where(application =>
                application.PositionId == positionId
                && application.Status == "pending"
                && application.CanAccept
            )
            .ToArray();
        if (position.Status != "Open" || applications.Length == 0)
        {
            throw new HttpException(
                ApiError.Conflict,
                TeamErrorMessages.CandidateComparisonUnavailable
            );
        }

        var suggestion = await candidateSuggestions.SuggestAsync(
            project,
            position,
            applications,
            context.CancellationToken
        );

        await userRepository.IncrementLlmRequestsUsedAsync(user.Id, context.CancellationToken);
        var latest =
            await repository.GetProjectAsync(teamId, user.Id, context.CancellationToken)
            ?? throw new HttpException(ApiError.NotFound);
        var latestIncoming =
            latest.IncomingApplications ?? throw new HttpException(ApiError.Forbidden);
        if (
            latest.Positions.FirstOrDefault(position => position.Id == positionId)?.Status != "Open"
            || !applications
                .Select(application => application.Id)
                .ToHashSet()
                .SetEquals(
                    latestIncoming
                        .Where(application =>
                            application.PositionId == positionId
                            && application.Status == "pending"
                            && application.CanAccept
                        )
                        .Select(application => application.Id)
                )
        )
        {
            throw new HttpException(
                ApiError.Conflict,
                TeamErrorMessages.CandidateComparisonChanged
            );
        }

        await context.WriteJsonAsync(
            new
            {
                recommendedApplicationId = suggestion.RecommendedApplicationId,
                reason = suggestion.Reason,
                candidates = suggestion.Candidates!.Select(comparison =>
                {
                    var application = applications.First(application =>
                        application.Id == comparison.ApplicationId
                    );
                    return new
                    {
                        applicationId = comparison.ApplicationId,
                        applicantName = application.ApplicantName,
                        explanation = comparison.Explanation,
                        match = JsonSerializer.SerializeToElement(
                            application.Match,
                            JsonSerializerOptions.Web
                        ),
                    };
                }),
            }
        );
    }

    public async Task CatalogAsync(RequestContext context)
    {
        var catalog = await repository.GetCatalogAsync(context.CancellationToken);
        await context.WriteJsonAsync(
            new
            {
                skills = catalog.Skills.Select(skill => new
                {
                    id = skill.Id,
                    name = skill.Name,
                    categoryId = skill.CategoryId,
                    relatedSkillIds = skill.RelatedSkillIds,
                }),
                categories = catalog.Categories.Select(category => new
                {
                    id = category.Id,
                    name = category.Name,
                }),
            }
        );
    }

    public async Task SearchProjectsAsync(RequestContext context)
    {
        int pageSize = ReadResultLimit(context, "pageSize");
        var request = await context.ReadJsonAsync<SearchProjectsRequest>();
        if (
            request.SkillIds is not { } skillIds
            || skillIds.Any(id => id <= 0)
            || request.Before is <= 0
        )
        {
            throw new HttpException(ApiError.BadRequest);
        }

        var teams = await repository.SearchAsync(
            skillIds.Distinct().ToArray(),
            request.Before ?? int.MaxValue,
            context.User?.Id,
            pageSize + 1,
            context.CancellationToken,
            matchAnySkill: true
        );
        string html = await TemplateEngine.RenderAsync(
            "components/ProjectResults.html",
            new ProjectResultsData(
                IsSignedIn: context.User is not null,
                HasProjects: teams.Count > 0,
                Projects: teams.Take(pageSize).ToArray()
            ),
            context.CancellationToken
        );
        int? nextBefore = teams.Count > pageSize ? teams[pageSize - 1].Id : null;
        await context.WriteJsonAsync(new { html, nextBefore });
    }

    public async Task CreateAsync(RequestContext context)
    {
        var user = context.AuthenticatedUser;
        var request = await context.ReadJsonAsync<CreateTeamRequest>();

        await _validator.ValidateAndThrowAsync(request, context.CancellationToken);
        int teamId =
            await repository.CreateAsync(user.Id, request, context.CancellationToken)
            ?? throw new HttpException(ApiError.BadRequest);

        await context.WriteJsonAsync(new { teamId }, HttpStatusCode.Created);
    }

    public async Task SuggestAsync(RequestContext context)
    {
        var user = context.AuthenticatedUser;
        var body = await context.ReadJsonAsync<SuggestTeamRequest>();
        var request = new SuggestTeamRequest(body.Name?.Trim(), body.Description?.Trim());
        var validation = await _suggestRequestValidator.ValidateAsync(
            request,
            context.CancellationToken
        );
        if (!validation.IsValid)
        {
            throw new HttpException(ApiError.BadRequest);
        }

        var catalog = await repository.GetCatalogAsync(context.CancellationToken);
        var suggestion = await positionSuggestions.SuggestAsync(
            request.Name!,
            request.Description!,
            catalog,
            context.CancellationToken
        );
        if (
            !await _suggestionValidator.IsValidAsync(
                request,
                suggestion,
                catalog,
                context.CancellationToken
            )
        )
        {
            Console.Error.WriteLine(TeamErrorMessages.LlmResponseInvalid);
            throw new HttpException(ApiError.ProjectAiUnavailable);
        }

        await userRepository.IncrementLlmRequestsUsedAsync(user.Id, context.CancellationToken);
        if (suggestion.Positions is { Length: 0 })
        {
            await context.WriteJsonAsync(
                new { question = suggestion.Question?.Trim(), language = suggestion.Language }
            );
            return;
        }

        await context.WriteJsonAsync(
            new
            {
                positions = JsonSerializer.SerializeToElement(
                    suggestion.Positions,
                    JsonSerializerOptions.Web
                ),
            }
        );
    }

    public async Task RecommendationsAsync(RequestContext context)
    {
        var user = context.AuthenticatedUser;
        int limit = ReadResultLimit(context, "limit");
        var projects = await repository.GetRecommendationsAsync(
            user.Id,
            null,
            limit,
            context.CancellationToken
        );
        bool hasSkills = projects.Length > 0;
        if (!hasSkills)
        {
            var profile = await userRepository.GetProfileAsync(user.Id, context.CancellationToken);
            hasSkills = profile.GetProperty("skillIds").GetArrayLength() > 0;
        }

        await context.WriteJsonAsync(
            new
            {
                hasSkills,
                projects = JsonSerializer.SerializeToElement(projects, JsonSerializerOptions.Web),
            }
        );
    }

    public async Task ExplainRecommendationAsync(RequestContext context)
    {
        var user = context.AuthenticatedUser;
        if (!int.TryParse(context.RouteValues["positionId"], out int positionId) || positionId <= 0)
        {
            throw new HttpException(ApiError.BadRequest);
        }

        var projects = await repository.GetRecommendationsAsync(
            user.Id,
            positionId,
            1,
            context.CancellationToken
        );
        var project = projects.FirstOrDefault() ?? throw new HttpException(ApiError.NotFound);
        string explanation = await matchExplanations.ExplainAsync(
            project,
            context.CancellationToken
        );
        await userRepository.IncrementLlmRequestsUsedAsync(user.Id, context.CancellationToken);
        await context.WriteJsonAsync(new { explanation });
    }

    public async Task ApplyAsync(RequestContext context)
    {
        var user = context.AuthenticatedUser;
        var request = await context.ReadJsonAsync<CreateApplicationRequest>();
        _ = int.TryParse(context.RouteValues["teamId"], out int teamId);
        request.TeamId = teamId;

        await _applicationValidator.ValidateAndThrowAsync(request, context.CancellationToken);

        int applicationId =
            await repository.ApplyAsync(
                request.TeamId,
                request.PositionId,
                user.Id,
                request.CoverLetter?.Trim(),
                context.CancellationToken
            )
            ?? throw new HttpException(ApiError.Conflict, TeamErrorMessages.ApplicationUnavailable);

        await context.WriteJsonAsync(new { applicationId }, HttpStatusCode.Created);
    }

    public async Task ResolveApplicationAsync(RequestContext context)
    {
        var user = context.AuthenticatedUser;
        if (
            !int.TryParse(context.RouteValues["teamId"], out int teamId)
            || teamId <= 0
            || !int.TryParse(context.RouteValues["applicationId"], out int applicationId)
            || applicationId <= 0
        )
        {
            throw new HttpException(ApiError.BadRequest);
        }

        var request = await context.ReadJsonAsync<ResolveApplicationRequest>();
        bool accept = request.Decision switch
        {
            "accept" => true,
            "reject" => false,
            _ => throw new HttpException(ApiError.BadRequest),
        };
        bool resolved =
            await repository.ResolveApplicationAsync(
                teamId,
                applicationId,
                user.Id,
                accept,
                context.CancellationToken
            ) ?? throw new HttpException(ApiError.NotFound);
        if (!resolved)
        {
            throw new HttpException(
                ApiError.Conflict,
                TeamErrorMessages.ApplicationAlreadyResolved
            );
        }

        await context.WriteJsonAsync(new { applicationId });
    }
}
