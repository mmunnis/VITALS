using System.Reflection;

namespace Vitals.Api.Hosting;

/// <summary>
/// Microsoft.Extensions.ApiDescription.Server writes the OpenAPI document during the build by running Program.cs
/// inside its GetDocument.Insider tool (spec 3). Startup work (migrations, seeding, the database itself) is skipped
/// there, so the build never touches a database, and so are hosting startup assemblies such as SpaProxy, so the build
/// never starts the Angular dev server.
/// </summary>
public static class BuildTimeDocument
{
    public const string ToolAssemblyName = "GetDocument.Insider";

    public static bool IsGenerating => Assembly.GetEntryAssembly()?.GetName().Name == ToolAssemblyName;

    /// <summary>The arguments to build the host with: while the document is generated, no hosting startup assembly runs.</summary>
    public static string[] HostArguments(string[] args) => HostArguments(args, IsGenerating);

    public static string[] HostArguments(string[] args, bool isGenerating) =>
        isGenerating ? [.. args, $"--{WebHostDefaults.PreventHostingStartupKey}=true"] : args;
}
