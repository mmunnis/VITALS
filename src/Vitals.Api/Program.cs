using Vitals.Api.Auth;
using Vitals.Api.Endpoints;
using Vitals.Api.Hosting;
using Vitals.Api.Http;
using Vitals.Api.Users;
using Vitals.Core;

var builder = WebApplication.CreateBuilder(args);

// Auth registers the signed-in ICurrentUser, so it comes before the database and the domain services.
builder.AddVitalsAuth();
builder.AddVitalsDatabase();
builder.AddVitalsStorage();

builder.Services.ConfigureHttpJsonOptions(options => options.SerializerOptions.Converters.Add(VitalsJson.CreateEnumConverter()));
builder.Services.AddVitalsOpenApi();
builder.Services.AddProblemDetails();
builder.Services.AddVitalsRequestLimits();
builder.Services.AddScoped<UserAdministration>();

var app = builder.Build();

if (!BuildTimeDocument.IsGenerating)
{
    await app.InitializeVitalsAsync();
}

// Development gets the developer exception page; everywhere else unhandled errors become ProblemDetails without details.
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler();
    app.UseHsts();
}

app.UseStatusCodePages();
app.UseHttpsRedirection();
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

app.Run();

public partial class Program;
