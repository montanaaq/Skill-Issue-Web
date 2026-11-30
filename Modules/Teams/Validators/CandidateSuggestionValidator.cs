using SkillIssue.Modules.Teams.Models;

namespace SkillIssue.Modules.Teams.Validators;

internal sealed class CandidateSuggestionValidator
{
    public bool IsValid(CandidateSuggestion suggestion, IncomingApplication[] applications)
    {
        var applicationIds = applications.Select(application => application.Id).ToHashSet();

        return applicationIds.Contains(suggestion.RecommendedApplicationId)
            && !string.IsNullOrWhiteSpace(suggestion.Reason)
            && suggestion.Reason.Length <= 1500
            && suggestion.Candidates is { } candidates
            && candidates.Length == applications.Length
            && candidates.All(candidate =>
                candidate is not null
                && !string.IsNullOrWhiteSpace(candidate.Explanation)
                && candidate.Explanation.Length <= 1000
            )
            && applicationIds.SetEquals(candidates.Select(candidate => candidate.ApplicationId));
    }
}
