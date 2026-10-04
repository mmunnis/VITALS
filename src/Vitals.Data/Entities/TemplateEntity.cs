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
