namespace Flee.InternalTypes;

internal static class CompilationRequirements
{
    internal const string DynamicCode = "Flee emits IL at runtime to compile expressions. Native AOT is unsupported.";

    internal const string ExpressionMembers =
        "Flee resolves members by name during compilation. Preserve application members used by expressions, " +
        "including members on returned objects.";

    internal const string Dependencies =
        "Dependency discovery looks up names before compilation. Preserve owner and imported fields and properties used by expressions.";
}
