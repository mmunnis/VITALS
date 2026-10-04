using System.Reflection;

namespace Vitals.Api.Hosting;

/// <summary>
/// Microsoft.Extensions.ApiDescription.Server writes the OpenAPI document during the build by running Program.cs
/// inside its GetDocument.Insider tool (spec 3). Startup work (migrations, seeding, the database itself) is skipped
/// there, so the build never touches a database.
/// </summary>
public static class BuildTimeDocument
{
    public const string ToolAssemblyName = "GetDocument.Insider";

    public static bool IsGenerating => Assembly.GetEntryAssembly()?.GetName().Name == ToolAssemblyName;
}
