using System;
using System.Reflection;
using Flee.CalcEngine.PublicTypes;
using Flee.PublicTypes;

// Keep one call per line. List each expected diagnostic ID in its trailing comment.
var context = new ExpressionContext();
var clone = context.Clone();
var expression = context.CompileDynamic("42"); // IL3050 IL2026
var generic = clone.CompileGeneric<int>("42"); // IL3050 IL2026
_ = expression.Evaluate();
_ = generic.Evaluate();

var engine = new CalculationEngine();
engine.Add("answer", "42", context); // IL3050 IL2026
var loader = engine.CreateBatchLoader();
loader.Add("total", "42", clone); // IL2026
engine.BatchLoad(loader); // IL3050 IL2026
engine.Recalculate();
_ = engine.GetResult("total");
_ = engine.GetResult<int>("total");

var simple = new SimpleCalcEngine();
simple.AddDynamic("answer", "42"); // IL3050 IL2026
simple.AddGeneric<int>("total", "42"); // IL3050 IL2026

var imports = context.Imports;
imports.AddType(typeof(Math));
imports.AddType(typeof(Math), "math");
imports.ImportBuiltinTypes();
var typeImport = new TypeImport(typeof(Math));
_ = typeImport.GetMembers(MemberTypes.Method); // IL2026
var method = typeof(Math).GetMethod(nameof(Math.Sqrt), new[] { typeof(double) });
imports.AddMethod(method, "existing");
imports.AddMethod(nameof(Math.Sqrt), typeof(Math), "named"); // IL2026
_ = context.Variables.GetVirtualPropertyValueInternal<int>("Length", "text"); // IL2026
