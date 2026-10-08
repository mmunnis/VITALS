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
/// This server's bulk export worker (sub-project 3 spec 3c, 8, 9; the multi-server spec, 3.3). Every few seconds, and at
/// once when a bulk export is asked for on this server, it takes the next job from the line in the database
/// (<see cref="BulkExportQueue.TakeAsync"/>): only while no other server runs one. While it runs the job it renews the
/// job's lease every <see cref="BulkExportQueue.RenewEvery"/>; if another server took the job over (this server's lease
/// ran out), it stops and discards what it made. Making the file is as before: it checks the person who asked can
/// still sign in, lists the systems (the chosen ones as they are now, or every system, the archived ones too when
/// asked), exports each with its components and knowledge entries but never attachments or sensitive fields, as the
/// person who asked, in the stored theme, into a <c>.zip</c> in this server's bulk exports folder (readable by VITALS'
/// own account only), audits each system, and reports its progress system by system. The finished .zip goes into the
/// database, 4 MB a chunk, and the job is ready on every server. A system that can't be exported, a disk that fills, or
/// a .zip that grows past <see cref="BulkExportFiles.MaxBytes"/> stops the job: it fails saying why (and at which
/// system), its partial files are deleted, and the reason is logged. When VITALS stops, a running job's partial files
/// are deleted at once and the job goes back to the front of the line, so another server starts it again.
/// </summary>
public sealed class BulkExportWorker(IServiceScopeFactory scopes, BulkExportFiles files, IExportRenderer renderer, ILogger<BulkExportWorker> logger) : BackgroundService
{
    /// <summary>The free space a bulk export needs before it starts.</summary>
    public const long MinFreeBytes = 256L * 1024 * 1024;

    /// <summary>The free space a running bulk export leaves before it stops: a quarter of what it needs to start.</summary>
    public const long MinFreeWhileRunningBytes = MinFreeBytes / 4;

    /// <summary>How often the worker looks for a job when nothing asks it to.</summary>
    public static readonly TimeSpan PollEvery = TimeSpan.FromSeconds(5);

    private readonly SemaphoreSlim _asked = new(0, 1);
    private readonly SemaphoreSlim _running = new(1, 1);

    /// <summary>The name this server's worker holds leases under, as the logs and the job show it.</summary>
    public string Owner { get; } = $"{Environment.MachineName}/{Environment.ProcessId}/{Guid.NewGuid():N}";

    /// <summary>The job this worker is running now, if any.</summary>
    public Guid? Current { get; private set; }

