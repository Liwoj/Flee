using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Linq;
using System.Reflection;
using Flee.PublicTypes;

namespace Flee.Test.ExpressionTests;

[TestFixture]
public class ImportTests
{
    [Test]
    public void QualifiedMembersAndShortCastNamesUseTheSameType()
    {
        var context = new ExpressionContext();
        context.Options.ParseCulture = CultureInfo.InvariantCulture;
        context.Imports.RootImport.Add(new TypeImport(typeof(DateTime), useTypeNameAsNamespace: true));

        Assert.That(context.CompileDynamic("cast(DateTime.MinValue, datetime)").Evaluate(), Is.EqualTo(DateTime.MinValue));
        Assert.Throws<ExpressionCompileException>(() => context.CompileDynamic("MinValue"));
        context.Options.CaseSensitive = true;
        Assert.That(context.CompileDynamic("cast(DateTime.MinValue, DateTime)").Evaluate(), Is.EqualTo(DateTime.MinValue));
        ExpressionCompileException? error = Assert.Throws<ExpressionCompileException>(() =>
            context.CompileDynamic("cast(DateTime.MinValue, datetime)"));
        Assert.That(error!.Reason, Is.EqualTo(CompileExceptionReason.UndefinedName));
    }

    [TestCase("DateTime")]
    [TestCase("DateTime.DateTime")]
    public void ResolvingDateTimeStillRejectsNull(string target)
    {
        var context = new ExpressionContext();
        context.Options.ParseCulture = CultureInfo.InvariantCulture;
        context.Imports.RootImport.Add(new TypeImport(typeof(DateTime), useTypeNameAsNamespace: true));
        ExpressionCompileException? error = Assert.Throws<ExpressionCompileException>(() =>
            context.CompileDynamic($"cast(null, {target})"));
        Assert.That(error!.Reason, Is.EqualTo(CompileExceptionReason.InvalidExplicitCast));
    }

    [TestCase(false)]
    [TestCase(true)]
    public void ShortCastNamesPreferOrdinaryImportsThenTheFirstMatchingTypeContainer(bool secondIsContainer)
    {
        var context = new ExpressionContext();
        NamespaceImport root = context.Imports.RootImport;
        context.Options.ParseCulture = CultureInfo.InvariantCulture;
        root.Add(new TypeImport(typeof(System.Threading.Timer), useTypeNameAsNamespace: true));
        root.Add(new TypeImport(typeof(System.Timers.Timer), secondIsContainer));

        Type expected = secondIsContainer ? typeof(System.Threading.Timer) : typeof(System.Timers.Timer);
        Assert.That(context.CompileDynamic("cast(null, Timer)").Context.Options.ResultType, Is.EqualTo(expected));
        Assert.That(context.CompileDynamic("cast(null, Timer.Timer)").Context.Options.ResultType,
            Is.EqualTo(typeof(System.Threading.Timer)));
    }

    [Test]
    public void ShortCastNamesStayInsideTheirNamespace()
    {
        var context = new ExpressionContext();
        context.Options.ParseCulture = CultureInfo.InvariantCulture;
        var tools = new NamespaceImport("tools");
        tools.Add(new TypeImport(typeof(Uri), useTypeNameAsNamespace: true));
        context.Imports.RootImport.Add(tools);

        Assert.That(context.CompileDynamic("cast(null, tools.Uri)").Context.Options.ResultType, Is.EqualTo(typeof(Uri)));
        Assert.That(context.CompileDynamic("cast(null, tools.Uri.Uri)").Context.Options.ResultType, Is.EqualTo(typeof(Uri)));
        ExpressionCompileException? error = Assert.Throws<ExpressionCompileException>(() => context.CompileDynamic("cast(null, Uri)"));
        Assert.That(error!.Reason, Is.EqualTo(CompileExceptionReason.UndefinedName));
    }

