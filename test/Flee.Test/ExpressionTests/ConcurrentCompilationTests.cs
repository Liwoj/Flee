using System;
using System.Globalization;
using Flee.PublicTypes;
using NUnit.Framework;

namespace Flee.Test.ExpressionTests
{
    [TestFixture]
    public class ConcurrentCompilationTests
    {
        [Test]
        public void SharedContextIsolatesGenericAndDynamicCompilation()
        {
            var context = new ExpressionContext();
            context.Variables["x"] = 7;
            context.Variables["name"] = "item";

            var rounds = RunRounds(
                () => context.CompileGeneric<int>("x * 2"),
                () => context.CompileDynamic("name + \"!\""));

            foreach (var (number, label) in rounds)
            {
                Assert.That(number.Evaluate(), Is.EqualTo(14));
                Assert.That(number.Context.Options.ResultType, Is.EqualTo(typeof(int)));
                Assert.That(number.Info.GetReferencedVariables(), Is.EquivalentTo(new[] { "x" }));
                AssertDynamicResult(label, "item!");
                Assert.That(label.Info.GetReferencedVariables(), Is.EquivalentTo(new[] { "name" }));
            }
            Assert.That(context.Options.ResultType, Is.Null);
        }

        [Test]
        public void SharedContextIsolatesGenericResultTypes()
        {
            var context = new ExpressionContext();
            context.Variables["x"] = 7;

            var rounds = RunRounds(
                () => context.CompileGeneric<int>("x + 1"),
                () => context.CompileGeneric<double>("x + 1"));

            foreach (var (integer, real) in rounds)
            {
                Assert.That(integer.Context.Options.ResultType, Is.EqualTo(typeof(int)));
                Assert.That(real.Context.Options.ResultType, Is.EqualTo(typeof(double)));
                Assert.That(integer.Evaluate(), Is.EqualTo(8));
                Assert.That(real.Evaluate(), Is.EqualTo(8.0));
            }
            Assert.That(context.Options.ResultType, Is.Null);
        }

        [Test]
        public void ClonedContextsPreserveIndependentBindings()
        {
            var original = new ExpressionContext();
            original.Variables["x"] = 7;
            var clone = original.Clone();
            clone.Variables["x"] = 20;
            original.Imports.AddType(typeof(Math), "math");
            clone.Imports.AddType(typeof(Math), "numbers");

            var rounds = RunRounds(
                () => original.CompileGeneric<int>("math.Abs(-x) + 1"),
                () => clone.CompileGeneric<int>("numbers.Abs(-x) + 2"));

            foreach (var (first, second) in rounds)
            {
                Assert.That(first.Evaluate(), Is.EqualTo(8));
                Assert.That(second.Evaluate(), Is.EqualTo(22));
            }
            Assert.That(original.Variables["x"], Is.EqualTo(7));
            Assert.That(clone.Variables["x"], Is.EqualTo(20));
            var originalError = Assert.Throws<ExpressionCompileException>(() => original.CompileDynamic("numbers.Abs(-x)"));
            var cloneError = Assert.Throws<ExpressionCompileException>(() => clone.CompileDynamic("math.Abs(-x)"));
            Assert.That(originalError!.Reason, Is.EqualTo(CompileExceptionReason.UndefinedName));
            Assert.That(cloneError!.Reason, Is.EqualTo(CompileExceptionReason.UndefinedName));
        }

        [Test]
        public void ClonedContextsPreserveIndependentParserSettings()
        {
            var original = new ExpressionContext();
            original.Options.ParseCulture = CultureInfo.InvariantCulture;
            var clone = original.Clone();
            clone.ParserOptions.DecimalSeparator = ',';
            clone.ParserOptions.FunctionArgumentSeparator = ';';
            clone.ParserOptions.RecreateParser();

            var rounds = RunRounds(
                () => original.CompileDynamic("if(true, 1.5, 2.5)"),
                () => clone.CompileDynamic("if(true; 3,5; 4,5)"));

            foreach (var (first, second) in rounds)
            {
                AssertDynamicResult(first, 1.5);
                AssertDynamicResult(second, 3.5);
            }
        }

