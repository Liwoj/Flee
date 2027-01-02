using System.Reflection;
using Flee.PublicTypes;

namespace FormulaExamples;

public static class EnumFlags
{
    public static BindingFlags PublicInstance()
    {
        var context = new ExpressionContext();
        context.Imports.AddType(typeof(BindingFlags), "BindingFlags");
        var expression = context.CompileGeneric<BindingFlags>(
            "BindingFlags.Public or BindingFlags.Instance");
        return expression.Evaluate();
    }
}
