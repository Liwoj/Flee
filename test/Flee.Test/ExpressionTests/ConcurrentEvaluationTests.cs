using System;
using System.Globalization;
using Flee.CalcEngine.PublicTypes;
using Flee.PublicTypes;
using NUnit.Framework;

namespace Flee.Test.ExpressionTests
{
    // All binding and configuration happens before the workers start. Meeting inside the
    // callbacks verifies that evaluations can overlap, without relying on scheduling or speed.
    [TestFixture]
    public class ConcurrentEvaluationTests
    {
        [Test]
        public void SharedExpressionSupportsConcurrentEvaluation([Values] bool dynamicResult)
        {
            using var pair = new ConcurrentTestPair();
            var context = new ExpressionContext();
            context.Variables["x"] = 7;
            RegisterSync(context, pair, 1, 2);
            const string formula = "x * 10 + sync() + x";

            if (dynamicResult)
            {
                var expression = context.CompileDynamic(formula);
                Check(pair, expression.Evaluate, expression.Evaluate, 78, 79);
            }
            else
            {
                var expression = context.CompileGeneric<int>(formula);
                Check(pair, () => expression.Evaluate(), () => expression.Evaluate(), 78, 79);
            }
        }

        [Test]
        public void ClonesIsolateVariableValuesDuringEvaluation()
        {
            using var pair = new ConcurrentTestPair();
            var context = new ExpressionContext();
            context.Variables["x"] = 5;
            RegisterSync(context, pair, 1, 1);
            var template = context.CompileGeneric<int>("x * 10 + sync() + x");
            var first = (IGenericExpression<int>)template.Clone();
            var second = (IGenericExpression<int>)template.Clone();
            first.Context.Variables["x"] = 2;
            second.Context.Variables["x"] = 9;

            Check(pair, () => first.Evaluate(), () => second.Evaluate(), 23, 100);
            Assert.That(template.Context.Variables["x"], Is.EqualTo(5));
            Assert.That(template.Evaluate(), Is.EqualTo(56));
        }

        [Test]
        public void ClonesIsolateOwnersDuringEvaluation()
        {
            using var pair = new ConcurrentTestPair();
            var owner = new Owner(5);
            var template = new ExpressionContext(owner).CompileGeneric<int>("Value * 10 + Sync() + Value");
            var first = (IGenericExpression<int>)template.Clone();
            var second = (IGenericExpression<int>)template.Clone();
            first.Owner = new Owner(3, pair.Meet);
            second.Owner = new Owner(8, pair.Meet);

            Check(pair, () => first.Evaluate(), () => second.Evaluate(), 34, 89);
            Assert.That(template.Owner, Is.SameAs(owner));
            Assert.That(template.Evaluate(), Is.EqualTo(56));
        }

        [Test]
        public void ConcurrentFunctionCallsIsolateArgumentsAndResults()
        {
            using var pair = new ConcurrentTestPair();
            var context = new ExpressionContext();
            context.Options.ParseCulture = CultureInfo.InvariantCulture;
            context.Variables.ResolveVariableType += (_, e) => e.VariableType = typeof(int);
            context.Variables.ResolveVariableValue += (_, e) =>
            {
                e.VariableValue = e.VariableName switch
                {
                    "input" => pair.IsFirst ? 2 : 9,
                    "scale" => pair.IsFirst ? 3 : 5,
                    _ => throw new InvalidOperationException(e.VariableName)
                };
            };
            context.Variables.ResolveFunction += (_, e) => e.ReturnType = typeof(int);
            context.Variables.InvokeFunction += (_, e) =>
            {
                pair.Meet();
                e.Result = (int)e.Arguments[0] * 10 + (int)e.Arguments[1];
                pair.Meet();
            };
            var expression = context.CompileDynamic("adjust(input, scale) + input");

            Check(pair, expression.Evaluate, expression.Evaluate, 25, 104, expectedMeetings: 2);
        }

        [Test]
        public void SharedDependenciesSupportConcurrentEvaluation([Values] bool dynamicChild)
        {
            using var pair = new ConcurrentTestPair();
            var engine = new SimpleCalcEngine();
            engine.Context.Variables["x"] = 7;
            RegisterSync(engine.Context, pair, 1, 4);
            if (dynamicChild)
                engine.AddDynamic("child", "x + sync()");
            else
                engine.AddGeneric<int>("child", "x + sync()");
            engine.AddDynamic("total", "child * 2 + 1");
            var total = (IDynamicExpression)engine["total"];

            Check(pair, total.Evaluate, total.Evaluate, 17, 23);
        }

        private static void RegisterSync(ExpressionContext context, ConcurrentTestPair pair, int first, int second)
        {
            context.Variables.ResolveFunction += (_, e) => e.ReturnType = typeof(int);
            context.Variables.InvokeFunction += (_, e) =>
            {
                pair.Meet();
                e.Result = pair.IsFirst ? first : second;
            };
        }

        public sealed class Owner
        {
            private readonly Action? _meet;

            public Owner(int value, Action? meet = null)
            {
                Value = value;
                _meet = meet;
            }

            public int Value { get; }

            public int Sync()
            {
                _meet?.Invoke();
                return 1;
            }
        }

        private static void Check(ConcurrentTestPair pair, Func<object> first, Func<object> second,
            int expectedFirst, int expectedSecond, int expectedMeetings = 1)
        {
            var (firstResult, secondResult) = pair.Run(first, second, expectedMeetings);
            Assert.That(firstResult, Is.TypeOf<int>().And.EqualTo(expectedFirst));
            Assert.That(secondResult, Is.TypeOf<int>().And.EqualTo(expectedSecond));
        }
    }
}
