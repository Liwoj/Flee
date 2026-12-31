using System;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using Flee.CalcEngine.PublicTypes;
using Flee.PublicTypes;

namespace Flee.Test.ExpressionTests;

[TestFixture]
public class CloneTests
{
    [Test]
    public void CloneSharesExpressionVariablesUntilReassigned(
        [Values] bool cloneContext, [Values] bool dynamicSubtotal, [Values] bool dynamicTotal)
    {
        IExpression CompileSubtotal(ExpressionContext context) => dynamicSubtotal
            ? context.CompileDynamic("units * 12")
            : context.CompileGeneric<int>("units * 12");

        IExpression CompileTotal(ExpressionContext context) => dynamicTotal
            ? context.CompileDynamic("subtotal + 5")
            : context.CompileGeneric<int>("subtotal + 5");

        int Evaluate(IExpression total) => dynamicTotal
            ? (int)((IDynamicExpression)total).Evaluate()
            : ((IGenericExpression<int>)total).Evaluate();

        var context = new ExpressionContext();
        context.Variables["units"] = 2;
        IExpression subtotal = CompileSubtotal(context);
        context.Variables["subtotal"] = subtotal;
        IExpression original = CompileTotal(context);
        IExpression clone = cloneContext ? CompileTotal(context.Clone()) : original.Clone();

        clone.Context.Variables["units"] = 3;
        Assert.That(clone.Context.Variables["subtotal"], Is.SameAs(subtotal));
        Assert.That(Evaluate(clone), Is.EqualTo(29));

        context.Variables["units"] = 4;
        Assert.That(Evaluate(clone), Is.EqualTo(53));

        clone.Context.Variables["subtotal"] = CompileSubtotal(clone.Context);
        Assert.That(Evaluate(clone), Is.EqualTo(41));
        Assert.That(Evaluate(original), Is.EqualTo(53));
    }

    [Test]
    public void CloneSharesStoredObjectsButIsolatesAssignments([Values] bool cloneContext)
    {
        var context = new ExpressionContext();
        int[] items = new[] { 1 };
        context.Variables["items"] = items;
        context.Variables["units"] = 2;
        IGenericExpression<int> original = context.CompileGeneric<int>("items[0] + units");
        IGenericExpression<int> clone = cloneContext
            ? context.Clone().CompileGeneric<int>(original.Text)
            : (IGenericExpression<int>)original.Clone();

        items[0] = 10;
        clone.Context.Variables["units"] = 3;
        Assert.That(clone.Evaluate(), Is.EqualTo(13));
        Assert.That(original.Evaluate(), Is.EqualTo(12));

        clone.Context.Variables["items"] = new[] { 20 };
        Assert.That(clone.Evaluate(), Is.EqualTo(23));
        Assert.That(original.Evaluate(), Is.EqualTo(12));
    }

    [Test]
    public void ClonedSimpleCalcEngineExpressionReadsCurrentDependencyInputs()
    {
        var engine = new SimpleCalcEngine();
        engine.Context.Variables["units"] = 2;
        engine.AddGeneric<int>("subtotal", "units * 12");
        engine.AddDynamic("total", "subtotal + 5");
        var clone = (IDynamicExpression)engine["total"].Clone();

        Assert.That(clone.Evaluate(), Is.EqualTo(29));
        engine["subtotal"].Context.Variables["units"] = 4;
        Assert.That(clone.Evaluate(), Is.EqualTo(53));
    }

    [Test]
    public void ClonedCalculationEngineExpressionReadsUpdatedResultsAfterRecalculation()
    {
        var context = new ExpressionContext();
        context.Variables["units"] = 2;
        var engine = new CalculationEngine();
        engine.Add("subtotal", "units * 12", context);
        engine.Add("total", "subtotal + 5", context);
        var clone = (IDynamicExpression)engine.GetExpression("total").Clone();

        context.Variables["units"] = 4;
        Assert.That(clone.Evaluate(), Is.EqualTo(29));
        engine.Recalculate("subtotal");
        Assert.That(clone.Evaluate(), Is.EqualTo(53));
    }

