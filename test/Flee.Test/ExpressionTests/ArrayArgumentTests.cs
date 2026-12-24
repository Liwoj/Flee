using System;
using System.Globalization;
using Flee.PublicTypes;
using NUnit.Framework;

namespace Flee.Test.ExpressionTests
{
    [TestFixture]
    public class ArrayArgumentTests
    {
        [TestCase(byte.MaxValue)]
        [TestCase(sbyte.MinValue)]
        [TestCase(short.MinValue)]
        [TestCase(ushort.MaxValue)]
        [TestCase(uint.MaxValue)]
        [TestCase(long.MinValue)]
        [TestCase(ulong.MaxValue)]
        [TestCase(1.25f)]
        [TestCase(true)]
        [TestCase('Ž')]
        public void ArrayElementPreservesItsTypeAndValue(object value)
        {
            var array = Array.CreateInstance(value.GetType(), 2);
            array.SetValue(value, 1);
            var context = new ExpressionContext();
            context.Variables["items"] = array;

            var result = context.CompileDynamic("items[1]").Evaluate();

            Assert.That(result, Is.TypeOf(value.GetType()));
            Assert.That(result, Is.EqualTo(value));
        }

        [Test]
        public void ArrayOfDatesCanReturnTheEntireValue()
        {
            var context = new ExpressionContext();
            var date = new DateTime(2026, 12, 24);
            context.Variables["dates"] = new[] { date };

            Assert.That(context.CompileGeneric<DateTime>("dates[0]").Evaluate(), Is.EqualTo(date));
        }

        public static class Functions
        {
            public static byte LastByte(params byte[] values) => values[1];
            public static short LastShort(params short[] values) => values[1];
            public static long LastLong(params long[] values) => values[1];
            public static float LastSingle(params float[] values) => values[1];
            public static double LastDouble(params double[] values) => values[1];
        }

        [TestCase("LastByte", (byte)255, (byte)255)]
        [TestCase("LastShort", (sbyte)-1, (short)-1)]
        [TestCase("LastLong", uint.MaxValue, 4294967295L)]
        [TestCase("LastSingle", (ushort)65535, 65535f)]
        [TestCase("LastDouble", uint.MaxValue, 4294967295d)]
        public void ExpandedParamsConvertEachArgumentToTheElementType(string function, object value, object expected)
        {
            var context = new ExpressionContext();
            context.Options.ParseCulture = CultureInfo.InvariantCulture;
            context.Imports.AddType(typeof(Functions));
            context.Variables["first"] = (byte)0;
            context.Variables["second"] = value;

            var result = context.CompileDynamic($"{function}(first, second)").Evaluate();

            Assert.That(result, Is.TypeOf(expected.GetType()));
            Assert.That(result, Is.EqualTo(expected));
        }
    }
}
