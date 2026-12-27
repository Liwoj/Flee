using System.Text.Json;
using System.Xml.Linq;
using Flee.PublicTypes;
using NuGet.Frameworks;
using NUnit.Framework;

namespace Flee.Documentation.Tests;

public class PackageInfoTests
{
    [Test]
    public void ConsumerTargetsSelectTheDocumentedBuild()
    {
        using var document = JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "package-info.json")));
        JsonElement info = document.RootElement;
        NuGetFramework[] builds = info.GetProperty("targets").EnumerateArray()
            .Select(target => NuGetFramework.ParseFolder(target.GetProperty("tfm").GetString()!)).ToArray();
        var reducer = new FrameworkReducer();
        foreach (JsonElement consumer in info.GetProperty("applications").EnumerateArray())
        {
            string tfm = consumer.GetProperty("tfm").GetString()!;
            NuGetFramework? nearest = reducer.GetNearest(NuGetFramework.ParseFolder(tfm), builds);
            Assert.That(nearest?.GetShortFolderName(), Is.EqualTo(consumer.GetProperty("asset").GetString()), tfm);
        }
    }

    [Test]
    public void DeploymentExampleIdentifiesAndExercisesTheLoadedAssembly()
    {
        (string? name, string? framework) = DeploymentCheck.IdentifyAssembly();
        Assert.That(name, Does.StartWith("Flee, Version=1.0.0.0,"));
        Assert.That(framework, Is.EqualTo(".NETCoreApp,Version=v10.0"));
        DeploymentCheck.Verify();
    }

    [Test]
    public void InstallationPageMatchesLibraryProject()
    {
        string root = AppContext.BaseDirectory;
        var project = XDocument.Load(Path.Combine(root, "Flee.csproj.xml"));
        string Property(string name) => project.Descendants(name).Single().Value;
        using var document = JsonDocument.Parse(File.ReadAllText(Path.Combine(root, "package-info.json")));
        JsonElement info = document.RootElement;
        string?[] targets = info.GetProperty("targets").EnumerateArray()
            .Select(target => target.GetProperty("tfm").GetString()).ToArray();

        Assert.That(targets, Is.EquivalentTo(Property("TargetFrameworks").Split(';')));
        Assert.That(info.GetProperty("packageId").GetString(), Is.EqualTo(Property("PackageId")));
        Assert.That(info.GetProperty("assemblyName").GetString(), Is.EqualTo(Property("AssemblyName")));
        Assert.That(typeof(ExpressionContext).Assembly.GetName().Name, Is.EqualTo(Property("AssemblyName")));
    }
}
