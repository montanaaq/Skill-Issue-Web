namespace SkillIssue.Modules.Teams;

public static class TeamErrorMessages
{
    public const string ApplicationUnavailable = "You cannot apply for this position.";
    public const string ApplicationAlreadyResolved = "This application can no longer be processed.";
    public const string LlmConfigurationInvalid = "LLM configuration is missing or invalid.";
    public const string LlmRequestRejected = "LLM API returned HTTP {0}.";
    public const string LlmResponseInvalid = "LLM API returned an invalid response.";
    public const string CandidateComparisonUnavailable =
        "This position has no pending applications available for comparison.";
    public const string CandidateComparisonTooLarge =
        "There are too many applications or too much text for AI comparison.";
    public const string CandidateComparisonChanged =
        "The applications or position changed. Refresh the project and try again.";
}
