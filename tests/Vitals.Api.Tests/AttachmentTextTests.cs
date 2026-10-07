using System.Net;
using System.Net.Http.Headers;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Vitals.Api.Auth;
using Vitals.Api.Tests.Support;
using Vitals.Core.Search;
using Vitals.Data;

namespace Vitals.Api.Tests;

/// <summary>Attachments' text for search through the API (sub-project 4 spec 4a): read at upload, and the one-off pass at startup.</summary>
public class AttachmentTextTests(VitalsApiFactory factory) : IClassFixture<VitalsApiFactory>
{
    [Fact]
    public async Task An_uploaded_files_text_is_stored_for_search()
    {
        var templates = await factory.ReferenceDataAsync();
        var editor = await ApiSession.WithRoleAsync(factory, Roles.Editor);
        var system = await editor.CreateSystemAsync(templates.System);

        var attachment = await UploadAsync(editor, system.Id(), "notes.txt", "Restart the payroll export on hrapp01."u8.ToArray());

        using var scope = factory.Services.CreateScope();
        var text = await scope.ServiceProvider.GetRequiredService<VitalsDbContext>().AttachmentText.SingleAsync(t => t.AttachmentId == attachment);
        Assert.Equal((1, "Restart the payroll export on hrapp01.", ExtractionStatus.Extracted), (text.Page, text.Text, text.Status));
    }

    [Fact]
    public async Task Files_uploaded_before_search_get_their_text_when_vitals_starts()
    {
        var folder = Path.Combine(Path.GetTempPath(), $"vitals-test-{Guid.CreateVersion7():N}");
        var database = ("ConnectionStrings:Vitals", (string?)$"Data Source={Path.Combine(folder, "vitals.db")};Pooling=False");
        try
        {
            Guid attachment;
            await using (var before = factory.With(database))
            {
                var templates = await before.ReferenceDataAsync();
                var editor = await ApiSession.WithRoleAsync(before, Roles.Editor);
                var system = await editor.CreateSystemAsync(templates.System);
                attachment = await UploadAsync(editor, system.Id(), "notes.txt", "Northwind Bank escalation"u8.ToArray());

                // As if the file came before search: its text was never read.
                using var scope = before.Services.CreateScope();
                await scope.ServiceProvider.GetRequiredService<VitalsDbContext>().AttachmentText.Where(t => t.AttachmentId == attachment).ExecuteDeleteAsync();
            }

            await using var after = factory.With(database);
            using var read = after.Services.CreateScope();
            var db = read.ServiceProvider.GetRequiredService<VitalsDbContext>();
            var deadline = DateTime.UtcNow.AddSeconds(15);

            // The pass first claims the file with a row of its own; the text replaces the claim when it has been read.
            while (!await db.AttachmentText.AnyAsync(t => t.AttachmentId == attachment && t.Status == ExtractionStatus.Extracted) && DateTime.UtcNow < deadline)
            {
                await Task.Delay(50);
            }

            Assert.Equal("Northwind Bank escalation", (await db.AttachmentText.SingleAsync(t => t.AttachmentId == attachment)).Text);
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    private static async Task<Guid> UploadAsync(ApiSession editor, Guid recordId, string fileName, byte[] content)
    {
        var file = new ByteArrayContent(content);
        file.Headers.ContentType = MediaTypeHeaderValue.Parse("application/octet-stream");
        using var form = new MultipartFormDataContent { { file, "file", fileName } };
        var response = await editor.Client.PostAsync($"/api/v1/records/{recordId}/attachments", form);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.JsonAsync()).Id();
    }
}
