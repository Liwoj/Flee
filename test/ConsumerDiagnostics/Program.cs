using Flee.CalcEngine.PublicTypes;
using Flee.PublicTypes;

// Keep one call per line. List each expected diagnostic ID in its trailing comment.
var context = new ExpressionContext();
var clone = context.Clone();
var expression = context.CompileDynamic("42"); // IL3050
var generic = clone.CompileGeneric<int>("42"); // IL3050
_ = expression.Evaluate();
_ = generic.Evaluate();

var engine = new CalculationEngine();
engine.Add("answer", "42", context); // IL3050
var loader = engine.CreateBatchLoader();
loader.Add("total", "42", clone);
engine.BatchLoad(loader); // IL3050
engine.Recalculate();
_ = engine.GetResult("total");
_ = engine.GetResult<int>("total");

var simple = new SimpleCalcEngine();
simple.AddDynamic("answer", "42"); // IL3050
simple.AddGeneric<int>("total", "42"); // IL3050
