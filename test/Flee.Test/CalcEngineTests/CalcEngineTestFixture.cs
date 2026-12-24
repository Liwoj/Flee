using Flee.CalcEngine.PublicTypes;
using Flee.PublicTypes;
using NUnit.Framework;

namespace Flee.Test.CalcEngineTests
{
    [TestFixture]
    public class CalcEngineTestFixture
    {
        [Test]
        public void Test_Basic()
        {
            var ce = new CalculationEngine();
            var context = new ExpressionContext();
            var variables = context.Variables;

            variables.Add("x", 100);
            ce.Add("a", "x * 2", context);
            variables.Add("y", 1);
            ce.Add("b", "a + y", context);
            ce.Add("c", "b * 2", context);
            ce.Recalculate("a");

            var result = ce.GetResult<int>("c");
            Assert.That(result, Is.EqualTo(((100 * 2) + 1) * 2));
            variables.Remove("x");
            variables.Add("x", 345);
            ce.Recalculate("a");
            result = ce.GetResult<int>("c");

            Assert.That(result, Is.EqualTo(((345 * 2) + 1) * 2));
        }

        [Test]
        public void Test_MutipleIdentical_References()
        {
            var ce = new CalculationEngine();
            var context = new ExpressionContext();
            var variables = context.Variables;

            variables.Add("x", 100);
            ce.Add("a", "x * 2", context);
            ce.Add("b", "a + a + a", context);
            ce.Recalculate("a");
            var result = ce.GetResult<int>("b");
            Assert.That(result, Is.EqualTo((100 * 2) * 3));
        }

        [Test]
        public void Test_Complex()
        {
            var ce = new CalculationEngine();
            var context = new ExpressionContext();
            var variables = context.Variables;

            variables.Add("x", 100);
            ce.Add("a", "x * 2", context);
            variables.Add("y", 24);
            ce.Add("b", "y * 2", context);
            ce.Add("c", "a + b", context);
            ce.Add("d", "80", context);
            ce.Add("e", "a + b + c + d", context);
            ce.Recalculate("d");
            ce.Recalculate("a", "b");

            var result = ce.GetResult<int>("e");
            Assert.That(result, Is.EqualTo((100 * 2) + (24 * 2) + ((100 * 2) + (24 * 2)) + 80));
        }

        [Test]
        public void Test_Arithmetic()
        {
            var ce = new CalculationEngine();
            var context = new ExpressionContext();
            var variables = context.Variables;

            variables.Add("a", 10);
            variables.Add("b", 20);
            ce.Add("x", "((a * 2) + (b ^ 2)) - (100 % 5)", context);
            ce.Recalculate("x");
            var result = ce.GetResult<int>("x");
            Assert.That(result, Is.EqualTo(420));
        }

        [Test]
        public void Test_Comparison_Operators()
        {
            var ce = new CalculationEngine();
            var context = new ExpressionContext();
            var variables = context.Variables;

            variables.Add("a", 10);
            ce.Add("x", "a <> 100", context);
            ce.Recalculate("x");
            var result = ce.GetResult<bool>("x");
            Assert.That(result, Is.True);
        }

        [Test]
        public void RemovedExpressionNameCanBeReused()
        {
            var ce = new CalculationEngine();
            var context = new ExpressionContext();
            var variables = context.Variables;

            variables.Add("a", 10);
            ce.Add("x", "a > 100", context);
            ce.Recalculate("x");
            var result = ce.GetResult<bool>("x");
            Assert.That(result, Is.False);
            ce.Remove("x");
            variables.Add("b", 100);
            ce.Add("x", "b = 100", context);
            ce.Recalculate("x");
            result = ce.GetResult<bool>("x");
            Assert.That(result, Is.True);
        }

        [Test]
        public void Test_Shift_Operators()
        {
            var ce = new CalculationEngine();
            var context = new ExpressionContext();
            var variables = context.Variables;

            ce.Add("x", "100 >> 2", context);
            ce.Recalculate("x");
            var result = ce.GetResult<int>("x");
            Assert.That(result, Is.EqualTo(25));
        }

        [Test]
        public void Test_Recalculate_NonSource()
        {
            var ce = new CalculationEngine();
            var context = new ExpressionContext();
            var variables = context.Variables;

            variables.Add("x", 100);
            ce.Add("a", "x * 2", context);
            variables.Add("y", 1);
            ce.Add("b", "a + y", context);
            ce.Add("c", "b * 2", context);
            ce.Recalculate("a", "b");
            var result = ce.GetResult<int>("c");
            Assert.That(result, Is.EqualTo(((100) * 2 + 1) * 2));
        }

        [Test]
        public void Test_Partial_Recalculate()
        {
            var ce = new CalculationEngine();
            var context = new ExpressionContext();
            var variables = context.Variables;

            variables.Add("x", 100);
            ce.Add("a", "x * 2", context);
            variables.Add("y", 1);
            ce.Add("b", "a + y", context);
            ce.Add("c", "b * 2", context);
            ce.Recalculate("a");
            variables["y"] = 222;
            ce.Recalculate("b");
            var result = ce.GetResult<int>("c");
            Assert.That(result, Is.EqualTo(((100 * 2) + 222) * 2));
        }

        [Test]
        public void Test_Circular_Reference1()
        {
            var ce = new CalculationEngine();
            var context = new ExpressionContext();
            var variables = context.Variables;

            variables.Add("x", 100);
            ce.Add("a", "x * 2", context);
            variables.Add("y", 1);
            ce.Add("b", "a + y + b", context);
            Assert.Throws<CircularReferenceException>(() => { ce.Recalculate("a"); });
        }

        [TestCase("a AND NOT b AND NOT c AND d", true)]
        [TestCase("a XOR d", false)]
        [TestCase("a OR b XOR d", false)]
        [TestCase("NOT (a OR b)", false)]
        public void LogicalOperatorsCombineBooleanVariables(string formula, bool expected)
        {
            var context = new ExpressionContext();
            context.Variables["a"] = true;
            context.Variables["b"] = false;
            context.Variables["c"] = false;
            context.Variables["d"] = true;

            Assert.That(context.CompileGeneric<bool>(formula).Evaluate(), Is.EqualTo(expected));
        }

        [Test]
        public void BitwiseOperatorsReadUpdatedIntegerVariables()
        {
            var context = new ExpressionContext();
            context.Variables["a"] = 1;
            context.Variables["b"] = 0;
            context.Variables["c"] = 0;
            context.Variables["d"] = 1;
            var expression = context.CompileDynamic("a AND NOT b AND NOT c AND d");

            Assert.That(expression.Evaluate(), Is.EqualTo(1));
            context.Variables["b"] = 1;
            Assert.That(expression.Evaluate(), Is.EqualTo(0));
        }
    }
}