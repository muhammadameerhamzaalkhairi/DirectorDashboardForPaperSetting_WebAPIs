namespace WebAPIs.Errors;

// ? Stable error codes the frontend can check instead of parsing messages.
public static class ErrorCodes
{
    public const string ValidationFailed = "VALIDATION_FAILED";
    public const string InvalidCredentials = "INVALID_CREDENTIALS";
    public const string SignInRequired = "SIGN_IN_REQUIRED";
    public const string Forbidden = "FORBIDDEN";
    public const string NoActiveRole = "NO_ACTIVE_ROLE";
    public const string NotFound = "NOT_FOUND";
    public const string MethodNotAllowed = "METHOD_NOT_ALLOWED";
    public const string UnsupportedMediaType = "UNSUPPORTED_MEDIA_TYPE";
    public const string Conflict = "CONFLICT";
    public const string RequestRejected = "REQUEST_REJECTED";
    public const string PreviewHasErrors = "PREVIEW_HAS_ERRORS";
    public const string AlreadyPublished = "ALREADY_PUBLISHED";
    public const string PublishFailed = "PUBLISH_FAILED";
    public const string DraftingBlocked = "DRAFTING_BLOCKED";
    public const string VersionConflict = "VERSION_CONFLICT";
    public const string StaleReport = "STALE_REPORT";
    public const string SubmissionBlocked = "SUBMISSION_BLOCKED";
    public const string SimilarityUnavailable = "SIMILARITY_UNAVAILABLE";
    public const string ServerError = "SERVER_ERROR";
}
