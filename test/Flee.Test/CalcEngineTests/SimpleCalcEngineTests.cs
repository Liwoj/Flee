using System;
using Flee.CalcEngine.PublicTypes;
using Flee.PublicTypes;
using NUnit.Framework;

namespace Flee.Test.CalcEngineTests
{
    [TestFixture]
    public class SimpleCalcEngineTests
    {
        [Test]
        public void LinksGenericAndDynamicExpressionsWithTheirOwnVariables()
        {
            var engine = new SimpleCalcEngine();
            engine.Context.Imports.AddType(typeof(Math), "math");
            engine.Context.Variables["input"] = -100;
            engine.AddGeneric<int>("first", "math.Abs(input)");
            engine.Context.Variables["input"] = 200;
            engine.AddDynamic("second", "input");
            engine.AddDynamic("total", "first + second + first");

            var total = (IDynamicExpression)engine["TOTAL"];
            Assert.That(total.Evaluate(), Is.EqualTo(400));
        }

        [Test]
        public void RejectsUnknownReferencesWithoutReservingTheName()
        {
            var engine = new SimpleCalcEngine();
            Assert.Throws<InvalidOperationException>(() => engine.AddDynamic("total", "missing + 1"));
            engine.AddDynamic("total", "42");
            Assert.That(((IDynamicExpression)engine["total"]).Evaluate(), Is.EqualTo(42));
        }

        [Test]
        public void DuplicateDoesNotReplaceTheOriginalAndClearAllowsReuse()
        {
            var engine = new SimpleCalcEngine();
            engine.AddGeneric<int>("value", "1");
            Assert.Throws<InvalidOperationException>(() => engine.AddDynamic("VALUE", "2"));
            Assert.That(((IGenericExpression<int>)engine["value"]).Evaluate(), Is.EqualTo(1));

            engine.Clear();
            Assert.That(engine["value"], Is.Null);
            engine.AddDynamic("value", "3");
            Assert.That(((IDynamicExpression)engine["value"]).Evaluate(), Is.EqualTo(3));
        }
    }
}
