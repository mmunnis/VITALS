using Microsoft.AspNetCore.Identity;
using Vitals.Api.Auth;
using Vitals.Api.Endpoints;
using Vitals.Core.Export;
using Vitals.Data.Entities;
using Vitals.Data.Export;
using Vitals.Data.Settings;
using Vitals.Export;
using Vitals.Export.Bulk;

namespace Vitals.Api.Exports;

/// <summary>
/// Makes bulk exports, one at a time, in the order they were asked for, in the background (sub-project 3 spec 3c, 8, 9):
/// it checks the person who asked can still sign in, lists the systems (the chosen ones as they are now, or every
/// system, the archived ones too when asked), exports each with its components and knowledge entries but never
/// attachments or sensitive fields, as the person who asked, in the stored theme, into a <c>.zip</c> written beside its
/// final name (readable by VITALS' own account only) and renamed once whole, audits each system, and reports its
/// progress system by system. A chosen system deleted meanwhile is named in the README instead. A system that can't be
/// exported, a disk that fills, or a .zip that grows past <see cref="BulkExports.MaxBytes"/> stops the job: it fails
/// saying why (and at which system), its partial files are deleted, and the reason is logged.
/// </summary>
public sealed class BulkExportWorker(BulkExports jobs, IServiceScopeFactory scopes, IExportRenderer renderer, ILogger<BulkExportWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await foreach (var id in jobs.Queue.ReadAllAsync(stoppingToken))
        {
            await RunAsync(id, stoppingToken);
        }
    }

    /// <summary>The free space a bulk export needs before it starts, beside the database's own folder by default.</summary>
    public const long MinFreeBytes = 256L * 1024 * 1024;

    /// <summary>The free space a running bulk export leaves before it stops: a quarter of what it needs to start.</summary>
    public const long MinFreeWhileRunningBytes = MinFreeBytes / 4;

    /// <summary>
    /// Makes one job's file. Exceptions never leave: the job fails instead, with why (<see cref="BulkExportFailure"/>):
    /// a system's file that couldn't be made (and which), the .zip that couldn't be written, the start, or the size.
    /// </summary>
    internal async Task RunAsync(Guid id, CancellationToken cancellationToken)
    {
        if (jobs.Begin(id) is not { } job)
        {
            return;
        }

        var path = jobs.PathOf(id);
        var part = path + ".part";
        var phase = BulkExportFailure.Start;
        using var acting = HttpCurrentUser.ActAs(job.StartedById, job.StartedBy);
        try
        {
            IReadOnlyList<(Guid Id, string Name)> systems;
            ExportTheme theme;
            using (var scope = scopes.CreateScope())
            {
                // Asked for while the account could sign in; made only if it still can.
                if (await scope.ServiceProvider.GetRequiredService<UserManager<VitalsUser>>().FindByIdAsync(job.StartedById.ToString()) is not { IsActive: true })
                {
                    throw new InvalidOperationException($"The account {job.StartedById} is no longer active.");
                }

                var builder = scope.ServiceProvider.GetRequiredService<ExportBuilder>();
                systems = job.Chosen is { } chosen
                    ? await builder.SystemsAsync([.. chosen.Select(s => s.Id)], cancellationToken)
                    : await builder.SystemsAsync(job.IncludeArchived, cancellationToken);
                theme = ExportThemeEndpoints.ForRendering(await scope.ServiceProvider.GetRequiredService<ExportThemeService>().LoadAsync(cancellationToken));
            }

            // A chosen system deleted since it was chosen is named in the README, by the name it had when it was chosen.
            var notExported = job.Chosen?.Where(c => systems.All(s => s.Id != c.Id)).Select(c => c.Name).ToList() ?? [];
            jobs.Update(id, j => j with { Total = systems.Count });
            phase = BulkExportFailure.Storage;
            Directory.CreateDirectory(jobs.Folder);
            CheckFreeSpace(MinFreeBytes);

            var options = BulkExportZip.Options(job.Format);
            var exported = 0;
            await using (var stream = new FileStream(part, Owned(FileMode.Create, FileAccess.Write, FileOptions.None)))
            await using (var scratch = new FileStream(jobs.ScratchPathOf(id), Owned(FileMode.Create, FileAccess.ReadWrite, FileOptions.DeleteOnClose)))
            {
                using var zip = new BulkExportZip(stream, job.StartedAt, scratch);
                foreach (var (index, (systemId, name)) in systems.Index())
                {
                    jobs.Update(id, j => j with { Current = name, Done = index });
                    phase = BulkExportFailure.Storage;
                    CheckFreeSpace(MinFreeWhileRunningBytes);
                    phase = BulkExportFailure.System;
                    using var scope = scopes.CreateScope();
                    var builder = scope.ServiceProvider.GetRequiredService<ExportBuilder>();
                    var built = await builder.BuildAsync(systemId, options, cancellationToken);
                    if (built.IsOk)
                    {
                        var file = renderer.Render(built.Value, theme);
                        phase = BulkExportFailure.Storage;
                        var entry = zip.Add(built.Value, file);
                        exported++;
                        if (stream.Length + scratch.Length > jobs.MaxBytes)
                        {
                            phase = BulkExportFailure.Size;
                            throw new InvalidOperationException($"The bulk export passed {jobs.MaxBytes} bytes at {name}.");
                        }

                        phase = BulkExportFailure.System;
                        await builder.AuditInBulkAsync(built.Value, entry, id, cancellationToken);
                    }
                    else if (job.Chosen is not null)
                    {
                        // Deleted since the list was made: there is nothing to export, and the README says so.
                        notExported.Add(name);
                    }

                    // Either way the next system waits a moment, so exports people make meanwhile get their turn at the
                    // PDF layout.
                    await Task.Yield();
                }

                phase = BulkExportFailure.Storage;
                jobs.Update(id, j => j with { Current = null });
                zip.Finish(new BulkExportFacts(job.StartedAt, job.StartedBy, job.Format, job.Chosen is not null, job.IncludeArchived, theme.OrganizationName) { NotExported = notExported });
                var files = zip.Files;
                await stream.FlushAsync(cancellationToken);
                jobs.Update(id, j => j with
                {
                    SystemFiles = exported,
                    NotExported = notExported,
                    JsonBytes = files.Single(f => f.Name == BulkExportZip.JsonEntry).Size,
                    ReadmeBytes = files.Single(f => f.Name == BulkExportZip.ReadmeEntry).Size,
                });
            }

            File.Move(part, path, overwrite: true);
            var finished = jobs.Now;
            jobs.Update(id, j => j with
            {
                State = BulkExportState.Ready,
                Done = j.Total,
                Current = null,
                FinishedAt = finished,
                ExpiresAt = finished + BulkExports.KeptFor,
                FileName = BulkExportZip.FileName(j.StartedAt),
                SizeBytes = new FileInfo(path).Length,
            });
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            // VITALS is stopping: the partial files go now rather than waiting for a sweep after the restart.
            jobs.Delete(id);
            throw;
        }
        catch (Exception ex)
        {
            // A file that couldn't be read or written is the storage's fault, whichever system was being exported.
            var failure = phase != BulkExportFailure.Size && ex is IOException or UnauthorizedAccessException ? BulkExportFailure.Storage : phase;
            var failed = jobs.Update(id, j => j with
            {
                State = BulkExportState.Failed,
                FinishedAt = jobs.Now,
                Failure = failure,
                Current = failure is BulkExportFailure.System or BulkExportFailure.Size ? j.Current : null,
            });
            jobs.Delete(id);
            logger.LogError(ex, "The bulk export {JobId} stopped ({Failure}) at {System}.", id, failure, failed?.Current ?? "no system");
        }
    }

    /// <summary>Stops the job (as storage) when the folder's disk has less free space than this.</summary>
    private void CheckFreeSpace(long needed)
    {
        long free;
        try
        {
            free = new DriveInfo(Path.GetFullPath(jobs.Folder)).AvailableFreeSpace;
        }
        catch (ArgumentException ex)
        {
            // A folder whose drive can't be told (a network share on some systems): its free space goes unchecked.
            logger.LogDebug(ex, "The free space of {Folder} could not be read.", jobs.Folder);
            return;
        }

        if (free < needed)
        {
            throw new IOException($"Less than {needed / (1024 * 1024)} MB is free in {jobs.Folder}.");
        }
    }

    /// <summary>A bulk export's file, readable and writable by VITALS' own account only where the system has such permissions.</summary>
    private static FileStreamOptions Owned(FileMode mode, FileAccess access, FileOptions options)
    {
        var stream = new FileStreamOptions { Mode = mode, Access = access, Share = FileShare.None, BufferSize = 64 * 1024, Options = options };
        if (!OperatingSystem.IsWindows())
        {
            stream.UnixCreateMode = UnixFileMode.UserRead | UnixFileMode.UserWrite;
        }

        return stream;
    }
}
