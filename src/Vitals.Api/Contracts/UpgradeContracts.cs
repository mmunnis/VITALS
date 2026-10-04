using Vitals.Api.Http;
using Vitals.Data.Records;

namespace Vitals.Api.Contracts;

public sealed record UpgradeTemplateRequest
{
    /// <summary>The stamp the editor read.</summary>
    public required Guid ConcurrencyStamp { get; init; }
}

/// <summary>
/// The record on its template's newest version, and the errors of values it carried over that fail the new version's
/// rules, keyed by path like a validation problem. The record is saved all the same; the editor fixes the values in the
/// next save (spec 11).
/// </summary>
public sealed record UpgradeTemplateResponse(RecordResponse Record, IReadOnlyDictionary<string, string[]> Errors)
{
    public static UpgradeTemplateResponse From(UpgradeOutcome outcome) =>
        new(RecordResponse.From(outcome.Record), ApiResults.Errors(outcome.Errors));
}