        [TestCase("x +", CompileExceptionReason.SyntaxError)]
        [TestCase("missing + 1", CompileExceptionReason.UndefinedName)]
        public void FailedCompilationDoesNotCorruptConcurrentCompilation(
            string invalidFormula, CompileExceptionReason expectedReason)
        {
            var context = new ExpressionContext();
            context.Variables["x"] = 7;

            ExpressionCompileException? CompileInvalid()
            {
                try
                {
                    context.CompileDynamic(invalidFormula);
                    return null;
                }
                catch (ExpressionCompileException error)
                {
                    return error;
                }
            }

            var rounds = RunRounds(CompileInvalid, () => context.CompileGeneric<int>("x * 3"));
            foreach (var (error, valid) in rounds)
            {
                Assert.That(error, Is.Not.Null);
                Assert.That(error!.Reason, Is.EqualTo(expectedReason));
                Assert.That(error.Message, Is.Not.Empty);
                Assert.That(valid.Evaluate(), Is.EqualTo(21));
            }
            Assert.That(context.CompileGeneric<int>("x + 4").Evaluate(), Is.EqualTo(11));
        }

        [Test]
        public void IndependentContextsCanResolveNamesConcurrently([Values] bool useFunction)
        {
            using var pair = new ConcurrentTestPair();

            ExpressionContext CreateContext(object value)
            {
                var context = new ExpressionContext();
                if (useFunction)
                {
                    context.Variables.ResolveFunction += (_, e) =>
                    {
                        if (e.FunctionName != "input")
                            return;
                        pair.Meet();
                        e.ReturnType = value.GetType();
                    };
                    context.Variables.InvokeFunction += (_, e) => e.Result = value;
                }
                else
                {
                    context.Variables.ResolveVariableType += (_, e) =>
                    {
                        if (e.VariableName != "input")
                            return;
                        pair.Meet();
                        e.VariableType = value.GetType();
                    };
                    context.Variables.ResolveVariableValue += (_, e) => e.VariableValue = value;
                }
                return context;
            }

            var first = CreateContext(7);
            var second = CreateContext(10.5);
            string input = useFunction ? "input()" : "input";
            var (integer, real) = pair.Run(
                () => first.CompileDynamic(input + " + 1"),
                () => second.CompileDynamic(input + " + 2"));

            AssertDynamicResult(integer, 8);
            AssertDynamicResult(real, 12.5);
        }

        private static void AssertDynamicResult<T>(IDynamicExpression expression, T expected)
        {
            Assert.That(expression.Context.Options.ResultType, Is.EqualTo(typeof(T)));
            Assert.That(expression.Evaluate(), Is.TypeOf<T>().And.EqualTo(expected));
        }

        // A context and its clones can serialize parsing, even after RecreateParser().
        // Align the starts without requiring any particular ordering or overlap inside Parse.
        private static (TFirst First, TSecond Second)[] RunRounds<TFirst, TSecond>(
            Func<TFirst> first, Func<TSecond> second)
        {
            const int rounds = 16;
            using var pair = new ConcurrentTestPair();

            T[] CompileRepeatedly<T>(Func<T> compile)
            {
                var results = new T[rounds];
                for (int i = 0; i < rounds; i++)
                {
                    pair.Meet();
                    results[i] = compile();
                }
                return results;
            }

            var (left, right) = pair.Run(
                () => CompileRepeatedly(first), () => CompileRepeatedly(second), expectedMeetings: rounds);
            var pairs = new (TFirst, TSecond)[rounds];
            for (int i = 0; i < rounds; i++)
                pairs[i] = (left[i], right[i]);
            return pairs;
        }
    }
}
