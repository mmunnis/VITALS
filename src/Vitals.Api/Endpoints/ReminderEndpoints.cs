using Microsoft.EntityFrameworkCore;
using Vitals.Api.Auth;
using Vitals.Api.Contracts;
using Vitals.Api.Http;
using Vitals.Core.Fields;
using Vitals.Data;
using Vitals.Data.Reminders;
using Vitals.Data.Settings;
using Vitals.Email;

namespace Vitals.Api.Endpoints;

/// <summary>
/// Reminders (sub-project 5 spec 3 "5b", 4): a record's reminders for everyone who can read; acknowledging for Editors;
/// the settings, the test email, the log and a preview of the reminder email for Administrators.
/// </summary>
public static class ReminderEndpoints
{
    public const string GetReminderLogName = "GetReminderLog";

    public const string NoEmailMessage = "Your account has no email address, so there is nowhere to send a test. An Administrator can add one with the users API.";

    public static RouteGroupBuilder MapReminderEndpoints(this RouteGroupBuilder api)
    {
        var settings = api.MapGroup("/settings/reminders").WithTags("Reminders").RequireAuthorization(Policies.CanAdminister);

        settings.MapGet("", async (ReminderSettingsService service, ReminderLog log, TimeProvider clock, VitalsDbContext db, ICurrentUser user, CancellationToken cancellationToken) =>
                TypedResults.Ok(ReminderSettingsResponse.From(await service.GetAsync(cancellationToken), await log.StatusAsync(cancellationToken), clock.LocalTimeZone.StandardName, await EmailOfAsync(db, user, cancellationToken))))
            .Produces<ReminderSettingsResponse>()
            .WithName("GetReminderSettings")
            .WithSummary("The Reminders settings with their version (the relay's password only as passwordSet), which of them the server's configuration sets, and how reminders stand: the last run, the next, digests waiting, the last 30 days.");

        settings.MapPut("", async (ReminderSettingsRequest request, ReminderSettingsService service, ReminderLog log, TimeProvider clock, VitalsDbContext db, ICurrentUser user, CancellationToken cancellationToken) =>
            {
                if (request.ExpectedVersion is not { } version)
                {
                    return ApiResults.ValidationProblem([new FieldError("expectedVersion", "Send the version you read.")]);
                }

                var result = await service.UpdateAsync(request.ToInput(), version, cancellationToken);
                if (!result.IsOk)
                {
                    return ApiResults.Problem(result);
                }

                return TypedResults.Ok(ReminderSettingsResponse.From(result.Value, await log.StatusAsync(cancellationToken), clock.LocalTimeZone.StandardName, await EmailOfAsync(db, user, cancellationToken)));
            })
            .Produces<ReminderSettingsResponse>()
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status409Conflict)
            .WithName("UpdateReminderSettings")
            .WithSummary("Saves the Reminders settings the configuration doesn't set. Turning reminders on needs the relay's host, the sender's address and the public address; signing in needs STARTTLS or TLS; smtp.password null keeps it, empty removes it, and a changed relay needs it again. expectedVersion must be the version read, or the save is a 409 carrying currentVersion.");

