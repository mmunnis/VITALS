using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Vitals.Core.Fields;
using Vitals.Core.Records;
using Vitals.Data.Entities;
using Vitals.Data.Records;
using Vitals.Data.Secrets;
using Vitals.Data.Tests.Support;

namespace Vitals.Data.Tests.Secrets;

public sealed class SecretValueServiceTests : RecordTestBase
{
    private const string Password = "Harbor-SFTP-2026!";
    private static readonly Guid SftpId = Guid.Parse("0199b1a0-0000-7000-8000-00000000000a");

    private readonly SecretKeyRing _keys = SecretKeyRing.Create("test", [("test", SecretKeyRing.NewKey())]);

    private SecretValueService Secrets(VitalsDbContext db, SecretKeyRing? keys = null, ILogger<SecretValueService>? logger = null) =>
        new(db, Registry, new SecretProtector(keys ?? _keys), keys ?? _keys, Clock, User, logger ?? NullLogger<SecretValueService>.Instance);

    /// <summary>A system with a Payroll export feed component whose list of secrets holds svc_harbor_sftp.</summary>
    private async Task<RecordDetails> FeedAsync()
    {
        var system = await CreateSystemAsync();
        return await CreateComponentAsync(system.Id, ComponentInput(valuesJson: $$"""{"secrets":[{"id":"{{SftpId}}","name":"svc_harbor_sftp"}]}"""));
    }

    private async Task<OperationResult<SecretSlot>> SetAsync(Guid recordId, string value = Password, string fieldKey = "secrets", Guid? valueId = null, params IInterceptor[] interceptors)
    {
        await using var db = interceptors.Length == 0 ? Context() : Database.CreateContext(interceptors);
        return await Secrets(db).SetAsync(recordId, fieldKey, valueId ?? SftpId, value);
    }

    private async Task<OperationResult<RevealedSecret>> RevealAsync(Guid recordId, string fieldKey = "secrets", Guid? valueId = null)
    {
        await using var db = Context();
        return await Secrets(db).RevealAsync(recordId, fieldKey, valueId ?? SftpId);
    }

    [Fact]
    public async Task A_value_is_stored_encrypted_and_revealed()
    {
        var feed = await FeedAsync();

        var set = await SetAsync(feed.Id);
        var revealed = await RevealAsync(feed.Id);

        Assert.True(set.IsOk, Describe(set));
        Assert.Equal(new SecretSlot("secrets", SftpId), set.Value);
        Assert.Equal(Password, revealed.Value!.Value);
        await using var db = Database.CreateContext();
        var stored = await db.SecretValues.SingleAsync();
        Assert.Equal((feed.Id, "secrets", SftpId, "test", "Michael Munnis"), (stored.RecordId, stored.FieldKey, stored.ItemId, stored.KeyId, stored.UpdatedBy));
        Assert.NotEqual(Encoding.UTF8.GetBytes(Password), stored.Ciphertext);
    }

    [Fact]
    public async Task Setting_again_replaces_the_value()
    {
        var feed = await FeedAsync();
        await SetAsync(feed.Id);

        await SetAsync(feed.Id, "Rotated-2027!");

        Assert.Equal("Rotated-2027!", (await RevealAsync(feed.Id)).Value!.Value);
        await using var db = Database.CreateContext();
        Assert.Single(await db.SecretValues.ToListAsync());
    }

    [Fact]
    public async Task Clearing_deletes_the_value_and_clearing_again_is_fine()
    {
        var feed = await FeedAsync();
        await SetAsync(feed.Id);

        await using (var db = Context())
        {
            Assert.True((await Secrets(db).ClearAsync(feed.Id, "secrets", SftpId)).IsOk);
            Assert.True((await Secrets(db).ClearAsync(feed.Id, "secrets", SftpId)).IsOk);
        }

        var revealed = await RevealAsync(feed.Id);
        Assert.Equal((OperationStatus.NotFound, SecretValueService.NoValueMessage), (revealed.Status, revealed.Message));
    }

