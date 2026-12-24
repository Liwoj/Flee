using System;
using System.Linq;
using System.Reflection;
using Flee.PublicTypes;
using NUnit.Framework;

namespace Flee.Test.ExpressionTests
{
    [TestFixture]
    public class ImportTests
    {
        [Test]
        public void NestedImportsCanBeRemovedWithoutInvalidatingCompiledExpressionsOrClones()
        {
            var context = new ExpressionContext();
            var tools = new NamespaceImport("tools");
            var math = new TypeImport(typeof(Math), useTypeNameAsNamespace: true);
            tools.Add(math);
            context.Imports.RootImport.Add(tools);
            const string formula = "tools.Math.Abs(-2)";
            var compiled = context.CompileDynamic(formula);
            var clone = context.Clone();

            Assert.That(tools.Remove(math), Is.True);
            Assert.That(tools.Contains(math), Is.False);
            Assert.That(compiled.Evaluate(), Is.EqualTo(2));
            Assert.That(clone.CompileDynamic(formula).Evaluate(), Is.EqualTo(2));
            var error = Assert.Throws<ExpressionCompileException>(() => context.CompileDynamic(formula));
            Assert.That(error!.Reason, Is.EqualTo(CompileExceptionReason.UndefinedName));
        }

        [Test]
        public void NamespaceListsTheImportedTypeAndIndividualMethod()
        {
            var context = new ExpressionContext();
            var root = context.Imports.RootImport;
            var method = typeof(Math).GetMethod(nameof(Math.Abs), new[] { typeof(int) })!;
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
            var error = Assert.Throws<ExpressionCompileException>(() => context.CompileDynamic("Abs(-3)"));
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

        public static class Other
        {
            public const bool Enabled = true;
            public const string Label = "label";
            public static readonly DateTime Start = new DateTime(2026, 1, 1);
            public static int Abs(int value) => Math.Abs(value) + 100;
        }

        [Test]
        public void InvalidImportsAreRejectedAtRegistration()
        {
            var imports = new ExpressionContext().Imports;
            Assert.Throws<ArgumentException>(() => new NamespaceImport(""));
            Assert.Throws<ArgumentException>(() => imports.AddMethod("Unknown", typeof(Math), "tools"));
            Assert.That(imports.RootImport.Count, Is.Zero);
        }
    }
}
