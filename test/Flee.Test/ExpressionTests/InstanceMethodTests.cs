using System;
using Flee.PublicTypes;
using NUnit.Framework;

namespace Flee.Test.ExpressionTests
{
    [TestFixture]
    public class InstanceMethodTests
    {
        [TestCase("abc", true)]
        [TestCase("xyz", false)]
        public void EqualsBindsToTheStringInstanceOverload(string name, bool expected)
        {
            var context = new ExpressionContext();
            context.Variables["name"] = name;

            var result = context.CompileDynamic("\"abc\".Equals(name)").Evaluate();

            Assert.That(result, Is.EqualTo(expected));
        }

        [Test]
        public void GetTypeUsesTheActualReceiverForBothValueAndReferenceTypes()
        {
            var context = new ExpressionContext();
            context.Variables["number"] = 42;
            context.Variables["text"] = "abc";

            using (Assert.EnterMultipleScope())
            {
                Assert.That(context.CompileDynamic("number.GetType()").Evaluate(), Is.EqualTo(typeof(int)));
                Assert.That(context.CompileDynamic("text.GetType()").Evaluate(), Is.EqualTo(typeof(string)));
            }
        }

        [Test]
        public void GetTypeSuppliesTheElementTypeForArrayCreation()
        {
            var context = new ExpressionContext();
            context.Options.ParseCulture = System.Globalization.CultureInfo.InvariantCulture;
            context.Imports.AddType(typeof(Math), "Math");
            context.Imports.AddType(typeof(Array), "Array");

            var array = context.CompileDynamic("Array.CreateInstance(Math.PI.GetType(), 3)").Evaluate();

            Assert.That(array, Is.TypeOf<double[]>());
            Assert.That(array, Has.Length.EqualTo(3));
        }

        [Test]
        public void InstanceMethodsOnConstValueTypeFieldsEvaluateCorrectly()
        {
            var context = new ExpressionContext();
            context.Options.ParseCulture = System.Globalization.CultureInfo.InvariantCulture;
            context.Imports.AddType(typeof(Math), "Math");
            context.Imports.AddType(typeof(int), "Int32");
            context.Imports.AddType(typeof(DayOfWeek), "DayOfWeek");

            using (Assert.EnterMultipleScope())
            {
                Assert.That(context.CompileGeneric<string>("Math.PI.ToString()").Evaluate(), Is.EqualTo(Math.PI.ToString()));
                Assert.That(context.CompileGeneric<int>("Math.PI.CompareTo(3.0)").Evaluate(), Is.GreaterThan(0));
                Assert.That(context.CompileGeneric<string>("Int32.MaxValue.ToString()").Evaluate(), Is.EqualTo(int.MaxValue.ToString()));
                Assert.That(context.CompileGeneric<string>("DayOfWeek.Monday.ToString()").Evaluate(), Is.EqualTo(DayOfWeek.Monday.ToString()));
                Assert.That(context.CompileGeneric<Type>("Math.PI.GetType()").Evaluate(), Is.EqualTo(typeof(double)));
                Assert.That(context.CompileGeneric<int>("Int32.MaxValue.CompareTo(Int32.MinValue.CompareTo(0))").Evaluate(), Is.EqualTo(1));
            }
        }

        [Test]
        public void ExtensionMethodOnConstValueTypeFieldEvaluatesCorrectly()
        {
            var context = new ExpressionContext();
            context.Imports.AddType(typeof(int), "Int32");
            context.Imports.AddType(typeof(ConstValueTypeExtensions));

            Assert.That(context.CompileGeneric<int>("Int32.MaxValue.EchoValue()").Evaluate(), Is.EqualTo(int.MaxValue));
        }

        [Test]
        public void MutatingMethodOnReadonlyStructFieldUsesDefensiveCopy()
        {
            var holder = new StructFieldHolder();
            var context = new ExpressionContext(holder);
            context.Imports.AddType(typeof(StructFieldHolder), "Holder");

            using (Assert.EnterMultipleScope())
            {
                Assert.That(context.CompileGeneric<int>("ReadonlyField.Increment()").Evaluate(), Is.EqualTo(2));
                Assert.That(holder.ReadonlyField.Value, Is.EqualTo(1));

                Assert.That(context.CompileGeneric<int>("Holder.StaticReadonlyField.Increment()").Evaluate(), Is.EqualTo(2));
                Assert.That(StructFieldHolder.StaticReadonlyField.Value, Is.EqualTo(1));

                Assert.That(context.CompileGeneric<int>("ReadonlyOuter.Inner.Increment()").Evaluate(), Is.EqualTo(11));
                Assert.That(holder.ReadonlyOuter.Inner.Value, Is.EqualTo(10));

                Assert.That(context.CompileGeneric<int>("ReadonlyField.Value").Evaluate(), Is.EqualTo(1));
                Assert.That(context.CompileGeneric<int>("Holder.StaticReadonlyField.Value").Evaluate(), Is.EqualTo(1));

                Assert.That(context.CompileGeneric<int>("WritableField.Increment()").Evaluate(), Is.EqualTo(2));
                Assert.That(holder.WritableField.Value, Is.EqualTo(2));
            }
        }

