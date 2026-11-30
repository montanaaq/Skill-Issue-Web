namespace SkillIssue.Http.Errors;

public static class ErrorMessages
{
    public const string AuthenticatedUserMissing =
        "An authenticated user is required in this request context.";
    public const string ValidationFailed = "Check the highlighted fields.";
    public const string RequiredField = "This field is required.";
    public const string InvalidField = "Enter a valid value.";
    public const string InvalidSkills = "Choose valid skills.";
    public const string ConnectionClosed = "The client disconnected before the response completed.";
    public const string RequestProcessingFailed = "HTTP request failed";
    public const string ResponseWriteFailed = "Failed to complete the HTTP response";
    public const string ResponseCloseFailed = "Failed to close the HTTP response";
    public const string InvalidRouteTemplate =
        "Route templates must start with / and cannot contain ? or #.";
    public const string DuplicateRoute = "The route is already registered.";
    public const string InvalidCredentials = "Incorrect email or password.";
    public const string EmailAlreadyExists = "This email is already registered.";
    public const string ApplicationUnavailable = "You cannot apply for this position.";
    public const string ApplicationAlreadyResolved = "This application can no longer be processed.";
    public const string MissingDatabaseJson = "The database query did not return a JSON value.";
    public const string ProjectAiUnavailable = "AI assistance is unavailable. Try again later.";
    public const string LlmConfigurationInvalid = "LLM configuration is missing or invalid.";
    public const string LlmRequestRejected = "LLM API returned HTTP {0}.";
    public const string LlmResponseInvalid = "LLM API returned an invalid response.";
}