    [Test]
    public void NestedImportsCanBeRemovedWithoutInvalidatingCompiledExpressionsOrClones()
    {
        var context = new ExpressionContext();
        var tools = new NamespaceImport("tools");
        var math = new TypeImport(typeof(Math), useTypeNameAsNamespace: true);
        tools.Add(math);
        context.Imports.RootImport.Add(tools);
        const string formula = "tools.Math.Abs(-2)";
        IDynamicExpression compiled = context.CompileDynamic(formula);
        ExpressionContext clone = context.Clone();

        Assert.That(tools.Remove(math), Is.True);
        Assert.That(tools.Contains(math), Is.False);
        Assert.That(compiled.Evaluate(), Is.EqualTo(2));
        Assert.That(clone.CompileDynamic(formula).Evaluate(), Is.EqualTo(2));
        ExpressionCompileException? error = Assert.Throws<ExpressionCompileException>(() => context.CompileDynamic(formula));
        Assert.That(error!.Reason, Is.EqualTo(CompileExceptionReason.UndefinedName));
    }

    [Test]
    public void NamespaceListsTheImportedTypeAndIndividualMethod()
    {
        var context = new ExpressionContext();
        NamespaceImport root = context.Imports.RootImport;
        MethodInfo method = typeof(Math).GetMethod(nameof(Math.Abs), new[] { typeof(int) })!;
        var abs = new MethodImport(method);
        var text = new TypeImport(typeof(string));
        root.Add(abs);
        root.Add(text);

        var copy = new ImportBase[root.Count];
        root.CopyTo(copy, 0);
        Assert.That(copy, Is.EquivalentTo(new ImportBase[] { abs, text }));
        Assert.That(root.Select(item => item.Name), Is.EquivalentTo(new[] { "Abs", "String" }));
        Assert.That(text.Target, Is.EqualTo(typeof(string)));
        Assert.That(text.GetMembers(MemberTypes.Method).Select(m => m.Name), Does.Contain("IsNullOrEmpty"));
        Assert.That(abs.Target, Is.EqualTo(method));
        Assert.That(abs.GetMembers(MemberTypes.Method), Is.EqualTo(new[] { method }));
        Assert.That(abs.GetMembers(MemberTypes.Property), Is.Empty);
        Assert.That(context.CompileDynamic("Abs(-5)").Evaluate(), Is.EqualTo(5));

        root.Clear();
        Assert.That(root.Count, Is.Zero);
        Assert.Throws<ExpressionCompileException>(() => context.CompileDynamic("Abs(-5)"));
    }

    [Test]
    public void AmbiguousImportsCanBeResolvedByQualifyingTheMethod()
    {
        var context = new ExpressionContext();
        context.Imports.AddType(typeof(Math));
        context.Imports.AddType(typeof(Other));
        context.Imports.AddType(typeof(Other), "other");
        ExpressionCompileException? error = Assert.Throws<ExpressionCompileException>(() => context.CompileDynamic("Abs(-3)"));
        Assert.That(error!.Reason, Is.EqualTo(CompileExceptionReason.AmbiguousMatch));
        Assert.That(context.CompileDynamic("other.Abs(-3)").Evaluate(), Is.EqualTo(103));
    }

    [Test]
    public void ImportedConstantsAndStaticFieldsCanBeUsedInExpressions()
    {
        var context = new ExpressionContext();
        context.Imports.AddType(typeof(Other), "other");
        Assert.That(context.CompileDynamic("other.Enabled").Evaluate(), Is.True);
        Assert.That(context.CompileDynamic("other.Label").Evaluate(), Is.EqualTo("label"));
        Assert.That(context.CompileDynamic("other.Start.Year").Evaluate(), Is.EqualTo(2026));
    }

    [Test]
    public void BuiltinCastNameTakesPrecedenceOverTypeContainer()
    {
        var context = new ExpressionContext();
        context.Options.ParseCulture = CultureInfo.InvariantCulture;
        context.Imports.RootImport.Add(new TypeImport(typeof(String), useTypeNameAsNamespace: true));
        Assert.That(context.CompileDynamic("cast(null, String)").Context.Options.ResultType, Is.EqualTo(typeof(string)));
        Assert.That(context.CompileDynamic("cast(null, String.String)").Context.Options.ResultType, Is.EqualTo(typeof(String)));
    }

