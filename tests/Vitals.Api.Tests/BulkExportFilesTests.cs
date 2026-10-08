using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;
using Vitals.Api.Exports;
using Vitals.Data.Attachments;

namespace Vitals.Api.Tests;

/// <summary>
/// The folder where a server makes bulk exports before they go into the database (sub-project 3 spec 3c): only files
/// with the names a bulk export gives are ever deleted, a day old, and never the running job's.
/// </summary>
public sealed class BulkExportFilesTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), $"vitals-test-bulk-{Guid.CreateVersion7():N}");
    private readonly FakeTimeProvider _clock = new(DateTimeOffset.UtcNow);
    private readonly BulkExportFiles _files;

    public BulkExportFilesTests()
    {
        Directory.CreateDirectory(_folder);
        _files = new BulkExportFiles(Options.Create(new StorageOptions { BulkExportsPath = _folder }), _clock, NullLogger<BulkExportFiles>.Instance);
    }

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    private string Write(string name, TimeSpan age)
    {
        var path = Path.Combine(_folder, name);
        File.WriteAllBytes(path, [1]);
        File.SetLastWriteTimeUtc(path, _clock.GetUtcNow().UtcDateTime - age);
        return path;
    }

    [Fact]
    public void A_bulk_export_file_a_day_old_is_removed_but_never_the_running_jobs_or_another_file()
    {
        var running = Guid.CreateVersion7();
        var old = Write($"{Guid.CreateVersion7():N}.zip", TimeSpan.FromDays(1));
        var oldPart = Write($"{Guid.CreateVersion7():N}.envelopes.part", TimeSpan.FromDays(2));
        var young = Write($"{Guid.CreateVersion7():N}.zip.part", TimeSpan.FromHours(23));
        var mine = Write($"{running:N}.zip.part", TimeSpan.FromDays(3));
        var foreign = new[] { "vitals.dev.db", "notes.zip", $"{Guid.CreateVersion7():N}.zip.bak", $"{Guid.CreateVersion7():N}.ZIP" }.Select(name => Write(name, TimeSpan.FromDays(30))).ToList();

        Assert.Equal(2, _files.Sweep(running));

        Assert.Equal(new[] { young, mine }.Concat(foreign).Order(StringComparer.Ordinal), Directory.EnumerateFiles(_folder).Order(StringComparer.Ordinal));
        Assert.False(File.Exists(old) || File.Exists(oldPart));
    }

    [Fact]
    public void A_jobs_files_are_named_for_it_and_deleted_together()
    {
        var id = Guid.CreateVersion7();
        File.WriteAllBytes(_files.PathOf(id), [1]);
        File.WriteAllBytes(_files.ScratchPathOf(id), [1]);

        Assert.True(BulkExportFiles.IsBulkFile(Path.GetFileName(_files.PathOf(id))) && BulkExportFiles.IsBulkFile(Path.GetFileName(_files.ScratchPathOf(id))));
        Assert.True(_files.Delete(id));
        Assert.False(_files.Delete(id));
        Assert.Empty(Directory.EnumerateFiles(_folder));
    }
}
