using System;
using System.Globalization;
using Flee.PublicTypes;
using NUnit.Framework;

namespace Flee.Test.ExpressionTests
{
    [TestFixture]
    public class ExpressionContractTests
    {
        public class Owner
        {
            public int Value { get; set; }

            [ExpressionOwnerMemberAccess(true)]
            private int Allowed() => Value + 1;

            [ExpressionOwnerMemberAccess(false)]
            public int Denied => Value;
        }

        public struct Period
        {
            public DateTime Start;
        }

        [Test]
        public void ChainedFieldAccessUsesTheCurrentValueTypeOwner()
        {
            var context = new ExpressionContext(new Period { Start = new DateTime(2026, 1, 1) });
            var expression = context.CompileGeneric<int>("Start.Year");
            Assert.That(expression.Evaluate(), Is.EqualTo(2026));

            expression.Owner = new Period { Start = new DateTime(2027, 1, 1) };
            Assert.That(expression.Evaluate(), Is.EqualTo(2027));
        }

        [Test]
        public void ReplacingTheCloneOwnerDoesNotChangeTheOriginal()
        {
            var owner = new Owner { Value = 4 };
            var original = new ExpressionContext(owner).CompileGeneric<int>("Value * 2");
            var clone = (IGenericExpression<int>)original.Clone();
            clone.Owner = new Owner { Value = 7 };

            Assert.That(clone.Evaluate(), Is.EqualTo(14));
            Assert.That(original.Owner, Is.SameAs(owner));
            Assert.That(original.Evaluate(), Is.EqualTo(8));
            Assert.Throws<ArgumentException>(() => clone.Owner = new object());
            Assert.Throws<ArgumentNullException>(() => clone.Owner = null!);
            Assert.That(clone.Evaluate(), Is.EqualTo(14));
        }

        [Test]
        public void MemberAccessAttributeOverridesOwnerVisibility()
        {
            var context = new ExpressionContext(new Owner { Value = 2 });
            Assert.That(context.CompileDynamic("Allowed()").Evaluate(), Is.EqualTo(3));

            var error = Assert.Throws<ExpressionCompileException>(() => context.CompileDynamic("Denied"));
            Assert.That(error!.Reason, Is.EqualTo(CompileExceptionReason.UndefinedName));
        }

        [Test]
        public void ResultTypeAppliesAfterDivisionWhileIntegersAsDoublesChangesTheOperands()
        {
            var context = new ExpressionContext();
            context.Options.ResultType = typeof(double);
            var result = context.CompileDynamic("5 / 2").Evaluate();
            Assert.That(result, Is.TypeOf<double>());
            Assert.That(result, Is.EqualTo(2d));
            Assert.That(context.CompileGeneric<double>("5 / 2").Evaluate(), Is.EqualTo(2d));

            context.Options.IntegersAsDoubles = true;
            Assert.That(context.CompileGeneric<double>("5 / 2").Evaluate(), Is.EqualTo(2.5d));
        }

        [Test]
        public void GenericAndDynamicResultRequirementsRejectIncompatibleExpressions()
        {
            var context = new ExpressionContext();
            var generic = Assert.Throws<ExpressionCompileException>(() => context.CompileGeneric<bool>("1"));
            Assert.That(generic!.Reason, Is.EqualTo(CompileExceptionReason.TypeMismatch));

            context.Options.ResultType = typeof(bool);
            var dynamicError = Assert.Throws<ExpressionCompileException>(() => context.CompileDynamic("1"));
            Assert.That(dynamicError!.Reason, Is.EqualTo(CompileExceptionReason.TypeMismatch));
            Assert.That(context.CompileGeneric<int>("1").Evaluate(), Is.EqualTo(1));
            Assert.That(context.CompileDynamic("1 = 1").Evaluate(), Is.True);
        }

        [Test]
        public void CloneRetainsSourceTextAndOnlyReferencesTopLevelNames()
        {
            const string text = "word.Length + offset + offset";
            var context = new ExpressionContext();
            context.Variables["word"] = "abc";
            context.Variables["offset"] = 1;
            var clone = context.CompileDynamic(text).Clone();

            Assert.That(clone.Text, Is.EqualTo(text));
            Assert.That(clone.Info.GetReferencedVariables(), Is.EquivalentTo(new[] { "word", "offset" }));
        }

        [TestCase("flag.HasValue and flag.Value", false)]
        [TestCase("not flag.HasValue or flag.Value", true)]
        [TestCase("if(flag.HasValue, flag.Value, true)", true)]
        public void NullableGuardsShortCircuitAndReadUpdatedValues(string formula, bool whenMissing)
        {
            var context = new ExpressionContext();
            context.Options.ParseCulture = CultureInfo.InvariantCulture;
            context.Variables.DefineVariable("flag", typeof(bool?));
            var expression = context.CompileGeneric<bool>(formula);

            Assert.That(expression.Evaluate(), Is.EqualTo(whenMissing));
            context.Variables["flag"] = true;
            Assert.That(expression.Evaluate(), Is.True);
            context.Variables["flag"] = false;
            Assert.That(expression.Evaluate(), Is.False);
        }
    }
}