    [Test]
    public void ChangingCaseSensitivityOnlyResetsTheClonesVariables()
    {
        var original = new ExpressionContext();
        original.Variables["amount"] = 42;
        ExpressionContext clone = original.Clone();

        clone.Options.CaseSensitive = true;

        using (Assert.EnterMultipleScope())
        {
            Assert.That(clone.Variables.ContainsKey("amount"), Is.False);
            Assert.That(original.Variables["AMOUNT"], Is.EqualTo(42));
        }
    }

    [Test]
    public void ClonesKeepExistingImportsAndIsolateNewOnes()
    {
        var original = new ExpressionContext();
        original.Imports.AddType(typeof(Math), "Numbers");
        ExpressionContext clone = original.Clone();

        clone.Imports.AddType(typeof(Convert), "Numbers");
        original.Imports.AddType(typeof(string), "Text");

        using (Assert.EnterMultipleScope())
        {
            Assert.That(clone.CompileDynamic("Numbers.Abs(-2)").Evaluate(), Is.EqualTo(2));
            Assert.That(clone.CompileDynamic("Numbers.ToInt32(true)").Evaluate(), Is.EqualTo(1));
            Assert.Throws<ExpressionCompileException>(() => original.CompileDynamic("Numbers.ToInt32(true)"));
            Assert.Throws<ExpressionCompileException>(() => clone.CompileDynamic("Text.IsNullOrEmpty(\"\")"));
        }
    }

    [TestCase(false, false)]
    [TestCase(true, false)]
    [TestCase(false, true)]
    [TestCase(true, true)]
    public void LiveExpressionReleasesDiscardedClones(bool cloneTemplate, bool importType)
    {
        var context = new ExpressionContext();
        if (importType)
        {
            context.Imports.AddType(typeof(Math), "Math");
        }
        IDynamicExpression original = (cloneTemplate ? context.Clone() : context).CompileDynamic("1 + 2");
        WeakReference[] variables = DiscardClones(original);

        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();

        Assert.That(Array.FindAll(variables, reference => reference.IsAlive), Is.Empty);
        GC.KeepAlive(original);
    }

    [Test]
    public void ClonePreservesVariableAndFunctionHandlersIndependently()
    {
        var context = new ExpressionContext();
        context.Variables.ResolveVariableType += (_, e) => e.VariableType = typeof(int);
        context.Variables.ResolveVariableValue += (_, e) => e.VariableValue = 42;
        context.Variables.ResolveFunction += (_, e) => e.ReturnType = typeof(int);
        context.Variables.InvokeFunction += (_, e) => e.Result = 10;

        ExpressionContext clonedContext = context.Clone();
        Assert.That(clonedContext.CompileGeneric<int>("x + fn()").Evaluate(), Is.EqualTo(52));

        IGenericExpression<int> original = context.CompileGeneric<int>("x + fn()");
        var clone = (IGenericExpression<int>)original.Clone();
        Assert.That(clone.Evaluate(), Is.EqualTo(52));

        clone.Context.Variables.ResolveVariableValue += (_, e) => e.VariableValue = 100;
        clone.Context.Variables.InvokeFunction += (_, e) => e.Result = 20;

        Assert.That(clone.Evaluate(), Is.EqualTo(120));
        Assert.That(original.Evaluate(), Is.EqualTo(52));
    }

    [Test]
    [NonParallelizable]
    public void EmittedAssemblyIsCollectibleAfterTheLastCloneIsReleased()
    {
        WeakReference assembly = CheckCloneLifetime();
        for (int i = 0; i < 5 && assembly.IsAlive; i++)
        {
            GC.Collect();
            GC.WaitForPendingFinalizers();
        }

        Assert.That(assembly.IsAlive, Is.False);
    }

