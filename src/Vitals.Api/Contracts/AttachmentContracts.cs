using Vitals.Data.Attachments;

namespace Vitals.Api.Contracts;

/// <summary>
/// An attachment's metadata. Download it from <c>GET /api/v1/attachments/{id}</c>; rich text refers to it as
/// <c>attachment:{id}</c> and an attachment field by its id.
/// </summary>
/// <param name="ContentType">Derived from the file's extension, never taken from the upload.</param>
/// <param name="Sha256">The SHA-256 of the content, lower-case hex.</param>
/// <param name="Inline">True for PNG, JPEG, GIF and WebP images, which browsers may show in place; everything else downloads.</param>
/// <param name="Available">False when its file couldn't be moved into the database (it was missing or had changed): it can't be downloaded until an editor uploads it again.</param>
public sealed record AttachmentResponse(
    Guid Id,
    Guid RecordId,
    string FileName,
    string ContentType,
    long SizeBytes,
    string Sha256,
    bool Inline,
    DateTime UploadedAt,
    string UploadedBy,
    bool Available)
{
    public static AttachmentResponse From(AttachmentDetails a) =>
        new(a.Id, a.RecordId, a.FileName, a.ContentType, a.SizeBytes, a.Sha256, a.Inline, a.UploadedAt, a.UploadedBy, a.Available);
}

/// <summary>
/// What an upload may be (Storage settings), so a browser can refuse a file before sending it. The API still checks
/// every upload, its content included.
/// </summary>
/// <param name="MaxBytes">The largest file accepted, in bytes.</param>
/// <param name="MaxSizeText">The same, as people read it: "25 MB".</param>
/// <param name="Extensions">The allowed file extensions, lower case, without a dot.</param>
public sealed record UploadLimitsResponse(long MaxBytes, string MaxSizeText, IReadOnlyList<string> Extensions)
{
    public static UploadLimitsResponse From(StorageOptions storage) => new(storage.MaxAttachmentBytes, storage.MaxSizeText, storage.Extensions);
}