        settings.MapPost("/test", async (ReminderSettingsRequest request, ReminderSettingsService service, ExportThemeService theme, IEmailSender sender, TimeProvider clock, VitalsDbContext db, ICurrentUser user, ILoggerFactory loggers, CancellationToken cancellationToken) =>
            {
                if (await EmailOfAsync(db, user, cancellationToken) is not { } to)
                {
                    return ApiResults.ValidationProblem([new FieldError("to", NoEmailMessage)]);
                }

                var sending = await service.SendingAsync(request.ToInput(), cancellationToken);
                if (!sending.IsOk)
                {
                    return ApiResults.Problem(sending);
                }

                var (relay, from, baseUrl) = (sending.Value.Relay, sending.Value.Sender, sending.Value.PublicBaseUrl);
                var day = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(clock.GetUtcNow(), clock.LocalTimeZone).DateTime);
                var message = DigestRenderer.RenderTest(day, user.DisplayName, relay.Host, relay.Port, (await theme.GetAsync(cancellationToken)).Theme.OrganizationName, baseUrl);
                try
                {
                    await using var connection = await sender.ConnectAsync(relay, cancellationToken);
                    await connection.SendAsync(new EmailMessage(from, new EmailAddress(to, user.DisplayName), message.Subject, message.Text, message.Html), cancellationToken);
                }
                catch (EmailException ex)
                {
                    loggers.CreateLogger(typeof(ReminderEndpoints)).LogWarning("A test email through {Relay} failed: {Problem}", relay, ex.Problem.Line);
                    return Results.Ok(new TestEmailResponse(false, to, new TestEmailProblem(ex.Problem.Kind, ex.Problem.Title, ex.Problem.Advice, ex.Problem.Technical)));
                }

                loggers.CreateLogger(typeof(ReminderEndpoints)).LogInformation("{User} sent a test email through {Relay}.", user.DisplayName, relay);
                return Results.Ok(new TestEmailResponse(true, to, null));
            })
            .Produces<TestEmailResponse>()
            .ProducesValidationProblem()
            .WithName("SendTestReminderEmail")
            .WithSummary("Sends a test email to the signed-in Administrator's address, through the relay on the page (saved or not; configured values win). The answer says whether the relay took it, or what went wrong in plain words. 400 when the account has no email (to) or the page lacks what sending needs.");

        api.MapGet("/records/{id:guid}/reminders", async (Guid id, ReminderService service, CancellationToken cancellationToken) =>
                ApiResults.Ok(await service.ForRecordAsync(id, cancellationToken), RecordRemindersResponse.From))
            .WithTags("Reminders")
            .Produces<RecordRemindersResponse>()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .WithName("GetRecordReminders")
            .WithSummary("A record's reminders: who they go to (never its external contacts), each date or overdue review with where it stands, its next reminder and its history (what went to whom and how each delivery went, acknowledgements with their notes, its closing), and a system's components.");

        api.MapPost("/reminders/acknowledge", async (AcknowledgeReminderRequest request, ReminderService service, CancellationToken cancellationToken) =>
                ApiResults.Ok(await service.AcknowledgeAsync(request.ToInput(), cancellationToken), ReminderResponse.From))
            .RequireAuthorization(Policies.CanEdit)
            .WithTags("Reminders")
            .Produces<ReminderResponse>()
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .WithName("AcknowledgeReminder")
            .WithSummary("Acknowledges a reminder with a note (required, at most 500 characters): quiet until its next window (a date's) or for the overdue repeat (a review). 409 when there is nothing to acknowledge (the date changed, it is further off than the first window, the review isn't overdue, the record is archived).");

        api.MapGet("/reminders", async (
                    ReminderLog log,
                    CancellationToken cancellationToken,
                    string? record = null,
                    string? person = null,
                    string? state = null,
                    int days = 7,
                    int page = 1,
                    int pageSize = 25) =>
            {
                ReminderLogState? parsed = null;
                if (!string.IsNullOrWhiteSpace(state))
                {
                    if (!Enum.TryParse<ReminderLogState>(state.Trim(), ignoreCase: true, out var value) || !Enum.IsDefined(value) || int.TryParse(state, out _))
                    {
                        return ApiResults.ValidationProblem([new FieldError("state", "Choose delivered, notDelivered, acknowledged or closed.")]);
                    }

                    parsed = value;
                }

                return ApiResults.Ok(await log.GetAsync(new ReminderLogQuery(record, person, parsed, days, page, pageSize), cancellationToken), ReminderLogResponse.From);
            })
            .RequireAuthorization(Policies.CanAdminister)
            .WithTags("Reminders")
            .Produces<ReminderLogResponse>()
            .ProducesValidationProblem()
            .WithName(GetReminderLogName)
            .WithSummary("The Reminders log, newest first: every digest (to whom, how it went, its tries and the problem), acknowledgement and closing in the last days (7, 30, 90 or 365), with the runs of those days. Filters: record (text in a record's or system's name), person (text in an address or a name), state (delivered, notDelivered, acknowledged, closed); page from 1, pageSize 1 to 100 (25 unless set).");

        api.MapGet("/reminders/preview", async (ReminderRunner runner, VitalsDbContext db, ICurrentUser user, CancellationToken cancellationToken) =>
                TypedResults.Ok(ReminderPreviewResponse.From(await runner.PreviewAsync(await EmailOfAsync(db, user, cancellationToken), user.DisplayName, cancellationToken))))
            .RequireAuthorization(Policies.CanAdminister)
            .WithTags("Reminders")
            .Produces<ReminderPreviewResponse>()
            .WithName("PreviewReminderEmail")
            .WithSummary("What a reminder email looks like: the digest a run now would send to the signed-in Administrator's address, from the data as it stands (subject, HTML and plain text), or, when nothing would go to them, a made-up example in the settings in force (isExample). Sends nothing and changes nothing.");

        return api;
    }

    /// <summary>The signed-in person's account email, or null.</summary>
    private static async Task<string?> EmailOfAsync(VitalsDbContext db, ICurrentUser user, CancellationToken cancellationToken)
    {
        if (user.UserId is not { } id)
        {
            return null;
        }

        var email = await db.Users.AsNoTracking().Where(u => u.Id == id).Select(u => u.Email).SingleOrDefaultAsync(cancellationToken);
        return string.IsNullOrWhiteSpace(email) ? null : email.Trim();
    }
}