    // Separate stack frames prevent the JIT from extending the original or clone lifetime across collections.
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static WeakReference CheckCloneLifetime()
    {
        IGenericExpression<int> clone = CreateClone(out WeakReference assembly);
        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();
        Assert.That(assembly.IsAlive, Is.True);
        Assert.That(clone.Evaluate(), Is.EqualTo(5));
        GC.KeepAlive(clone);
        return assembly;
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static IGenericExpression<int> CreateClone(out WeakReference assembly)
    {
        var context = new ExpressionContext();
        context.Options.EmitToAssembly = true;
        Assembly[] previous = AppDomain.CurrentDomain.GetAssemblies();
        IGenericExpression<int> original = context.CompileGeneric<int>("2 + 3");
        GC.Collect();
        Assembly emitted = AppDomain.CurrentDomain.GetAssemblies().Except(previous)
            .Single(a => a.IsDynamic && a.GetName().Name == "FleeExpression");
        assembly = new WeakReference(emitted);
        return (IGenericExpression<int>)original.Clone();
    }

    [Test]
    public void CompilingFromCalculationEngineOrClonedContextDoesNotCorruptEngineOrOptions([Values] bool emitToAssembly)
    {
        var engine = new CalculationEngine();
        var context = new ExpressionContext();
        context.Options.EmitToAssembly = emitToAssembly;
        engine.Add("entry", "42", context);
        engine.Add("dependent", "entry + 1", context);

        IExpression entryExpr = engine.GetExpression("entry");
        IExpression dependentExpr = engine.GetExpression("dependent");

        // Cloning a dependent engine expression still evaluates against the engine.
        var dependentClone = (IDynamicExpression)dependentExpr.Clone();
        Assert.That(dependentClone.Evaluate(), Is.EqualTo(43));

        // Compiling from the expression's context, its clone, or a cloned expression's context
        // must not overwrite the engine atom or mutate the original expression's options.
        IGenericExpression<string> fromOriginalContext = entryExpr.Context.CompileGeneric<string>("\"other\"");
        IDynamicExpression fromClonedContext = entryExpr.Context.Clone().CompileDynamic("1");
        IDynamicExpression fromClonedExprContext = entryExpr.Clone().Context.CompileDynamic("2");

        using (Assert.EnterMultipleScope())
        {
            Assert.That(fromOriginalContext.Evaluate(), Is.EqualTo("other"));
            Assert.That(fromClonedContext.Evaluate(), Is.EqualTo(1));
            Assert.That(fromClonedExprContext.Evaluate(), Is.EqualTo(2));
            Assert.That(engine.GetResult<int>("entry"), Is.EqualTo(42));
            Assert.That(engine.GetResult<int>("dependent"), Is.EqualTo(43));
            Assert.That(entryExpr.Context.Options.ResultType, Is.EqualTo(typeof(int)));
            Assert.That(entryExpr.Context.Clone().CalculationEngine, Is.Null);
        }

        // SimpleCalcEngine expressions also reset NoClone after compilation.
        var simpleEngine = new SimpleCalcEngine();
        simpleEngine.Context.Options.EmitToAssembly = emitToAssembly;
        simpleEngine.AddGeneric<int>("a", "10");
        simpleEngine.AddDynamic("b", "a + 1");
        Assert.That(((IDynamicExpression)simpleEngine["b"]).Evaluate(), Is.EqualTo(11));
        IExpression simpleExpr = simpleEngine["a"];
        IGenericExpression<string> compiledFromSimple = simpleExpr.Context.CompileGeneric<string>("\"text\"");

        using (Assert.EnterMultipleScope())
        {
            Assert.That(compiledFromSimple.Evaluate(), Is.EqualTo("text"));
            Assert.That(simpleExpr.Context.Options.ResultType, Is.EqualTo(typeof(int)));
        }
    }

    // End the lifetime of stack references to discarded expressions before collecting.
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static WeakReference[] DiscardClones(IDynamicExpression original)
    {
        var references = new WeakReference[10];
        for (int i = 0; i < references.Length; i++)
        {
            IExpression clone = original.Clone();
            references[i] = new WeakReference(clone.Context.Variables);
        }
        return references;
    }
}