    /// <summary>A bulk export was asked for on this server: look for it now rather than at the next poll.</summary>
    public void Wake()
    {
        if (_asked.CurrentCount == 0)
        {
            try
            {
                _asked.Release();
            }
            catch (SemaphoreFullException)
            {
                // Already woken.
            }
        }
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await Task.Yield();
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                while (await RunOnceAsync(stoppingToken))
                {
                }
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "The bulk export line could not be read; trying again in a few seconds.");
            }

            try
            {
                await _asked.WaitAsync(PollEvery, stoppingToken);
            }
            catch (OperationCanceledException)
            {
                break;
            }
        }
    }

    /// <summary>Takes the next job, if there is one this server may run, and runs it. True when it ran one. Never two at once.</summary>
    public async Task<bool> RunOnceAsync(CancellationToken cancellationToken = default)
    {
        await _running.WaitAsync(cancellationToken);
        try
        {
            BulkExportJob? job;
            await using (var scope = scopes.CreateAsyncScope())
            {
                job = await scope.ServiceProvider.GetRequiredService<BulkExportQueue>().TakeAsync(Owner, cancellationToken);
            }

            if (job is null)
            {
                return false;
            }

            Current = job.Id;
            try
            {
                await RunAsync(job, cancellationToken);
            }
            finally
            {
                Current = null;
            }

            return true;
        }
        finally
        {
            _running.Release();
        }
    }

    /// <summary>Runs a job this worker took, renewing its lease meanwhile; a lease another server took over stops it.</summary>
    private async Task RunAsync(BulkExportJob job, CancellationToken stoppingToken)
    {
        using var lease = CancellationTokenSource.CreateLinkedTokenSource(stoppingToken);
        using var done = new CancellationTokenSource();
        var renewing = RenewAsync(job, lease, done.Token);
        try
        {
            await ExportAsync(job, lease, stoppingToken);
        }
        finally
        {
            await done.CancelAsync();
            await renewing;
        }
    }

    /// <summary>Renews the job's lease until it is done; when the lease is lost, the job is told to stop.</summary>
    private async Task RenewAsync(BulkExportJob job, CancellationTokenSource lease, CancellationToken done)
    {
        while (!done.IsCancellationRequested)
        {
            try
            {
                await Task.Delay(BulkExportQueue.RenewEvery, done);
            }
            catch (OperationCanceledException)
            {
                return;
            }

            try
            {
                await using var scope = scopes.CreateAsyncScope();
                if (!await scope.ServiceProvider.GetRequiredService<BulkExportQueue>().RenewAsync(job.Id, job.Attempt, CancellationToken.None))
                {
                    await lease.CancelAsync();
                    return;
                }
            }
            catch (Exception ex)
            {
                // The database is busy or away for a moment: the lease lasts longer than one renewal.
                logger.LogWarning(ex, "The lease on bulk export {JobId} could not be renewed; trying again.", job.Id);
            }
        }
    }

    /// <summary>
    /// Makes one job's file. Exceptions never leave, but VITALS stopping: the job fails instead, with why
    /// (<see cref="BulkExportFailure"/>): a system's file that couldn't be made (and which), the .zip that couldn't be
    /// written or stored, the start, or the size.
    /// </summary>
    private async Task ExportAsync(BulkExportJob job, CancellationTokenSource lease, CancellationToken stoppingToken)
    {
        var (id, attempt) = (job.Id, job.Attempt);
        var cancellationToken = lease.Token;
        var path = files.PathOf(id);
        var phase = BulkExportFailure.Start;
        string? current = null;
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
            await ProgressAsync(job, lease, systems.Count, 0, null);
            phase = BulkExportFailure.Storage;
            Directory.CreateDirectory(files.Folder);
            CheckFreeSpace(MinFreeBytes);

            var options = BulkExportZip.Options(job.Format);
            var exported = 0;
            long jsonBytes, readmeBytes;
            await using (var stream = new FileStream(path, Owned(FileMode.Create, FileAccess.Write, FileOptions.None)))
            await using (var scratch = new FileStream(files.ScratchPathOf(id), Owned(FileMode.Create, FileAccess.ReadWrite, FileOptions.DeleteOnClose)))
            {
                using var zip = new BulkExportZip(stream, job.StartedAt, scratch);
                foreach (var (index, (systemId, name)) in systems.Index())
                {
                    current = name;
                    await ProgressAsync(job, lease, systems.Count, index, name);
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
                        if (stream.Length + scratch.Length > files.MaxBytes)
                        {
                            phase = BulkExportFailure.Size;
                            throw new InvalidOperationException($"The bulk export passed {files.MaxBytes} bytes at {name}.");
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
                current = null;
                zip.Finish(new BulkExportFacts(job.StartedAt, job.StartedBy, job.Format, job.Chosen is not null, job.IncludeArchived, theme.OrganizationName) { NotExported = notExported });
                jsonBytes = zip.Files.Single(f => f.Name == BulkExportZip.JsonEntry).Size;
                readmeBytes = zip.Files.Single(f => f.Name == BulkExportZip.ReadmeEntry).Size;
                await stream.FlushAsync(cancellationToken);
            }

            // Into the database, so any server sends it; then this server's copy goes.
            await using (var scope = scopes.CreateAsyncScope())
            {
                var queue = scope.ServiceProvider.GetRequiredService<BulkExportQueue>();
                long size;
                await using (var read = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 64 * 1024, FileOptions.Asynchronous | FileOptions.SequentialScan))
                {
                    size = await queue.StoreFileAsync(id, attempt, read, cancellationToken);
                }

                if (!await queue.FinishAsync(id, attempt, new BulkExportFinished(BulkExportZip.FileName(job.StartedAt), size, exported, notExported, jsonBytes, readmeBytes), cancellationToken))
                {
                    await lease.CancelAsync();
                    cancellationToken.ThrowIfCancellationRequested();
                }
            }

            files.Delete(id);
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // VITALS is stopping: the partial files go now, and another server starts the job again at once.
            files.Delete(id);
            await InScopeAsync(queue => queue.ReleaseAsync(id, attempt));
            throw;
        }
        catch (OperationCanceledException) when (lease.IsCancellationRequested)
        {
            // Another server took the job over after this server's lease ran out: what was made here is discarded.
            files.Delete(id);
            logger.LogWarning("The bulk export {JobId} was taken over by another server (attempt {Attempt} lost its lease); this server stopped it.", id, attempt);
        }
        catch (Exception ex) when (stoppingToken.IsCancellationRequested)
        {
            // VITALS is stopping, and the cancellation came out as another error (a database or file call cut short).
            files.Delete(id);
            await InScopeAsync(queue => queue.ReleaseAsync(id, attempt));
            logger.LogInformation(ex, "The bulk export {JobId} was given back as VITALS stopped.", id);
        }
        catch (Exception ex) when (lease.IsCancellationRequested)
        {
            files.Delete(id);
            logger.LogWarning(ex, "The bulk export {JobId} was taken over by another server (attempt {Attempt} lost its lease); this server stopped it.", id, attempt);
        }
        catch (Exception ex)
        {
            // A file that couldn't be read or written is the storage's fault, whichever system was being exported.
            var failure = phase != BulkExportFailure.Size && ex is IOException or UnauthorizedAccessException ? BulkExportFailure.Storage : phase;
            var at = failure is BulkExportFailure.System or BulkExportFailure.Size ? current : null;
            files.Delete(id);
            await InScopeAsync(queue => queue.FailAsync(id, attempt, failure, at, CancellationToken.None));
            logger.LogError(ex, "The bulk export {JobId} stopped ({Failure}) at {System}.", id, failure, at ?? "no system");
        }
    }

    /// <summary>Records the job's progress; a job this attempt no longer holds stops here.</summary>
    private async Task ProgressAsync(BulkExportJob job, CancellationTokenSource lease, int total, int done, string? current)
    {
        await using var scope = scopes.CreateAsyncScope();
        if (!await scope.ServiceProvider.GetRequiredService<BulkExportQueue>().ProgressAsync(job.Id, job.Attempt, total, done, current, lease.Token))
        {
            await lease.CancelAsync();
            lease.Token.ThrowIfCancellationRequested();
        }
    }

    private async Task InScopeAsync(Func<BulkExportQueue, Task> work)
    {
        try
        {
            await using var scope = scopes.CreateAsyncScope();
            await work(scope.ServiceProvider.GetRequiredService<BulkExportQueue>());
        }
        catch (Exception ex)
        {
            // The lease runs out on its own and the sweep tidies up.
            logger.LogWarning(ex, "The bulk export line could not be updated.");
        }
    }

    /// <summary>Stops the job (as storage) when the folder's disk has less free space than this.</summary>
    private void CheckFreeSpace(long needed)
    {
        long free;
        try
        {
            free = new DriveInfo(Path.GetFullPath(files.Folder)).AvailableFreeSpace;
        }
        catch (ArgumentException ex)
        {
            // A folder whose drive can't be told (a network share on some systems): its free space goes unchecked.
            logger.LogDebug(ex, "The free space of {Folder} could not be read.", files.Folder);
            return;
        }

        if (free < needed)
        {
            throw new IOException($"Less than {needed / (1024 * 1024)} MB is free in {files.Folder}.");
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
