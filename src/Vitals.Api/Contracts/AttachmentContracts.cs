using Vitals.Data.Attachments;

namespace Vitals.Api.Contracts;

/// <summary>
/// An attachment's metadata. Download it from <c>GET /api/v1/attachments/{id}</c>; rich text refers to it as
/// <c>attachment:{id}</c> and an attachment field by its id.
/// </summary>
/// <param name="ContentType">Derived from the file's extension, never taken from the upload.</param>
/// <param name="Sha256">The SHA-256 of the content, lower-case hex.</param>
/// <param name="Inline">True for PNG, JPEG, GIF and WebP images, which browsers may show in place; everything else downloads.</param>
public sealed record AttachmentResponse(
    Guid Id,
    Guid RecordId,
    string FileName,
    string ContentType,
    long SizeBytes,
    string Sha256,
    bool Inline,
    DateTime UploadedAt,
    string UploadedBy)
{
    public static AttachmentResponse From(AttachmentDetails a) =>
        new(a.Id, a.RecordId, a.FileName, a.ContentType, a.SizeBytes, a.Sha256, a.Inline, a.UploadedAt, a.UploadedBy);
}
