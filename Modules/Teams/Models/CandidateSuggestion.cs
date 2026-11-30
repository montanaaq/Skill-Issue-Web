namespace SkillIssue.Modules.Teams.Models;

public sealed record CandidateSuggestion(
    int RecommendedApplicationId,
    string? Reason,
    CandidateComparison[]? Candidates
);

public sealed record CandidateComparison(int ApplicationId, string? Explanation);
