using System;
using System.Globalization;
using Flee.PublicTypes;
using Flee.Shared;
using NUnit.Framework;

namespace Flee.Test.ExpressionTests
{
    [TestFixture]
    public class CompiledExpressionTests
    {
        [Test]
        public void CompiledSumReadsUpdatedVariables()
        {
            var context = new ExpressionContext();
            var variables = context.Variables;
            variables.DefineVariable("a", typeof(int));
            variables.DefineVariable("b", typeof(int));
            var expression = context.CompileDynamic("a + b");

            variables["a"] = 200;
            variables["b"] = 300;
            Assert.That(expression.Evaluate(), Is.EqualTo(500));

            variables["a"] = -10;
            variables["b"] = 20;
            Assert.That(expression.Evaluate(), Is.EqualTo(10));
        }

        [TestCase(CompilationExpressions.ShortBranch, 20)]
        [TestCase(CompilationExpressions.LongBranch, 22)]
        public void ConditionalEvaluatesEitherBranch(string text, int sum)
        {
            var context = new ExpressionContext();
            context.Options.ParseCulture = CultureInfo.InvariantCulture;
            context.Variables["a"] = 2;
            context.Variables["c"] = -1;
            context.Variables["flag"] = true;
            var expression = context.CompileDynamic(text);

            Assert.That(expression.Evaluate(), Is.EqualTo(sum));
            context.Variables["flag"] = false;
            Assert.That(expression.Evaluate(), Is.EqualTo(-1));
        }

        [Test]
        public void ArithmeticCombinesRealPowerAndIntegerDivision()
        {
            var context = new ExpressionContext();
            context.Options.ParseCulture = CultureInfo.InvariantCulture;
            context.Variables.ResolveVariableType += (_, e) => e.VariableType = typeof(int);
            context.Variables.ResolveVariableValue += (_, e) => e.VariableValue = e.VariableName == "VAR1" ? 5 : 7;

            var expression = context.CompileDynamic(CompilationExpressions.Small);

            var expected = (Math.Pow(4, 3.4) * 18 - 5) * (14 / 3) + 7;
            Assert.That(expression.Evaluate(), Is.EqualTo(expected).Within(1e-10));
        }

        [Test]
        public void LargeExpressionChecksMembershipThroughTheLastVariable()
        {
            var context = new ExpressionContext();
            context.Options.ParseCulture = CultureInfo.InvariantCulture;
            var last = 0;
            context.Variables.ResolveVariableType += (_, e) => e.VariableType = typeof(int);
            context.Variables.ResolveVariableValue += (_, e) => e.VariableValue = e.VariableName == "VAR30" ? last : 0;
            var expression = context.CompileDynamic(CompilationExpressions.Large);

            Assert.That(expression.Evaluate(), Is.True);
            last = 492;
            Assert.That(expression.Evaluate(), Is.False);
        }
    }
}
