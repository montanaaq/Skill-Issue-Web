namespace SkillIssue.Http.Errors;

public static class ErrorMessages
{
    public const string RequestTimeout = "Request timed out. Try again.";
    public const string PayloadTooLarge = "Request body is too large.";
    public const string AuthenticatedUserMissing =
        "An authenticated user is required in this request context.";
    public const string ValidationFailed = "Check the highlighted fields.";
    public const string RequiredField = "This field is required.";
    public const string InvalidField = "Enter a valid value.";
    public const string ConnectionClosed = "The client disconnected before the response completed.";
    public const string RequestProcessingFailed = "HTTP request failed";
    public const string ResponseWriteFailed = "Failed to complete the HTTP response";
    public const string ResponseCloseFailed = "Failed to close the HTTP response";
    public const string InvalidRouteTemplate =
        "Route templates must start with / and cannot contain ? or #.";
    public const string DuplicateRoute = "The route is already registered.";
}
