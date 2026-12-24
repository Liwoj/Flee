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

        [Test]
        public void TrailingMemberAccessesAfterGroupsCallsAndIndexersAreNotTreatedAsDependencies()
        {
            var engine = new SimpleCalcEngine();
            engine.Context.Options.ParseCulture = System.Globalization.CultureInfo.InvariantCulture;
            engine.Context.Imports.AddType(typeof(string), "String");

            engine.AddGeneric<int>("idx", "1");
            engine.AddGeneric<int>("grouped", "(\"hello\").Length");
            engine.AddGeneric<int>("fromCall", "String.Concat(\"ab\", \"cde\").Length");

            engine.Context.Variables["items"] = new[] { "hello", "world!" };
            engine.AddGeneric<int>("fromIndex", "items[idx].Length");

            engine.Context.Variables["items"] = new[] { "hello", "world!" };
            engine.AddGeneric<int>("nestedArg", "items[0].Substring(0, grouped).Length");

            using (Assert.EnterMultipleScope())
            {
                Assert.That(((IGenericExpression<int>)engine["grouped"]).Evaluate(), Is.EqualTo(5));
                Assert.That(((IGenericExpression<int>)engine["fromCall"]).Evaluate(), Is.EqualTo(5));
                Assert.That(((IGenericExpression<int>)engine["fromIndex"]).Evaluate(), Is.EqualTo(6));
                Assert.That(((IGenericExpression<int>)engine["nestedArg"]).Evaluate(), Is.EqualTo(5));
            }
        }

        [Test]
        public void BareInTargetsAndPostParseErrorRecoveryLinkDependenciesCorrectly()
        {
            var engine = new SimpleCalcEngine();
            engine.Context.Variables["source"] = new[] { 1, 2, 3 };
            engine.AddGeneric<int[]>("numbers", "source");
            engine.AddGeneric<int>("target", "2");
            engine.AddGeneric<bool>("hasLiteral", "1 in numbers");
            engine.AddGeneric<bool>("hasTarget", "target in numbers");

            Assert.Catch<Exception>(() => engine.AddDynamic("broken", "1 +"));
            engine.AddGeneric<int>("afterError", "target + 1");

            using (Assert.EnterMultipleScope())
            {
                Assert.That(((IGenericExpression<bool>)engine["hasLiteral"]).Evaluate(), Is.True);
                Assert.That(((IGenericExpression<bool>)engine["hasTarget"]).Evaluate(), Is.True);
                Assert.That(((IGenericExpression<int>)engine["afterError"]).Evaluate(), Is.EqualTo(3));
            }
        }
    }
}
