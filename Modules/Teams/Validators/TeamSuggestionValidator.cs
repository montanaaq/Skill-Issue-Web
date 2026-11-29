using SkillIssue.Modules.Teams.Models;

namespace SkillIssue.Modules.Teams.Validators;

internal sealed class TeamSuggestionValidator
{
    private readonly CreateTeamRequestValidator _draftValidator = new();

    public async Task<bool> IsValidAsync(
        SuggestTeamRequest request,
        TeamSuggestion suggestion,
        TeamCatalog catalog,
        CancellationToken cancellationToken
    )
    {
        if (suggestion.Positions is { Length: 0 })
        {
            return suggestion.Question?.Trim() is { Length: > 0 and <= 500 }
                && suggestion.Language is [>= 'a' and <= 'z', >= 'a' and <= 'z'];
        }

        var draft = new CreateTeamRequest
        {
            Name = request.Name,
            Description = request.Description,
            Positions = suggestion.Positions,
        };
        var validation = await _draftValidator.ValidateAsync(draft, cancellationToken);
        if (!validation.IsValid || suggestion.Question != "" || suggestion.Language != "")
        {
            return false;
        }

        var categoryIds = catalog.Categories.Select(category => category.Id).ToHashSet();
        var skillIds = catalog.Skills.Select(skill => skill.Id).ToHashSet();

        return draft.Positions!.All(position =>
            !position.IncludeCaptain
            && categoryIds.Contains(position.CategoryId)
            && position.Skills!.All(skill => skillIds.Contains(skill.SkillId))
        );
    }
}
