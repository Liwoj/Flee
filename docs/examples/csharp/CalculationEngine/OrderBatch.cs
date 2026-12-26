using System.Collections.Generic;
using System.Globalization;
using Flee.CalcEngine.PublicTypes;
using Flee.PublicTypes;

namespace FormulaExamples;

public sealed record FormulaDefinition(string Name, string Expression);

public sealed record OrderBatch(CalculationEngine Engine, ExpressionContext Context)
{
    public static OrderBatch Build(IEnumerable<FormulaDefinition> definitions, int units)
    {
        var context = new ExpressionContext();
        context.Options.ParseCulture = CultureInfo.InvariantCulture;
        context.Variables["units"] = units;

        var engine = new CalculationEngine();
        var loader = engine.CreateBatchLoader();
        foreach (var definition in definitions)
        {
            loader.Add(definition.Name, definition.Expression, context);
        }

        engine.BatchLoad(loader);
        return new OrderBatch(engine, context);
    }
}