    public sealed class String
    {
    }

    public static class Other
    {
        public const bool Enabled = true;
        public const string Label = "label";
        public static readonly DateTime Start = new DateTime(2026, 1, 1);
        public static int Abs(int value) => Math.Abs(value) + 100;
        private static int HiddenStatic() => 1;
    }

    [Test]
    public void InvalidImportsAreRejectedAtRegistration()
    {
        ExpressionImports imports = new ExpressionContext().Imports;
        MethodInfo instanceMethod = typeof(string).GetMethod(nameof(string.ToUpper), Type.EmptyTypes)!;
        MethodInfo nonPublicOnPublicType = typeof(Other).GetMethod("HiddenStatic", BindingFlags.Static | BindingFlags.NonPublic)!;
        MethodInfo publicOnPrivateType = typeof(NonPublicMethodHolder).GetMethod(nameof(NonPublicMethodHolder.PublicOnPrivate), BindingFlags.Static | BindingFlags.Public)!;
        var dynamicMethod = new System.Reflection.Emit.DynamicMethod("dyn", typeof(int), Type.EmptyTypes);

        var detached = new NamespaceImport("detached");
        detached.Add(new MethodImport(instanceMethod));

        using (Assert.EnterMultipleScope())
        {
            Assert.Throws<ArgumentException>(() => new NamespaceImport(""));
            Assert.Throws<ArgumentException>(() => imports.AddMethod("Unknown", typeof(Math), "tools"));
            Assert.Throws<ArgumentException>(() => imports.AddMethod(instanceMethod, "tools"));
            Assert.Throws<ArgumentException>(() => imports.AddMethod(nonPublicOnPublicType, "tools"));
            Assert.Throws<ArgumentException>(() => imports.AddMethod(publicOnPrivateType, "tools"));
            Assert.Throws<ArgumentException>(() => imports.AddMethod(dynamicMethod, "tools"));
            Assert.Throws<ArgumentException>(() => imports.RootImport.Add(new MethodImport(instanceMethod)));
            Assert.Throws<ArgumentException>(() => imports.RootImport.Add(new MethodImport(nonPublicOnPublicType)));
            Assert.Throws<ArgumentException>(() => imports.RootImport.Add(new MethodImport(publicOnPrivateType)));
            Assert.Throws<ArgumentException>(() => imports.RootImport.Add(new MethodImport(dynamicMethod)));
            Assert.Throws<ArgumentException>(() => imports.RootImport.Add(detached));
            Assert.That(imports.RootImport.Count, Is.Zero);
        }
    }

    private static class NonPublicMethodHolder
    {
        public static int PublicOnPrivate() => 1;
    }

