using Vitals.Api.Hosting;

namespace Vitals.Api.Tests;

public class BuildTimeDocumentTests
{
    [Fact]
    public void The_build_writes_the_openapi_document()
    {
        var root = new DirectoryInfo(AppContext.BaseDirectory);
        while (root is not null && !File.Exists(Path.Combine(root.FullName, "Vitals.slnx")))
        {
            root = root.Parent;
        }

        Assert.NotNull(root);
        var document = File.ReadAllText(Path.Combine(root.FullName, "artifacts", "openapi", "Vitals.Api.json"));
        Assert.Contains("\"/api/v1/auth/login\"", document, StringComparison.Ordinal);
        Assert.Contains("\"/api/v1/users/{id}/reset-password\"", document, StringComparison.Ordinal);
    }

    [Fact]
    public void Startup_work_runs_outside_document_generation()
    {
        Assert.False(BuildTimeDocument.IsGenerating);
    }
}
