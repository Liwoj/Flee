using System;
using Flee.CalcEngine.PublicTypes;
using Flee.PublicTypes;
using NUnit.Framework;

namespace Flee.Test.CalcEngineTests
{
    [TestFixture]
    public class FailedAdditionTests
    {
        [TestCase("1 +", CompileExceptionReason.SyntaxError)]
        [TestCase("price AND true", CompileExceptionReason.TypeMismatch)]
        [TestCase("price + missing", CompileExceptionReason.UndefinedName)]
        [TestCase("total AND true", CompileExceptionReason.TypeMismatch)]
        public void FailedCompilationLeavesNoNameOrDependencyAndAllowsRetry(
            string formula, CompileExceptionReason expected)
        {
            var engine = new CalculationEngine();
            var context = new ExpressionContext();
            engine.Add("price", "2", context);
            engine.Add("existing", "price * 3", context);

            var error = Assert.Throws<ExpressionCompileException>(() => engine.Add("total", formula, context));

            Assert.That(error!.Reason, Is.EqualTo(expected));
            Assert.That(engine.Contains("total"), Is.False);
            Assert.That(engine.Count, Is.EqualTo(2));
            Assert.That(engine.GetDependents("price"), Is.EqualTo(new[] { "existing" }));
            engine.Recalculate();
            Assert.That(engine.GetResult<int>("existing"), Is.EqualTo(6));
            engine.Add("total", "price + 1", context);
            Assert.That(engine.GetResult<int>("total"), Is.EqualTo(3));
        }

        [Test]
        public void FailedInitialEvaluationDoesNotLeaveAResultOrChangeTheCallersContext()
        {
            var engine = new CalculationEngine();
            var context = new ExpressionContext();
            engine.Add("price", "2", new ExpressionContext());

            Assert.Throws<DivideByZeroException>(() => engine.Add("total", "price / 0", context));

            Assert.That(engine.Contains("total"), Is.False);
            Assert.That(engine.HasDependents("price"), Is.False);
            Assert.That(context.CalculationEngine, Is.Null);
            Assert.That(context.CompileDynamic("1 + 1").Evaluate(), Is.EqualTo(2));
            engine.Add("total", "price", context);
            Assert.That(engine.GetResult<int>("total"), Is.EqualTo(2));
        }
    }
}