    [Test]
    public void RootMethodImportDoesNotShadowSameNamedVariableOrNamespace()
    {
        var context = new ExpressionContext();
        context.Imports.AddMethod(typeof(Math).GetMethod(nameof(Math.Abs), new[] { typeof(int) })!, "");
        context.Variables["Abs"] = 42;

        using (Assert.EnterMultipleScope())
        {
            Assert.That(context.CompileGeneric<int>("Abs").Evaluate(), Is.EqualTo(42));
            Assert.That(context.CompileGeneric<int>("Abs(-7)").Evaluate(), Is.EqualTo(7));
        }

        var nsContext = new ExpressionContext();
        nsContext.Options.ParseCulture = System.Globalization.CultureInfo.InvariantCulture;
        nsContext.Imports.AddMethod(typeof(Math).GetMethod(nameof(Math.Abs), new[] { typeof(int) })!, "");
        nsContext.Imports.AddType(typeof(Math), "Abs");
        nsContext.Imports.AddType(typeof(Convert), "Abs");

        using (Assert.EnterMultipleScope())
        {
            Assert.That(nsContext.CompileGeneric<int>("Abs(-7)").Evaluate(), Is.EqualTo(7));
            Assert.That(nsContext.CompileGeneric<double>("Abs.Sqrt(4.0)").Evaluate(), Is.EqualTo(2.0));
            Assert.That(nsContext.CompileGeneric<int>("Abs.ToInt32(true)").Evaluate(), Is.EqualTo(1));
            Assert.That(nsContext.Imports.RootImport.Count(i => i is NamespaceImport), Is.EqualTo(1));
        }
    }

#if NET5_0_OR_GREATER
    [Test]
    public void TrimmingDependenciesCoverAllBuiltinImports()
    {
        ExpressionImports imports = new ExpressionContext().Imports;
        imports.ImportBuiltinTypes();
        IEnumerable<Type> targets = imports.RootImport.SelectMany(ns => ns).OfType<TypeImport>().Select(import => import.Target);

        const DynamicallyAccessedMemberTypes required = DynamicallyAccessedMemberTypes.PublicMethods
            | DynamicallyAccessedMemberTypes.PublicFields | DynamicallyAccessedMemberTypes.PublicProperties;
        IEnumerable<Type?> preserved = typeof(ExpressionImports).GetMethod(nameof(ExpressionImports.ImportBuiltinTypes))!
            .GetCustomAttributes<DynamicDependencyAttribute>()
            .Where(dependency => (dependency.MemberTypes & required) == required)
            .Select(dependency => dependency.Type);

        Assert.That(preserved, Is.EquivalentTo(targets));
    }
#endif

    [Test]
    public void DuplicateImportsDoNotCauseAmbiguousMatch()
    {
        var context = new ExpressionContext();
        context.Imports.AddType(typeof(Math));
        context.Imports.AddType(typeof(Math));
        context.Imports.AddMethod(typeof(Math).GetMethod(nameof(Math.Abs), new[] { typeof(int) })!, "");
        context.Imports.AddMethod(typeof(Math).GetMethod(nameof(Math.Abs), new[] { typeof(int) })!, "");
        context.Imports.ImportBuiltinTypes();
        context.Imports.ImportBuiltinTypes();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(context.CompileGeneric<int>("Abs(-5)").Evaluate(), Is.EqualTo(5));
            Assert.That(context.CompileGeneric<double>("PI").Evaluate(), Is.EqualTo(Math.PI));
            Assert.That(context.CompileGeneric<int>("int.Parse(\"42\")").Evaluate(), Is.EqualTo(42));
        }

        // Genuine ambiguity between distinct types is preserved.
        context.Imports.AddType(typeof(Other));
        ExpressionCompileException? error = Assert.Throws<ExpressionCompileException>(() => context.CompileDynamic("Abs(-5)"));
        Assert.That(error?.Reason, Is.EqualTo(CompileExceptionReason.AmbiguousMatch));
    }

    [Test]
    public void ImportsCompareUnequalToNull()
    {
        MethodInfo method = typeof(Math).GetMethod(nameof(Math.Abs), new[] { typeof(int) })!;

        using (Assert.EnterMultipleScope())
        {
            Assert.That(new TypeImport(typeof(Math)).Equals(null), Is.False);
            Assert.That(new MethodImport(method).Equals(null), Is.False);
            Assert.That(new NamespaceImport("tools").Equals(null), Is.False);
        }
    }

    [Test]
    public void DetachedNamespaceImportSupportsEqualsContainsAndRemove()
    {
        var parent = new NamespaceImport("outer");
        var child = new NamespaceImport("inner");
        var sameNameDifferentCase = new NamespaceImport("INNER");
        var other = new NamespaceImport("other");

        parent.Add(child);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(child.Equals(sameNameDifferentCase), Is.True);
            Assert.That(child.Equals(other), Is.False);
            Assert.That(parent.Contains(child), Is.True);
            Assert.That(parent.Contains(sameNameDifferentCase), Is.True);
            Assert.That(parent.Contains(other), Is.False);
            Assert.That(parent.Remove(child), Is.True);
            Assert.That(parent.Count, Is.Zero);
        }
    }
}