        [Test]
        public void OverloadResolutionPrefersExactAndSpecificParamsOverloadsWithoutImplicitEnumConversion()
        {
            var context = new ExpressionContext(new OverloadResolutionOwner());
            context.Options.ParseCulture = System.Globalization.CultureInfo.InvariantCulture;
            context.Imports.AddType(typeof(Math));
            context.Variables["arr"] = new[] { 1, 2, 3 };

            using (Assert.EnterMultipleScope())
            {
                // Math.Round(double, int) must be chosen over Math.Round(double, MidpointRounding).
                Assert.That(context.CompileGeneric<double>("Round(12.75, 1)").Evaluate(), Is.EqualTo(12.8));

                // Fixed overload vs params overload, 0 args, explicit array, and nested params calls.
                Assert.That(context.CompileGeneric<int>("Pick(1)").Evaluate(), Is.EqualTo(1));
                Assert.That(context.CompileGeneric<int>("Pick(1, 2)").Evaluate(), Is.EqualTo(2));
                Assert.That(context.CompileGeneric<int>("Pick(1, 1.2)").Evaluate(), Is.EqualTo(3));
                Assert.That(context.CompileGeneric<int>("Pick(1, 2, 3, 4)").Evaluate(), Is.EqualTo(4));
                Assert.That(context.CompileGeneric<int>("Pick(arr)").Evaluate(), Is.EqualTo(4));
                Assert.That(context.CompileGeneric<int>("Pick()").Evaluate(), Is.EqualTo(4));

                // Exact params int[] beats widening (int, double) when no exact fixed overload exists.
                Assert.That(context.CompileGeneric<int>("PickOverWidening(100, 200)").Evaluate(), Is.EqualTo(4));
                Assert.That(context.CompileGeneric<int>("PickOverWidening(100, 2.2)").Evaluate(), Is.EqualTo(3));

                // Parameterless overload beats 0-arg params overload.
                Assert.That(context.CompileGeneric<int>("ZeroOrParams()").Evaluate(), Is.EqualTo(2));

                // Params argument values are passed accurately, including nested calls.
                Assert.That(context.CompileGeneric<int>("SumAll()").Evaluate(), Is.Zero);
                Assert.That(context.CompileGeneric<int>("SumAll(1, 2, 3, 4)").Evaluate(), Is.EqualTo(10));
                Assert.That(context.CompileGeneric<int>("SumAll(SumAll(1, 2), 3, 4)").Evaluate(), Is.EqualTo(10));
                Assert.That(context.CompileGeneric<int>("ParamsOverload(ParamsOverload(1, 2), 3, 4)").Evaluate(), Is.EqualTo(1));
                Assert.That(context.CompileGeneric<int>("ParamsOverload(\"a\", \"b\")").Evaluate(), Is.EqualTo(2));

                // Calling with 0 args when two params overloads exist is ambiguous.
                var ex = Assert.Throws<ExpressionCompileException>(() => context.CompileDynamic("ParamsOverload()"));
                Assert.That(ex?.Reason, Is.EqualTo(CompileExceptionReason.AmbiguousMatch));
            }
        }
    }

    public sealed class OverloadResolutionOwner
    {
        public int Pick(int a) => 1;
        public int Pick(int a, int b) => 2;
        public int Pick(int a, double b) => 3;
        public int Pick(params int[] values) => 4;

        public int PickOverWidening(int a, double b) => 3;
        public int PickOverWidening(params int[] values) => 4;

        public int ZeroOrParams() => 2;
        public int ZeroOrParams(params int[] values) => 1;

        public int SumAll(params int[] values)
        {
            int total = 0;
            foreach (var v in values)
            {
                total += v;
            }
            return total;
        }

        public int ParamsOverload(params int[] values) => 1;
        public int ParamsOverload(params object[] values) => 2;
    }

    public struct MutableCounter
    {
        public int Value;
        public int Increment() => ++Value;
    }

    public struct OuterCounter
    {
        public MutableCounter Inner;
    }

    public sealed class StructFieldHolder
    {
        public readonly MutableCounter ReadonlyField = new MutableCounter { Value = 1 };
        public static readonly MutableCounter StaticReadonlyField = new MutableCounter { Value = 1 };
        public readonly OuterCounter ReadonlyOuter = new OuterCounter { Inner = new MutableCounter { Value = 10 } };
        public MutableCounter WritableField = new MutableCounter { Value = 1 };
    }

    public static class ConstValueTypeExtensions
    {
        public static int EchoValue(this int value) => value;
    }
}