    [Fact]
    public async Task The_secret_must_be_in_the_saved_document()
    {
        var feed = await FeedAsync();

        var unknownItem = await SetAsync(feed.Id, valueId: Guid.NewGuid());
        var notASecret = await SetAsync(feed.Id, fieldKey: "schedule");
        var otherCase = await SetAsync(feed.Id, fieldKey: "Secrets");
        var unknownRecord = await SetAsync(Guid.NewGuid());

        Assert.All([unknownItem, notASecret, otherCase], r => Assert.Equal((OperationStatus.NotFound, SecretValueService.SecretMissingMessage), (r.Status, r.Message)));
        Assert.Equal((OperationStatus.NotFound, SecretValueService.RecordMissingMessage), (unknownRecord.Status, unknownRecord.Message));
        Assert.Equal(SecretValueService.SecretMissingMessage, (await RevealAsync(feed.Id, valueId: Guid.NewGuid())).Message);
    }

    [Fact]
    public async Task A_secret_field_added_to_the_record_only_holds_a_value_too()
    {
        var apiKeyId = Guid.NewGuid();
        var system = await CreateSystemAsync(SystemInput() with
        {
            Document = new()
            {
                Values = Doc($$$"""{"apiKey":{"id":"{{{apiKeyId}}}","name":"Northwind API key"}}""").Values,
                ExtraFields = [new FieldDefinition { Key = "apiKey", Section = "vendor", Label = "API key", Type = "secret" }],
            },
        });

        Assert.True((await SetAsync(system.Id, "nw-live-0042", "apiKey", apiKeyId)).IsOk);
        Assert.Equal("nw-live-0042", (await RevealAsync(system.Id, "apiKey", apiKeyId)).Value!.Value);
    }

    [Theory]
    [InlineData("", "Enter the secret's value. To remove it, clear it instead.")]
    [InlineData(null, "Enter the secret's value. To remove it, clear it instead.")]
    public async Task A_missing_value_is_refused_at_value(string? value, string message)
    {
        var feed = await FeedAsync();
        await using var db = Context();

        var result = await Secrets(db).SetAsync(feed.Id, "secrets", SftpId, value);

        Assert.Equal(new FieldError("value", message), Assert.Single(result.Errors));
    }

    [Fact]
    public async Task A_value_may_hold_10000_characters_and_no_more()
    {
        var feed = await FeedAsync();

        Assert.True((await SetAsync(feed.Id, new string('k', 10_000))).IsOk);
        Assert.Equal(new FieldError("value", "Use at most 10000 characters."), Assert.Single((await SetAsync(feed.Id, new string('k', 10_001))).Errors));
    }

    [Fact]
    public async Task Archived_records_refuse_changes_but_still_reveal()
    {
        var feed = await FeedAsync();
        await SetAsync(feed.Id);
        await using (var db = Context())
        {
            Assert.True((await Records(db).ArchiveAsync(feed.Id)).IsOk);
        }

        var set = await SetAsync(feed.Id, "Changed");
        await using var other = Context();
        var cleared = await Secrets(other).ClearAsync(feed.Id, "secrets", SftpId);

        Assert.All([set, cleared], r => Assert.Equal((OperationStatus.Conflict, SecretValueService.ArchivedMessage), (r.Status, r.Message)));
        Assert.Equal(Password, (await RevealAsync(feed.Id)).Value!.Value);
    }

    [Fact]
    public async Task Values_never_touch_the_record()
    {
        var feed = await FeedAsync();
        Clock.Advance(TimeSpan.FromHours(1));

        await SetAsync(feed.Id);
        await using (var db = Context())
        {
            await Secrets(db).ClearAsync(feed.Id, "secrets", SftpId);
        }

        await using var read = Database.CreateContext();
        var stored = await read.Records.SingleAsync(r => r.Id == feed.Id);
        Assert.Equal((feed.ConcurrencyStamp, feed.UpdatedAt, feed.UpdatedBy), (stored.ConcurrencyStamp, stored.UpdatedAt, stored.UpdatedBy));
    }

