using System;
using Flee.CalcEngine.PublicTypes;
using Flee.PublicTypes;
using NUnit.Framework;

namespace Flee.Test.CalcEngineTests
{
    [TestFixture]
    public class CalculatedValueTests
    {
        [Test]
        public void InvokesDateMethodOnCalculatedValue()
        {
            var engine = new CalculationEngine();
            var context = new ExpressionContext();
            var start = new DateTime(2023, 4, 1, 9, 0, 0);
            context.Variables["now"] = start;

            engine.Add("d", "now", context);
            engine.Add("tomorrow", "d.AddDays(1)", new ExpressionContext());
            Assert.That(engine.GetResult<DateTime>("tomorrow"), Is.EqualTo(start.AddDays(1)));

            context.Variables["now"] = start.AddDays(1);
            engine.Recalculate();
            Assert.That(engine.GetResult<DateTime>("tomorrow"), Is.EqualTo(start.AddDays(2)));
        }

        [Test]
        public void ReadsPropertyOnCalculatedDuration()
        {
            var engine = new CalculationEngine();
            var context = new ExpressionContext();
            var start = new DateTime(2023, 4, 1, 9, 0, 0);
            context.Variables["now"] = start;
            context.Variables["endTime"] = start.AddMinutes(30);

            engine.Add("duration", "endTime - now", context);
            engine.Add("hours", "duration.TotalHours", new ExpressionContext());
            Assert.That(engine.GetResult<double>("hours"), Is.EqualTo(0.5));

            context.Variables["endTime"] = start.AddMinutes(90);
            engine.Recalculate();
            Assert.That(engine.GetResult<double>("hours"), Is.EqualTo(1.5));
        }

        [Test]
        public void GetTypeOnCalculatedValueUsesBoxedReceiver()
        {
            var engine = new CalculationEngine();
            engine.Add("n", "42", new ExpressionContext());
            engine.Add("result", "n.GetType()", new ExpressionContext());

            Assert.That(engine.GetResult<Type>("result"), Is.EqualTo(typeof(int)));
        }

        [Test]
        public void NullLiteralAtomCanBeRetrievedAsReferenceOrNullableType()
        {
            var engine = new CalculationEngine();
            engine.Add("n", "null", new ExpressionContext());
            engine.Add("isNull", "n = null", new ExpressionContext());

            using (Assert.EnterMultipleScope())
            {
                Assert.That(engine.GetResult("n"), Is.Null);
                Assert.That(engine.GetResult<object?>("n"), Is.Null);
                Assert.That(engine.GetResult<string?>("n"), Is.Null);
                Assert.That(engine.GetResult<int?>("n"), Is.Null);
                Assert.That(engine.GetResult<bool>("isNull"), Is.True);
                Assert.Throws<ArgumentException>(() => engine.GetResult<int>("n"));
            }
        }
    }
}
