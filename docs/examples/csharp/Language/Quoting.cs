using Flee.PublicTypes;

namespace FormulaExamples;

public static class Quoting
{
    public static (bool Escaped, bool Raw) Compare(string name)
    {
        var context = new ExpressionContext();
        context.Variables["name"] = name;

        var escaped = context.CompileGeneric<bool>("name = \"Alice\"");
        var raw = context.CompileGeneric<bool>(
            """
            name = "Alice"
            """
        );

        return (escaped.Evaluate(), raw.Evaluate());
    }
}
