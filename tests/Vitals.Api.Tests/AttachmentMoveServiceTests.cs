using System.Net;
using System.Security.Cryptography;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Vitals.Api.Auth;
using Vitals.Api.Tests.Support;
using Vitals.Data;
using Vitals.Data.Attachments;
using Vitals.Data.Entities;

namespace Vitals.Api.Tests;

/// <summary>A server started over the folder attachments were kept in moves its files into the database (the multi-server spec, 3.2).</summary>
public class AttachmentMoveServiceTests(VitalsApiFactory factory) : IClassFixture<VitalsApiFactory>
{
    private static readonly byte[] Png = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0, 0, 0, 13, 0x49, 0x48, 0x44, 0x52];

    private static async Task<T> InScopeAsync<T>(WebApplicationFactory<Program> host, Func<VitalsDbContext, Task<T>> work)
    {
        await using var scope = host.Services.CreateAsyncScope();
        return await work(scope.ServiceProvider.GetRequiredService<VitalsDbContext>());
    }

    private static async Task UntilAsync(WebApplicationFactory<Program> host, Func<VitalsDbContext, Task<bool>> condition)
    {
        for (var tries = 0; tries < 200 && !await InScopeAsync(host, condition); tries++)
        {
            await Task.Delay(50);
        }

        Assert.True(await InScopeAsync(host, condition));
    }

    [Fact]
    public async Task A_server_started_over_the_old_folder_moves_its_files_and_serves_them_from_the_database()
    {
        var folder = Path.Combine(Path.GetTempPath(), $"vitals-test-{Guid.CreateVersion7():N}");
        var database = ("ConnectionStrings:Vitals", (string?)$"Data Source={Path.Combine(folder, "vitals.db")};Pooling=False");
        var attachments = ("Storage:AttachmentsPath", (string?)Path.Combine(folder, "attachments"));
        try
        {
            Guid attachmentId;
            await using (var before = factory.With(database, attachments))
            {
                // The database as it was before the move: a file on disk, its row, and the move not done.
                var templates = await before.ReferenceDataAsync();
                var editor = await ApiSession.WithRoleAsync(before, Roles.Editor);
                var system = (await editor.CreateSystemAsync(templates.System)).Id();
                await UntilAsync(before, db => AttachmentMove.IsFinishedAsync(db));
                var stored = (await before.Services.GetRequiredService<DiskAttachmentStore>().SaveAsync(new MemoryStream(Png), 1_000))!;
                attachmentId = await InScopeAsync(before, async db =>
                {
                    var attachment = new AttachmentEntity
                    {
                        RecordId = system,
                        FileName = "diagram.png",
                        ContentType = "image/png",
                        SizeBytes = Png.Length,
                        Sha256 = Convert.ToHexStringLower(SHA256.HashData(Png)),
                        StoragePath = stored.StoragePath,
                        UploadedAt = DateTime.UtcNow,
                        UploadedBy = "Test",
                    };
                    db.Attachments.Add(attachment);
                    await db.SaveChangesAsync();
                    await db.Counters.Where(c => c.Name == AttachmentMove.FinishedCounter).ExecuteDeleteAsync();
                    return attachment.Id;
                });
            }

            await using var after = factory.With(database, attachments);
            var reader = await ApiSession.WithRoleAsync(after, Roles.Reader);
            await UntilAsync(after, db => AttachmentMove.IsFinishedAsync(db));

            Assert.Equal(1, await InScopeAsync(after, db => db.AttachmentChunks.CountAsync()));
            var download = await reader.Client.GetAsync($"/api/v1/attachments/{attachmentId}");
            Assert.Equal(HttpStatusCode.OK, download.StatusCode);
            Assert.Equal(Png, await download.Content.ReadAsByteArrayAsync());
            Assert.Single(Directory.GetFiles(Path.Combine(folder, "attachments")));
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }
}