    [Fact]
    public async Task Set_clear_and_reveal_are_audited_without_the_value()
    {
        var feed = await FeedAsync();
        await SetAsync(feed.Id);
        await SetAsync(feed.Id, "Rotated-2027!");
        await RevealAsync(feed.Id);
        await using (var db = Context())
        {
            await Secrets(db).ClearAsync(feed.Id, "secrets", SftpId);
        }

        var events = (await AuditEventsAsync()).Where(e => e.EntityType == "SecretValue").ToList();
        Assert.Equal([AuditAction.Create, AuditAction.Update, AuditAction.Delete, AuditAction.Reveal], events.Select(e => e.Action).Order());
        Assert.All(events, e => Assert.Equal((feed.Id, User.UserId), (e.RecordId, e.UserId)));
        var reveal = events.Single(e => e.Action == AuditAction.Reveal);
        Assert.Equal($$"""{"fieldKey":"secrets","itemId":"{{SftpId}}","name":"svc_harbor_sftp"}""", reveal.Changes);
        Assert.Contains("\"value\":{\"redacted\":true}", events.Single(e => e.Action == AuditAction.Update).Changes, StringComparison.Ordinal);
        var everything = string.Join(" ", events.Select(e => e.Changes));
        Assert.DoesNotContain(Password, everything, StringComparison.Ordinal);
        Assert.DoesNotContain("Rotated-2027!", everything, StringComparison.Ordinal);
        Assert.DoesNotContain("ciphertext", everything, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("nonce", everything, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("keyId", everything, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task A_value_stored_by_someone_else_at_the_same_moment_is_replaced()
    {
        var feed = await FeedAsync();
        var rival = new BeforeFirstSave(async () =>
        {
            await using var other = Database.CreateContext();
            Assert.True((await Secrets(other).SetAsync(feed.Id, "secrets", SftpId, "Theirs")).IsOk);
        });

        var result = await SetAsync(feed.Id, "Ours", interceptors: rival);

        Assert.True(result.IsOk, Describe(result));
        Assert.Equal("Ours", (await RevealAsync(feed.Id)).Value!.Value);
    }

    [Fact]
    public async Task A_value_cleared_by_someone_else_at_the_same_moment_is_stored_again()
    {
        var feed = await FeedAsync();
        await SetAsync(feed.Id, "Theirs");
        var rival = new BeforeFirstSave(async () =>
        {
            await using var other = Database.CreateContext();
            Assert.True((await Secrets(other).ClearAsync(feed.Id, "secrets", SftpId)).IsOk);
        });

        var result = await SetAsync(feed.Id, "Ours", interceptors: rival);

        Assert.True(result.IsOk, Describe(result));
        Assert.Equal("Ours", (await RevealAsync(feed.Id)).Value!.Value);
    }

    [Fact]
    public async Task A_value_set_while_the_record_is_saved_without_its_secret_is_not_kept()
    {
        var feed = await FeedAsync();
        var rival = new BeforeFirstSave(async () =>
        {
            await using var other = Database.CreateContext();
            var removed = await Records(other).UpdateAsync(feed.Id, Edit(feed) with { Document = Doc("{}") });
            Assert.True(removed.IsOk, Describe(removed));
        });

        var result = await SetAsync(feed.Id, interceptors: rival);

        Assert.Equal((OperationStatus.NotFound, SecretValueService.SecretMissingMessage), (result.Status, result.Message));
        await using var db = Database.CreateContext();
        Assert.Empty(await db.SecretValues.ToListAsync());
    }

    [Fact]
    public async Task A_value_that_cannot_be_read_is_a_conflict_and_nothing_is_revealed()
    {
        var feed = await FeedAsync();
        await SetAsync(feed.Id);
        var rotated = SecretKeyRing.Create("next", [("next", SecretKeyRing.NewKey())]);

        await using var db = Context();
        var revealed = await Secrets(db, rotated).RevealAsync(feed.Id, "secrets", SftpId);

        Assert.Equal((OperationStatus.Conflict, SecretValueService.UnreadableMessage), (revealed.Status, revealed.Message));
        Assert.DoesNotContain(await AuditEventsAsync(), e => e.Action == AuditAction.Reveal);
    }

    /// <summary>Changes the stored bytes the way damage in the database would, without audit.</summary>
    private async Task DamageAsync(Action<SecretValueEntity> damage)
    {
        await using var db = Database.CreateContext();
        var row = await db.SecretValues.SingleAsync();
        damage(row);
        await db.SaveChangesAsync();
    }

    private async Task AssertUnreadableAsync(Guid recordId, SecretKeyRing? keys = null)
    {
        var log = new TestLogger<SecretValueService>();
        await using var db = Context();

        var revealed = await Secrets(db, keys, log).RevealAsync(recordId, "secrets", SftpId);

        Assert.Equal((OperationStatus.Conflict, SecretValueService.UnreadableMessage), (revealed.Status, revealed.Message));
        Assert.Null(revealed.Value);
        var error = Assert.Single(log.Entries, e => e.Level == LogLevel.Error);
        Assert.Contains(SftpId.ToString(), error.Message, StringComparison.Ordinal);
        Assert.DoesNotContain(Password, error.Message, StringComparison.Ordinal);
        Assert.DoesNotContain(await AuditEventsAsync(), e => e.Action == AuditAction.Reveal);
    }

    [Fact]
    public async Task A_changed_ciphertext_is_a_conflict_with_the_reason_logged()
    {
        var feed = await FeedAsync();
        await SetAsync(feed.Id);
        await DamageAsync(row => row.Ciphertext = [.. row.Ciphertext.Select(b => (byte)(b ^ 0xFF))]);

        await AssertUnreadableAsync(feed.Id);
    }

    [Fact]
    public async Task A_flipped_nonce_bit_is_a_conflict()
    {
        var feed = await FeedAsync();
        await SetAsync(feed.Id);
        await DamageAsync(row => row.Nonce = [.. row.Nonce.Select((b, i) => i == 0 ? (byte)(b ^ 0x01) : b)]);

        await AssertUnreadableAsync(feed.Id);
    }

    [Fact]
    public async Task A_flipped_tag_bit_is_a_conflict()
    {
        var feed = await FeedAsync();
        await SetAsync(feed.Id);
        await DamageAsync(row => row.Tag = [.. row.Tag.Select((b, i) => i == 15 ? (byte)(b ^ 0x80) : b)]);

        await AssertUnreadableAsync(feed.Id);
    }

    [Fact]
    public async Task A_key_id_switched_to_another_configured_key_is_a_conflict()
    {
        var feed = await FeedAsync();
        await SetAsync(feed.Id);
        var both = SecretKeyRing.Create("test", [("test", SecretKeyRing.NewKey()), ("other", SecretKeyRing.NewKey())]);
        await using (var setup = Context())
        {
            Assert.True((await Secrets(setup, both).SetAsync(feed.Id, "secrets", SftpId, Password)).IsOk);
        }

        await DamageAsync(row => row.KeyId = "other");

        await AssertUnreadableAsync(feed.Id, both);
    }

    [Theory]
    [InlineData(11, 16)]
    [InlineData(13, 16)]
    [InlineData(12, 15)]
    [InlineData(12, 17)]
    public async Task A_nonce_or_tag_of_the_wrong_length_is_a_conflict_not_a_server_error(int nonceLength, int tagLength)
    {
        var feed = await FeedAsync();
        await SetAsync(feed.Id);
        await DamageAsync(row =>
        {
            row.Nonce = new byte[nonceLength];
            row.Tag = new byte[tagLength];
        });

        await AssertUnreadableAsync(feed.Id);
    }

    [Fact]
    public async Task A_value_whose_key_is_gone_is_a_conflict_with_the_reason_logged()
    {
        var feed = await FeedAsync();
        await SetAsync(feed.Id);

        await AssertUnreadableAsync(feed.Id, SecretKeyRing.Create("next", [("next", SecretKeyRing.NewKey())]));
    }

    [Fact]
    public async Task When_the_reveal_cannot_be_audited_the_value_is_not_returned()
    {
        var feed = await FeedAsync();
        await SetAsync(feed.Id);
        await using (var db = Database.CreateContext(new ThrowOnSave()))
        {
            await Assert.ThrowsAsync<DbUpdateException>(async () => await Secrets(db).RevealAsync(feed.Id, "secrets", SftpId));
        }

        Assert.DoesNotContain(await AuditEventsAsync(), e => e.Action == AuditAction.Reveal);
    }

    [Fact]
    public async Task A_value_that_cannot_be_encoded_as_text_is_refused_at_value()
    {
        var feed = await FeedAsync();

        var result = await SetAsync(feed.Id, "broken \ud800 value");

        Assert.Equal(new FieldError("value", "This value contains characters that can't be stored."), Assert.Single(result.Errors));
        await using var db = Database.CreateContext();
        Assert.Empty(await db.SecretValues.ToListAsync());
    }

    [Fact]
    public async Task Values_whose_key_is_no_longer_configured_are_reported()
    {
        var feed = await FeedAsync();
        await SetAsync(feed.Id);
        var rotated = SecretKeyRing.Create("next", [("next", SecretKeyRing.NewKey())]);

        await using var db = Database.CreateContext();
        Assert.Empty(await Secrets(db).UnreadableKeysAsync());
        Assert.Equal(new Dictionary<string, int> { ["test"] = 1 }, await Secrets(db, rotated).UnreadableKeysAsync());
    }
}
