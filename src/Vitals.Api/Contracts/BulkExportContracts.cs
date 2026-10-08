using System.Text.Json;
using System.Text.Json.Serialization;
using Vitals.Api.Exports;
using Vitals.Core.Export;
using Vitals.Data.Entities;

namespace Vitals.Api.Contracts;

/// <summary>
/// A bulk export to start (sub-project 3 spec 3c, 4, 9): the systems a person chose (systemIds, 1 to 1,000), or every
/// system (no systemIds; Administrators only, the archived ones too when includeArchived is true), in one format.
/// </summary>
public sealed record StartBulkExportRequest
{
    /// <summary>html, pdf, docx, md or json: the format of each system's file.</summary>
    public string? Format { get; init; }

    /// <summary>The chosen systems' ids (1 to 1,000), archived or not. Without them, the export is of every system.</summary>
    public IReadOnlyList<Guid>? SystemIds { get; init; }

    /// <summary>Every system's export: archived systems too, marked "Archived". Not used with systemIds.</summary>
    public bool IncludeArchived { get; init; }

    /// <summary>Members this version doesn't know: each is refused, at its name, rather than ignored.</summary>
    [JsonExtensionData]
    public Dictionary<string, JsonElement>? Unknown { get; init; }
}

/// <summary>
/// A person's bulk export: waiting (its place in line, 1 when it is next), running (how many of how many systems, and
/// which now), ready (its file, its size, what is in it and when it is removed), failed (<c>failedBecause</c>: "system",
/// with the system in <c>current</c>; "storage", the .zip couldn't be written; "start", the systems or the theme
/// couldn't be read, or the account is no longer active; "size", the .zip grew past Storage:MaxBulkExportBytes, at the
/// system in <c>current</c>), or removed (<c>removedBecause</c>: "downloaded", "expired" after a day, or "replaced" by the
/// person's next one). <c>chosenCount</c> is how many systems were chosen, or null for every system; <c>notExported</c>
/// names chosen systems deleted before they could be exported.
/// </summary>
public sealed record BulkExportResponse(
    Guid Id,
    BulkExportState State,
    string Format,
    bool IncludeArchived,
    int? ChosenCount,
    DateTime StartedAt,
    string StartedBy,
    int? PlaceInLine,
    int Total,
    int Done,
    string? Current,
    string? FailedBecause,
    DateTime? FinishedAt,
    DateTime? ExpiresAt,
    string? FileName,
    long? SizeBytes,
    int SystemFiles,
    long JsonBytes,
    long ReadmeBytes,
    IReadOnlyList<string> NotExported,
    DateTime? RemovedAt,
    string? RemovedBecause)
{
    public static BulkExportResponse From(BulkExportJob job, int? placeInLine)
    {
        ArgumentNullException.ThrowIfNull(job);
        return new(
            job.Id,
            job.State,
            ExportFormats.Name(job.Format),
            job.IncludeArchived,
            job.Chosen?.Count,
            job.StartedAt,
            job.StartedBy,
            placeInLine,
            job.Total,
            job.Done,
            job.Current,
            job.Failure is { } failure ? JsonNamingPolicy.CamelCase.ConvertName(failure.ToString()) : null,
            job.FinishedAt,
            job.ExpiresAt,
            job.FileName,
            job.SizeBytes,
            job.SystemFiles,
            job.JsonBytes,
            job.ReadmeBytes,
            job.NotExported,
            job.RemovedAt,
            job.RemovedBecause is { } why ? JsonNamingPolicy.CamelCase.ConvertName(why.ToString()) : null);
    }
}

/// <summary>The person's newest bulk export since VITALS started, or null when they have had none.</summary>
public sealed record LatestBulkExportResponse(BulkExportResponse? Job);
