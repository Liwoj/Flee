using Flee.PublicTypes;
using NUnit.Framework;

namespace Flee.Test.ExpressionTests
{
    public class Base
    {
        public double Value { get; set; }
        public static Base operator +(Base left, Base right)
        {
            return new Base { Value = left.Value + right.Value };
        }
        public static Base operator -(Base left)
        {
            return new Base { Value = -left.Value };
        }
    }

    public class Derived : Base
    {
    }

    public class OtherDerived : Base
    {
    }

    [TestFixture]
    public class CustomOperators
    {
        [Test]
        public void LeftBaseRightBase()
        {
            var m1 = new Base { Value = 2 };
            var m2 = new Base { Value = 5 };

            ExpressionContext context = new ExpressionContext();
            context.Variables.Add("m1", m1);
            context.Variables.Add("m2", m2);
            IDynamicExpression e1 = context.CompileDynamic("m1 + m2");

            Base added = (Base) e1.Evaluate();
            Assert.That(added.Value, Is.EqualTo(7));
        }

        [Test]
        public void LeftBaseRightDerived()
        {
            var m1 = new Base { Value = 2 };
            var m2 = new Derived { Value = 5 };

            ExpressionContext context = new ExpressionContext();
            context.Variables.Add("m1", m1);
            context.Variables.Add("m2", m2);
            IDynamicExpression e1 = context.CompileDynamic("m1 + m2");

            Base added = (Base)e1.Evaluate();
            Assert.That(added.Value, Is.EqualTo(7));
        }

        [Test]
        public void LeftDerivedRightBase()
        {
            var m1 = new Derived { Value = 2 };
            var m2 = new Base { Value = 5 };

            ExpressionContext context = new ExpressionContext();
            context.Variables.Add("m1", m1);
            context.Variables.Add("m2", m2);
            IDynamicExpression e1 = context.CompileDynamic("m1 + m2");

            Base added = (Base)e1.Evaluate();
            Assert.That(added.Value, Is.EqualTo(7));
        }

        [Test]
        public void LeftDerivedRightDerived()
        {
            var m1 = new Derived { Value = 2 };
            var m2 = new Derived { Value = 5 };

            ExpressionContext context = new ExpressionContext();
            context.Variables.Add("m1", m1);
            context.Variables.Add("m2", m2);
            IDynamicExpression e1 = context.CompileDynamic("m1 + m2");

            Base added = (Base)e1.Evaluate();
            Assert.That(added.Value, Is.EqualTo(7));
        }

        [Test]
        public void LeftDerivedRightOtherDerived()
        {
            var m1 = new Derived { Value = 2 };
            var m2 = new OtherDerived { Value = 5 };

            ExpressionContext context = new ExpressionContext();
            context.Variables.Add("m1", m1);
            context.Variables.Add("m2", m2);
            IDynamicExpression e1 = context.CompileDynamic("m1 + m2");

            Base added = (Base)e1.Evaluate();
            Assert.That(added.Value, Is.EqualTo(7));
        }

        [Test]
        public void MissingOperator()
        {
            var m1 = new Derived { Value = 2 };
            var m2 = new OtherDerived { Value = 5 };

            ExpressionContext context = new ExpressionContext();
            context.Variables.Add("m1", m1);
            context.Variables.Add("m2", m2);

            var message = "ArithmeticElement: Operation 'Subtract' is not defined for types 'Derived' and 'OtherDerived'";
            var ex = Assert.Throws<ExpressionCompileException>(() => context.CompileDynamic("m1 - m2"));
            Assert.That(ex?.Reason, Is.EqualTo(CompileExceptionReason.TypeMismatch));
            Assert.That(ex?.Message, Is.EqualTo(message));
        }

        [Test]
        public void BaseUnaryOperator()
        {
            var m1 = new Base { Value = 2 };

            ExpressionContext context = new ExpressionContext();
            context.Variables.Add("m1", m1);
            IDynamicExpression e1 = context.CompileDynamic("-m1");

            Base negated = (Base)e1.Evaluate();
            Assert.That(negated.Value, Is.EqualTo(-2));
        }

        [Test]
        public void DerivedUnaryOperator()
        {
            var m1 = new Derived { Value = 2 };

            ExpressionContext context = new ExpressionContext();
            context.Variables.Add("m1", m1);
            IDynamicExpression e1 = context.CompileDynamic("-m1");

            Base negated = (Base)e1.Evaluate();
            Assert.That(negated.Value, Is.EqualTo(-2));
        }

        [Test]
        public void DerivedUnaryOperatorPlusOperator()
        {
            var m1 = new Derived { Value = 2 };

            ExpressionContext context = new ExpressionContext();
            context.Variables.Add("m1", m1);
            IDynamicExpression e1 = context.CompileDynamic("-m1 + m1");

            Base negated = (Base)e1.Evaluate();
            Assert.That(negated.Value, Is.Zero);
        }

        [Test]
        public void UnaryNegationReturningDifferentReferenceTypeEvaluatesCorrectly()
        {
            var context = new ExpressionContext();
            context.Variables["source"] = new NegationSource(5);

            NegationResult result = context.CompileGeneric<NegationResult>("-source").Evaluate();
            Assert.That(result.Value, Is.EqualTo(-5));
        }

        [Test]
        public void UnaryNegationOnStructReturningPrimitiveEvaluatesCorrectly()
        {
            var context = new ExpressionContext();
            context.Variables["valueSource"] = new ValueNegationSource(7);

            int primitiveResult = context.CompileGeneric<int>("-valueSource").Evaluate();
            Assert.That(primitiveResult, Is.EqualTo(-7));
        }

        [Test]
        public void UnaryNegationReturningTypeWithOwnUnaryOperatorCallsOperandOperator()
        {
            var context = new ExpressionContext();
            context.Variables["baseSource"] = new NegationToBase(9);

            Base baseResult = context.CompileGeneric<Base>("-baseSource").Evaluate();
            Assert.That(baseResult.Value, Is.EqualTo(-9));
        }

        [Test]
        public void UnaryNegationRejectsMultiParameterSpecialNameMethod()
        {
            var context = new ExpressionContext();
            context.Variables["invalid"] = new InvalidUnaryNegation();

            var ex = Assert.Throws<ExpressionCompileException>(() => context.CompileDynamic("-invalid"));
            Assert.That(ex!.Reason, Is.EqualTo(CompileExceptionReason.TypeMismatch));
        }
    }

    public sealed class InvalidUnaryNegation
    {
        [System.Runtime.CompilerServices.SpecialName]
        public static int op_UnaryNegation(InvalidUnaryNegation source, int extra) => extra;
    }

    public sealed class NegationSource
    {
        public int Value { get; }

        public NegationSource(int value) => Value = value;

        public static NegationResult operator -(NegationSource source) => new NegationResult(-source.Value);
    }

    public sealed class NegationResult
    {
        public int Value { get; }

        public NegationResult(int value) => Value = value;
    }

    public readonly struct ValueNegationSource
    {
        public int Value { get; }

        public ValueNegationSource(int value) => Value = value;

        public static int operator -(ValueNegationSource source) => -source.Value;
    }

    public sealed class NegationToBase
    {
        public double Value { get; }

        public NegationToBase(double value) => Value = value;

        public static Base operator -(NegationToBase source) => new Base { Value = -source.Value };
    }
}
