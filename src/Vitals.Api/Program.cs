using Scalar.AspNetCore;
using Vitals.Api.Auth;
using Vitals.Api.Endpoints;
using Vitals.Api.Hosting;
using Vitals.Api.Users;
using Vitals.Core;

var builder = WebApplication.CreateBuilder(args);

// Auth registers the signed-in ICurrentUser, so it comes before the database and the domain services.
builder.AddVitalsAuth();
builder.AddVitalsDatabase();

builder.Services.ConfigureHttpJsonOptions(options => options.SerializerOptions.Converters.Add(VitalsJson.CreateEnumConverter()));
builder.Services.AddOpenApi();
builder.Services.AddProblemDetails();
builder.Services.AddScoped<UserAdministration>();

var app = builder.Build();

await app.InitializeVitalsAsync();

// Development gets the developer exception page; everywhere else unhandled errors become ProblemDetails without details.
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler();
    app.UseHsts();
}

app.UseStatusCodePages();
app.UseHttpsRedirection();
app.UseAuthentication();
app.UseAuthorization();

// Task 10 opens these to Administrators outside Development (spec section 3).
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    app.MapScalarApiReference();
}

// Every endpoint needs at least CanRead and, for POST, PUT and DELETE, the antiforgery token. Health, the token
// itself and login are open to anonymous users.
var api = app.MapGroup("/api/v1")
    .RequireAuthorization(Policies.CanRead)
    .AddEndpointFilter<AntiforgeryFilter>();

api.MapSystemEndpoints();
api.MapAuthEndpoints();
api.MapUserEndpoints();

app.Run();

public partial class Program;
