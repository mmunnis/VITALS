namespace Vitals.Data.Entities;

public enum TemplateAppliesTo
{
    System,
    Component,
}

public sealed class TemplateEntity
{
    public Guid Id { get; set; } = Guid.CreateVersion7();

    public required string Name { get; set; }

    public TemplateAppliesTo AppliesTo { get; set; }

    public string? Description { get; set; }

    /// <summary>Concurrency token, so two administrators cannot both create the next version.</summary>
    public int CurrentVersion { get; set; }

    public bool IsArchived { get; set; }

    public DateTime CreatedAt { get; set; }

    public required string CreatedBy { get; set; }

    public DateTime UpdatedAt { get; set; }

    public required string UpdatedBy { get; set; }
}

/// <summary>An immutable version of a template. The key is (TemplateId, Version).</summary>
public sealed class TemplateVersionEntity
{
    public Guid TemplateId { get; set; }

    public int Version { get; set; }

    /// <summary>The template definition (spec 4.2) as JSON text.</summary>
    public required string Definition { get; set; }

    public DateTime CreatedAt { get; set; }

    public required string CreatedBy { get; set; }
}

/// <summary>
/// A template's draft (the admin screens spec 4.4): the next version as Administrators edit it, saved as they go. A
/// template has at most one. It holds the whole definition, the version it was started from (0 for a template not yet
/// published) and who changed it last. Publishing makes it the next version and deletes it; so does discarding it.
/// </summary>
public sealed class TemplateDraftEntity
{
    /// <summary>The key, and the template's id.</summary>
    public Guid TemplateId { get; set; }

    /// <summary>The version the draft was started from, or brought up to; 0 for a template not yet published.</summary>
    public int BaseVersion { get; set; }

    /// <summary>The draft's definition as JSON text, problems and all: a draft saves whatever it holds.</summary>
    public required string Definition { get; set; }

    /// <summary>Changes at every save, so two Administrators can't overwrite each other's draft without knowing.</summary>
    public Guid ConcurrencyStamp { get; set; } = Guid.NewGuid();

    public DateTime CreatedAt { get; set; }

    public required string CreatedBy { get; set; }

    public DateTime UpdatedAt { get; set; }

    public required string UpdatedBy { get; set; }
}
