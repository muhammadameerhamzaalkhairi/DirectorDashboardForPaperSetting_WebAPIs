using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using WebAPIs.Data;
using WebAPIs.Errors;
using WebAPIs.Services.AcademicImport;
using WebAPIs.Services.Archive;
using WebAPIs.Services.Auth;
using WebAPIs.Services.Common;
using WebAPIs.Services.Coverage;
using WebAPIs.Services.Datesheets;
using WebAPIs.Services.Director;
using WebAPIs.Services.Exams;
using WebAPIs.Services.Notifications;
using WebAPIs.Services.Planning;
using WebAPIs.Services.Printing;
using WebAPIs.Services.Profiles;
using WebAPIs.Services.Reviews;
using WebAPIs.Services.Similarity;
using WebAPIs.Services.Staff;
using WebAPIs.Services.Workspace;

var builder = WebApplication.CreateBuilder(args);

// * Read the database connection string from app configuration
// ! The API must not start without a configured database connection
string? connectionString = builder.Configuration.GetConnectionString("BiitDatabase");
if (string.IsNullOrWhiteSpace(connectionString))
{
    throw new InvalidOperationException("Connection string 'BiitDatabase' is missing from configuration.");
}

// * Register the Database First context (BIIT_FYP_PaperSetting on LocalDB, Windows authentication)
builder.Services.AddDbContext<BiitDbContext>(options => options.UseSqlServer(connectionString));

// * Global error handling: one handler turns exceptions into ErrorResponse bodies
builder.Services.AddExceptionHandler<GlobalExceptionHandler>();
builder.Services.AddProblemDetails();

// * Session sign-in through the X-Session-Id header
// ? SessionStore is a singleton because sessions live in memory for the life of the API process
builder.Services.AddSingleton<SessionStore>();
builder.Services.AddSingleton<PasswordVerifier>();
builder.Services.AddAuthentication(SessionAuthenticationHandler.SchemeName)
    .AddScheme<Microsoft.AspNetCore.Authentication.AuthenticationSchemeOptions, SessionAuthenticationHandler>(
        SessionAuthenticationHandler.SchemeName, options => { });

// ! Every endpoint requires a signed-in user unless it is marked [AllowAnonymous]
builder.Services.AddAuthorization(options =>
{
    options.FallbackPolicy = new AuthorizationPolicyBuilder()
        .RequireAuthenticatedUser()
        .Build();
});

// * Browser access for the Flutter web app (used only in Development, see below)
// ? Chrome runs the app on another localhost port, which counts as a different origin
const string localWebAppPolicy = "LocalWebApp";
builder.Services.AddCors(options =>
{
    options.AddPolicy(localWebAppPolicy, policy =>
    {
        // ! Only pages served from this computer (localhost, 127.0.0.1)
        policy.SetIsOriginAllowed(origin => Uri.TryCreate(origin, UriKind.Absolute, out Uri? uri) && uri.IsLoopback)
            .AllowAnyHeader()
            .AllowAnyMethod();
    });
});

// * Feature services
builder.Services.AddScoped<AuthService>();

// * Staff, roles, delegations and profiles
builder.Services.AddScoped<StaffDirectoryService>();
builder.Services.AddScoped<RoleGrantService>();
builder.Services.AddScoped<DelegationService>();
builder.Services.AddScoped<ProfileService>();

// * Midterm and Final planning (setters and CLOs)
builder.Services.AddScoped<PlanningService>();

// * Section coverage, common topics and the drafting gate
builder.Services.AddScoped<CoverageService>();

// * Paper workspace (drafts, questions, order, Trash, images)
builder.Services.AddScoped<QuestionValidator>();
builder.Services.AddScoped<PaperWorkspaceService>();

// * Archive reuse and similarity (exact in SQL; wording/meaning by the local MiniLM model in a background worker)
builder.Services.AddScoped<ArchiveService>();
builder.Services.AddSingleton<TextEmbeddingService>();
builder.Services.AddSingleton<SimilarityWorkerSignal>();
builder.Services.AddScoped<SimilarityService>();
builder.Services.AddHostedService<SemanticSimilarityWorker>();

// * Submission and review
builder.Services.AddScoped<DirectorAuthority>();
builder.Services.AddScoped<SubmissionService>();
builder.Services.AddScoped<ReviewService>();

// * Approved-paper PDF and sealed receipt
builder.Services.AddSingleton<ApprovedPaperPdfBuilder>();
builder.Services.AddScoped<PrintService>();
builder.Services.AddScoped<ReceiptService>();

// * Notifications: stored in NOTIFICATION, pushed live over SignalR, deadline reminders on a timer
builder.Services.AddSignalR();
builder.Services.AddSingleton<NotificationSignal>();
builder.Services.AddScoped<NotificationService>();
builder.Services.AddHostedService<NotificationDispatcher>();
builder.Services.AddHostedService<DeadlineReminderJob>();

// * Shared services: Pakistan/UTC time convention and file storage
builder.Services.AddSingleton<AppTimeZone>();
builder.Services.AddSingleton<FileStorageService>();

// * Academic workbook preview and publish (previews live in memory until published, discarded or expired)
builder.Services.AddSingleton<AcademicPreviewStore>();
builder.Services.AddSingleton<AcademicWorkbookReader>();
builder.Services.AddSingleton<AcademicWorkbookValidator>();
builder.Services.AddSingleton<AcademicPublishPayloadBuilder>();
builder.Services.AddScoped<AcademicImportService>();

// * Datesheet preview and Confirm & Set Current; current exam for every role
builder.Services.AddSingleton<DatesheetPreviewStore>();
builder.Services.AddSingleton<DatesheetReader>();
builder.Services.AddScoped<DatesheetService>();
builder.Services.AddScoped<CurrentExamService>();

// * Controllers return the shared ErrorResponse shape for validation failures
builder.Services.AddControllers()
    .ConfigureApiBehaviorOptions(options =>
    {
        options.InvalidModelStateResponseFactory = ErrorResponseWriter.CreateValidationErrorResult;

        // ? Leave empty 4xx results (such as 415) to UseStatusCodePages so they also use ErrorResponse
        options.SuppressMapClientErrors = true;
    });

// ? OpenAPI document is served in Development at /openapi/v1.json
builder.Services.AddOpenApi();

var app = builder.Build();

// * Turn unhandled exceptions and empty 4xx responses into ErrorResponse bodies
app.UseExceptionHandler();
app.UseStatusCodePages(ErrorResponseWriter.WriteStatusCodeErrorAsync);

if (app.Environment.IsDevelopment())
{
    // ? The OpenAPI document is public in Development so tools can read it
    app.MapOpenApi().AllowAnonymous();
}

// ! CORS is opened for local development only and must come before authentication,
// ! because the browser's preflight request carries no session
if (app.Environment.IsDevelopment())
{
    app.UseCors(localWebAppPolicy);
}

app.UseHttpsRedirection();

app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();

// ! The hub requires a signed-in user like every other endpoint
app.MapHub<NotificationHub>(NotificationHub.Path);

app.Run();
