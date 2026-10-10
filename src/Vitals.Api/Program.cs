using Vitals.Api.Admin;
using Vitals.Api.Audit;
using Vitals.Api.Auth;
using Vitals.Api.Endpoints;
using Vitals.Api.Exports;
using Vitals.Api.Hosting;
using Vitals.Api.Http;
using Vitals.Api.Reminders;
using Vitals.Api.Search;
using Vitals.Api.Users;
using Vitals.Core;
using Vitals.Export;
using Vitals.Export.OnCall;

// While the build writes the OpenAPI document, no hosting startup runs (the launch profile's SpaProxy among them).
var builder = WebApplication.CreateBuilder(BuildTimeDocument.HostArguments(args));

// Auth registers the signed-in ICurrentUser, so it comes before the database and the domain services.
builder.AddVitalsAuth();
builder.AddVitalsDatabase();
builder.AddVitalsStorage();
builder.AddVitalsSearch();

builder.Services.ConfigureHttpJsonOptions(options => options.SerializerOptions.Converters.Add(VitalsJson.CreateEnumConverter()));
builder.Services.AddVitalsOpenApi();
builder.Services.AddProblemDetails();
builder.Services.AddVitalsRequestLimits();
builder.Services.AddVitalsProxies(builder.Configuration);
builder.Services.AddVitalsSpa();
builder.Services.AddScoped<UserAdministration>();
builder.Services.AddScoped<UserActivity>();
builder.Services.AddScoped<AdminOverview>();
builder.Services.AddScoped<SignInStatus>();
builder.Services.AddScoped<AuditNames>();
builder.Services.AddScoped<AuditLog>();
builder.Services.AddScoped<RecordHistory>();
builder.Services.AddScoped<AuditCsv>();
builder.Services.AddSingleton<ServerReadiness>();
builder.Services.AddSingleton<IExportRenderer, ExportRenderer>();
builder.Services.AddSingleton<IOnCallRenderer, OnCallRenderer>();
builder.Services.AddScoped<BulkExportQueue>();
builder.Services.AddSingleton<BulkExportFiles>();
builder.Services.AddSingleton<BulkExportWorker>();
builder.Services.AddSingleton<ReminderJob>();
builder.Services.AddSingleton<AuditCleanupJob>();
if (!BuildTimeDocument.IsGenerating)
{
    builder.Services.AddHostedService(services => services.GetRequiredService<BulkExportWorker>());
    builder.Services.AddHostedService(services => services.GetRequiredService<ReminderJob>());
    builder.Services.AddHostedService(services => services.GetRequiredService<AuditCleanupJob>());
    builder.Services.AddHostedService<BulkExportSweeper>();
    builder.Services.AddHostedService<AttachmentMoveService>();
}

var app = builder.Build();

if (!BuildTimeDocument.IsGenerating)
{
    await app.InitializeVitalsAsync();
}

// The proxies' forwarded headers come first, so everything after sees the scheme and client address they saw.
app.UseVitalsForwardedHeaders();
app.UseVitalsSecurityHeaders();

// Development gets the developer exception page and plain HTTP (the Angular dev server's proxy talks to the API over
// HTTP); everywhere else unhandled errors become ProblemDetails without details, and HTTPS is required (spec 6).
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler();
    app.UseHsts();

    // A load balancer's probe over plain HTTP gets the server's state, never a redirect it would count as down.
    app.UseWhen(context => !context.Request.Path.StartsWithSegments("/api/v1/health"), branch => branch.UseHttpsRedirection());
}

app.UseStatusCodePages();
app.UseVitalsSpaFiles();
app.UseEntraSettings();
app.UseAuthentication();
app.UseApiReferenceGate();
app.UseVitalsRequestLimits();
app.UseAuthorization();
app.UseVitalsAntiforgery();

app.MapApiReference();

// Every endpoint needs at least CanRead and, for POST, PUT and DELETE, the antiforgery token (checked by
// UseVitalsAntiforgery before the body is read). Health, the token
// itself and login are open to anonymous users.
var api = app.MapGroup("/api/v1")
    .WithMetadata(new VitalsApiEndpoint())
    .RequireAuthorization(Policies.CanRead)
    .DocumentProblems();

api.MapSystemEndpoints();
api.MapAuthEndpoints();
api.MapUserEndpoints();
api.MapSystemRecordEndpoints();
api.MapRecordEndpoints();
api.MapComponentEndpoints();
api.MapTemplateEndpoints();
api.MapKnowledgeEndpoints();
api.MapReviewEndpoints();
api.MapLinkEndpoints();
api.MapReferenceDataEndpoints();
api.MapSecretEndpoints();
api.MapAuditEndpoints();
api.MapAttachmentEndpoints();
api.MapExportEndpoints();
api.MapExportThemeEndpoints();
api.MapBulkExportEndpoints();
api.MapSearchEndpoints();
api.MapDashboardEndpoints();
api.MapReminderEndpoints();
api.MapSignInSettingsEndpoints();
api.MapAdminEndpoints();

// The published Angular client, for every other path that has no file extension.
app.MapVitalsSpa();

app.Run();

public partial class Program;
