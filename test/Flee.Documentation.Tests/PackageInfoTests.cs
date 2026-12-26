using System.Text.Json;
using System.Xml.Linq;
using Flee.PublicTypes;
using NUnit.Framework;

namespace Flee.Documentation.Tests;

public class PackageInfoTests
{
    [Test]
    public void InstallationPageMatchesLibraryProject()
    {
        var root = AppContext.BaseDirectory;
        var project = XDocument.Load(Path.Combine(root, "Flee.csproj.xml"));
        string Property(string name) => project.Descendants(name).Single().Value;
        using var document = JsonDocument.Parse(File.ReadAllText(Path.Combine(root, "package-info.json")));
        var info = document.RootElement;
        var targets = info.GetProperty("targets").EnumerateArray()
            .Select(target => target.GetProperty("tfm").GetString()).ToArray();

        Assert.That(targets, Is.EquivalentTo(Property("TargetFrameworks").Split(';')));
        Assert.That(info.GetProperty("packageId").GetString(), Is.EqualTo(Property("PackageId")));
        Assert.That(info.GetProperty("assemblyName").GetString(), Is.EqualTo(Property("AssemblyName")));
        Assert.That(typeof(ExpressionContext).Assembly.GetName().Name, Is.EqualTo(Property("AssemblyName")));
    }
}
