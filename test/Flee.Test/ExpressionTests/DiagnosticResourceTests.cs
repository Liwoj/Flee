using System;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Resources;
using Flee.PublicTypes;

namespace Flee.Test.ExpressionTests;

[TestFixture]
public class DiagnosticResourceTests
{
    [TestCase("CompileErrorResourceKeys", "CompileErrors")]
    [TestCase("GeneralErrorResourceKeys", "GeneralErrors")]
    public void NeutralResources_RequiredKeys_HaveMessages(string keyTypeName, string resourceName)
    {
        Assembly assembly = typeof(ExpressionContext).Assembly;
        Type keyType = assembly.GetType($"Flee.Resources.{keyTypeName}", throwOnError: true)!;
        FieldInfo[] fields = keyType
            .GetFields(BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly)
            .Where(field => field.IsLiteral && field.FieldType == typeof(string))
            .ToArray();
        var resources = new ResourceManager($"Flee.Resources.{resourceName}", assembly);

        Assert.That(fields, Is.Not.Empty);
        using (Assert.EnterMultipleScope())
        {
            foreach (FieldInfo field in fields)
            {
                string? key = (string?)field.GetRawConstantValue();
                string? message = key is null ? null : resources.GetString(key, CultureInfo.InvariantCulture);

                Assert.That(
                    string.IsNullOrWhiteSpace(message),
                    Is.False,
                    $"Missing or blank neutral {resourceName} message for {keyTypeName}.{field.Name} ('{key}').");
            }
        }
    }
}
