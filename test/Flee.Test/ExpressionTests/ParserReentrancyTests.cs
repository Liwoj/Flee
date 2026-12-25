using System.Globalization;
using System.Reflection;
using Flee.PublicTypes;
using NUnit.Framework;

namespace Flee.Test.ExpressionTests
{
    [TestFixture]
    public class ParserReentrancyTests
    {
        [TestCase("v + 1", false)]
        [TestCase("v + 1", true)]
        [TestCase("f() + 1", false)]
        [TestCase("f() + 1", true)]
        public void ResolverCanCompileWithoutTruncatingOuterExpression(string formula, bool useClone)
        {
            var context = new ExpressionContext();
            var inner = useClone ? context.Clone() : context;
            context.Variables.ResolveVariableType += (_, e) =>
            {
                Assert.That(inner.CompileDynamic("1 + 2").Evaluate(), Is.EqualTo(3));
                e.VariableType = typeof(int);
            };
            context.Variables.ResolveVariableValue += (_, e) => e.VariableValue = 7;
            context.Variables.ResolveFunction += (_, e) =>
            {
                Assert.That(inner.CompileGeneric<int>("1 + 2").Evaluate(), Is.EqualTo(3));
                e.ReturnType = typeof(int);
            };
            context.Variables.InvokeFunction += (_, e) => e.Result = 7;

            Assert.That(context.CompileDynamic(formula).Evaluate(), Is.EqualTo(8));
            Assert.That(context.CompileGeneric<int>(formula).Evaluate(), Is.EqualTo(8));
        }

        [Test]
        public void RecreatingParserInResolverDoesNotReplaceOuterParser()
        {
            var context = new ExpressionContext();
            context.Options.ParseCulture = CultureInfo.InvariantCulture;
            context.Variables.ResolveVariableType += (_, e) =>
            {
                context.ParserOptions.FunctionArgumentSeparator = ';';
                context.ParserOptions.RecreateParser();
                Assert.That(context.CompileDynamic("if(true; 2; 3)").Evaluate(), Is.EqualTo(2));
                e.VariableType = typeof(int);
            };
            context.Variables.ResolveVariableValue += (_, e) => e.VariableValue = 7;

            Assert.That(context.CompileDynamic("v + if(true, 1, 2)").Evaluate(), Is.EqualTo(8));
            Assert.That(context.CompileDynamic("if(false; 2; 3)").Evaluate(), Is.EqualTo(3));
        }

        [Test]
        public void MultipleResolversCanEachNestTwoLevelsDeep()
        {
            var context = new ExpressionContext();
            context.Variables.ResolveVariableType += (_, e) =>
            {
                if (e.VariableName == "child")
                    Assert.That(context.CompileDynamic("2 + 3").Evaluate(), Is.EqualTo(5));
                else
                    Assert.That(context.CompileDynamic("child + 1").Evaluate(), Is.EqualTo(8));
                e.VariableType = typeof(int);
            };
            context.Variables.ResolveVariableValue += (_, e) => e.VariableValue = 7;

            Assert.That(context.CompileDynamic("v1 + v2 + 1").Evaluate(), Is.EqualTo(15));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void NestedSyntaxErrorLeavesSharedParserReusable(bool catchError)
        {
            var context = new ExpressionContext();
            var parserProperty = typeof(ExpressionContext).GetProperty("Parser", BindingFlags.Instance | BindingFlags.NonPublic)!;
            var parser = parserProperty.GetValue(context)!;
            context.Variables.ResolveVariableType += (_, e) =>
            {
                if (catchError)
                    Assert.Throws<ExpressionCompileException>(() => context.CompileDynamic("1 +"));
                else
                    context.CompileDynamic("1 +");
                e.VariableType = typeof(int);
            };
            context.Variables.ResolveVariableValue += (_, e) => e.VariableValue = 7;

            if (catchError)
                Assert.That(context.CompileDynamic("v + 1").Evaluate(), Is.EqualTo(8));
            else
                Assert.Throws<ExpressionCompileException>(() => context.CompileDynamic("v + 1"));

            var analyzer = parser.GetType().GetProperty("Analyzer")!.GetValue(parser)!;
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
            Assert.That(parser.GetType().GetProperty("IsParsing", flags)!.GetValue(parser), Is.False);
            Assert.That(analyzer.GetType().GetField("_myServices", flags)!.GetValue(analyzer), Is.Null);
            Assert.That(context.CompileDynamic("2 + 3").Evaluate(), Is.EqualTo(5));
            Assert.That(parserProperty.GetValue(context), Is.SameAs(parser));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void NestedCompilationUsesTheActiveGrammarUntilParserIsRecreated(bool useClone)
        {
            var context = new ExpressionContext();
            context.Options.ParseCulture = CultureInfo.InvariantCulture;
            context.ParserOptions.DecimalSeparator = ',';
            context.ParserOptions.FunctionArgumentSeparator = ';';
            context.ParserOptions.RequireDigitsBeforeDecimalPoint = true;
            context.ParserOptions.RecreateParser();
            var inner = useClone ? context.Clone() : context;
            inner.ParserOptions.FunctionArgumentSeparator = ':';
            inner.ParserOptions.RequireDigitsBeforeDecimalPoint = false;

            context.Variables.ResolveVariableType += (_, e) =>
            {
                Assert.That(inner.CompileDynamic("if(true; 1,5; 2,5)").Evaluate(), Is.EqualTo(1.5));
                Assert.Throws<ExpressionCompileException>(() => inner.CompileDynamic(",5"));
                e.VariableType = typeof(int);
            };
            context.Variables.ResolveVariableValue += (_, e) => e.VariableValue = 7;

            Assert.That(context.CompileDynamic("v + 1").Evaluate(), Is.EqualTo(8));
            inner.ParserOptions.RecreateParser();
            inner.Variables.ResolveFunction += (_, e) =>
            {
                Assert.That(inner.CompileDynamic("if(true: ,5: 2,5)").Evaluate(), Is.EqualTo(0.5));
                e.ReturnType = typeof(int);
            };
            inner.Variables.InvokeFunction += (_, e) => e.Result = 7;
            var outer = useClone ? inner.Clone() : inner;
            Assert.That(outer.CompileDynamic("f() + 1").Evaluate(), Is.EqualTo(8));
        }
    }
}
