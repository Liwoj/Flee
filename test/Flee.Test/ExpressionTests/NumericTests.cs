using System;
using System.Globalization;
using Flee.PublicTypes;

namespace Flee.Test.ExpressionTests;

[TestFixture]
public class NumericTests
{
    [TestCase("456 XOR 100", 428)]
    [TestCase("4294967295U XOR 4294967295U", 0U)]
    [TestCase("100L XOR 200L", 172L)]
    [TestCase("1 << 33", 2)]
    [TestCase("-8L >> 1", -4L)]
    [TestCase("1UL << 65", 2UL)]
    [TestCase("4294967295U >> 1", 2147483647U)]
    [TestCase("18446744073709551615UL >> 63", 1UL)]
    [TestCase("4294967295U / 2U", 2147483647U)]
    [TestCase("4294967295U % 2U", 1U)]
    [TestCase("42L ^ 0", 1L)]
    [TestCase("42L ^ 1", 42L)]
    public void IntegerOperationsPreserveWidthAndSign(string formula, object expected)
    {
        object result = new ExpressionContext().CompileDynamic(formula).Evaluate();

        Assert.That(result, Is.TypeOf(expected.GetType()));
        Assert.That(result, Is.EqualTo(expected));
    }

    // Boundary cases with the exact unchecked CLR result.
    [TestCase("2147483647 + 1", int.MinValue)]
    [TestCase("(-2147483647 - 1) - 1", int.MaxValue)]
    [TestCase("50000 * 50000", -1794967296)]
    [TestCase("4294967295U + 1U", 0U)]
    [TestCase("0U - 1U", uint.MaxValue)]
    [TestCase("65536U * 65536U", 0U)]
    [TestCase("9223372036854775807L + 1L", long.MinValue)]
    [TestCase("18446744073709551615UL + 1UL", 0UL)]
    [TestCase("cast(128, sbyte)", sbyte.MinValue)]
    [TestCase("cast(256, byte)", (byte)0)]
    [TestCase("cast(32768, short)", short.MinValue)]
    [TestCase("cast(-1, ushort)", ushort.MaxValue)]
    [TestCase("cast(4294967295U, int)", -1)]
    [TestCase("cast(-1, uint)", uint.MaxValue)]
    [TestCase("cast(18446744073709551615UL, long)", -1L)]
    [TestCase("cast(-1L, ulong)", ulong.MaxValue)]
    [TestCase("cast(-1, ulong)", ulong.MaxValue)]
    public void OverflowDependsOnCheckedOption(string formula, object wrappedValue)
    {
        var context = new ExpressionContext();
        context.Options.ParseCulture = CultureInfo.InvariantCulture;
        context.Options.Checked = false;
        object result = context.CompileDynamic(formula).Evaluate();

        Assert.That(result, Is.TypeOf(wrappedValue.GetType()));
        Assert.That(result, Is.EqualTo(wrappedValue));

        context.Options.Checked = true;
        IDynamicExpression expression = context.CompileDynamic(formula);
        Assert.Throws<OverflowException>(() => expression.Evaluate());
    }

    [Test]
    public void UncheckedSignedIntegerCastToUInt64SignExtends()
    {
        var context = new ExpressionContext();
        context.Options.ParseCulture = CultureInfo.InvariantCulture;
        context.Options.Checked = false;
        context.Variables["sb"] = (sbyte)-1;
        context.Variables["s"] = (short)-1;
        context.Variables["i"] = -1;
        context.Variables["sbMin"] = sbyte.MinValue;
        context.Variables["sMin"] = short.MinValue;
        context.Variables["iMin"] = int.MinValue;

        Assert.That(context.CompileGeneric<ulong>("cast(sb, ulong)").Evaluate(), Is.EqualTo(unchecked((ulong)(sbyte)-1)));
        Assert.That(context.CompileGeneric<ulong>("cast(s, ulong)").Evaluate(), Is.EqualTo(unchecked((ulong)(short)-1)));
        Assert.That(context.CompileGeneric<ulong>("cast(i, ulong)").Evaluate(), Is.EqualTo(unchecked((ulong)-1)));
        Assert.That(context.CompileGeneric<ulong>("cast(sbMin, ulong)").Evaluate(), Is.EqualTo(unchecked((ulong)sbyte.MinValue)));
        Assert.That(context.CompileGeneric<ulong>("cast(sMin, ulong)").Evaluate(), Is.EqualTo(unchecked((ulong)short.MinValue)));
        Assert.That(context.CompileGeneric<ulong>("cast(iMin, ulong)").Evaluate(), Is.EqualTo(unchecked((ulong)int.MinValue)));

        context.Options.Checked = true;
        Assert.Throws<OverflowException>(() => context.CompileGeneric<ulong>("cast(sb, ulong)").Evaluate());
        Assert.Throws<OverflowException>(() => context.CompileGeneric<ulong>("cast(s, ulong)").Evaluate());
        Assert.Throws<OverflowException>(() => context.CompileGeneric<ulong>("cast(i, ulong)").Evaluate());
    }

    [TestCase("cast(128U, sbyte)")]
    [TestCase("cast(256U, byte)")]
    [TestCase("cast(32768U, short)")]
    [TestCase("cast(65536U, ushort)")]
    [TestCase("cast(2147483648L, int)")]
    [TestCase("cast(4294967296UL, uint)")]
    [TestCase("cast(9.0E+19, long)")]
    [TestCase("cast(-1.25, ulong)")]
    public void CheckedCastRejectsOutOfRangeValuesAtEvaluation(string formula)
    {
        var context = new ExpressionContext();
        context.Options.ParseCulture = CultureInfo.InvariantCulture;
        context.Options.Checked = true;
        IDynamicExpression expression = context.CompileDynamic(formula);

        Assert.Throws<OverflowException>(() => expression.Evaluate());
    }

    [TestCase("1 / 0")]
    [TestCase("1 % 0")]
    [TestCase("1.0M / 0.0M")]
    public void DivisionByZeroFailsAtEvaluation(string formula)
    {
        var context = new ExpressionContext();
        context.Options.ParseCulture = CultureInfo.InvariantCulture;
        IDynamicExpression expression = context.CompileDynamic(formula);

        Assert.Throws<DivideByZeroException>(() => expression.Evaluate());
    }

    [TestCase(RealLiteralDataType.Single, typeof(float))]
    [TestCase(RealLiteralDataType.Double, typeof(double))]
    [TestCase(RealLiteralDataType.Decimal, typeof(decimal))]
    public void RealLiteralDataType_UndefinedValue_PreservesPreviousSetting(RealLiteralDataType previous, Type expected)
    {
        var context = new ExpressionContext();
        context.Options.ParseCulture = CultureInfo.InvariantCulture;
        context.Options.RealLiteralDataType = previous;
        const RealLiteralDataType invalid = (RealLiteralDataType)999;

        ArgumentOutOfRangeException error = Assert.Throws<ArgumentOutOfRangeException>(
            () => context.Options.RealLiteralDataType = invalid)!;

        Assert.That(error.ParamName, Is.EqualTo("value"));
        Assert.That(error.ActualValue, Is.EqualTo(invalid));
        Assert.That(context.Options.RealLiteralDataType, Is.EqualTo(previous));
        Assert.That(context.CompileDynamic("1.5").Evaluate(), Is.TypeOf(expected));
    }

    [Test]
    public void DecimalModePreservesLiteralPrecisionDuringSubtractionAndComparison()
    {
        var context = new ExpressionContext();
        context.Options.ParseCulture = CultureInfo.InvariantCulture;
        context.Options.RealLiteralDataType = RealLiteralDataType.Decimal;
        object difference = context.CompileDynamic("1.0000000000000001 - 1.0").Evaluate();
        Assert.That(difference, Is.TypeOf<decimal>());
        Assert.That(difference, Is.EqualTo(0.0000000000000001m));

        context.Variables["amount"] = 9.9999999999999999m;
        IGenericExpression<bool> atLimit = context.CompileGeneric<bool>("amount >= 10.0");
        Assert.That(atLimit.Evaluate(), Is.False);
        context.Variables["amount"] = 10m;
        Assert.That(atLimit.Evaluate(), Is.True);
    }

    [Test]
    public void OptimizedPowerPromotesSubInt32TypesConsistently()
    {
        var context = new ExpressionContext();
        context.Options.Checked = true;
        context.Variables["b"] = (byte)20;
        context.Variables["s"] = (short)200;

        using (Assert.EnterMultipleScope())
        {
            object bytePower = context.CompileDynamic("b ^ 2").Evaluate();
            object bytePowerPlusZero = context.CompileDynamic("(b ^ 2) + 0").Evaluate();
            Assert.That(bytePower, Is.TypeOf<int>());
            Assert.That(bytePower, Is.EqualTo(400));
            Assert.That(bytePowerPlusZero, Is.EqualTo(400));

            Assert.That(context.CompileDynamic("b ^ 0").Evaluate(), Is.EqualTo(1));
            Assert.That(context.CompileDynamic("b ^ 1").Evaluate(), Is.EqualTo(20));

            object shortPower = context.CompileDynamic("s ^ 2").Evaluate();
            Assert.That(shortPower, Is.TypeOf<int>());
            Assert.That(shortPower, Is.EqualTo(40000));

            IDynamicExpression overflowExpr = context.CompileDynamic("s ^ 5");
            Assert.Throws<OverflowException>(() => overflowExpr.Evaluate());
        }
    }

    [Test]
    public void IntegerLiteralPowerExponentsAboveSixteenUseRepeatedMultiplication()
    {
        var uncheckedContext = new ExpressionContext();
        uncheckedContext.Options.Checked = false;

        var checkedContext = new ExpressionContext();
        checkedContext.Options.Checked = true;

        using (Assert.EnterMultipleScope())
        {
            object sixteen = uncheckedContext.CompileDynamic("2 ^ 16").Evaluate();
            Assert.That(sixteen, Is.TypeOf<int>());
            Assert.That(sixteen, Is.EqualTo(65536));

            object seventeen = uncheckedContext.CompileDynamic("2 ^ 17").Evaluate();
            Assert.That(seventeen, Is.TypeOf<int>());
            Assert.That(seventeen, Is.EqualTo(131072));

            object division = uncheckedContext.CompileDynamic("2 ^ 17 / 3").Evaluate();
            Assert.That(division, Is.TypeOf<int>());
            Assert.That(division, Is.EqualTo(43690));

            IGenericExpression<int> generic = uncheckedContext.CompileGeneric<int>("2 ^ 17");
            Assert.That(generic.Evaluate(), Is.EqualTo(131072));

            object uncheckedOverflow = uncheckedContext.CompileDynamic("2 ^ 31").Evaluate();
            Assert.That(uncheckedOverflow, Is.TypeOf<int>());
            Assert.That(uncheckedOverflow, Is.EqualTo(int.MinValue));

            IDynamicExpression checkedOverflow = checkedContext.CompileDynamic("2 ^ 31");
            Assert.Throws<OverflowException>(() => checkedOverflow.Evaluate());
        }
    }

    [Test]
    public void UnaryNegationOfIntegerMinValueRespectsCheckedOption()
    {
        var context = new ExpressionContext();
        context.Variables["minInt"] = int.MinValue;
        context.Variables["minLong"] = long.MinValue;
        context.Variables["maxUInt"] = uint.MaxValue;

        context.Options.Checked = false;
        using (Assert.EnterMultipleScope())
        {
            Assert.That(context.CompileGeneric<int>("-minInt").Evaluate(), Is.EqualTo(int.MinValue));
            Assert.That(context.CompileGeneric<long>("-minLong").Evaluate(), Is.EqualTo(long.MinValue));
            Assert.That(context.CompileGeneric<int>("-(-2147483648)").Evaluate(), Is.EqualTo(int.MinValue));
            Assert.That(context.CompileGeneric<long>("-(-9223372036854775808)").Evaluate(), Is.EqualTo(long.MinValue));
            Assert.That(context.CompileGeneric<int>("-(-42)").Evaluate(), Is.EqualTo(42));
            Assert.That(context.CompileGeneric<long>("-maxUInt").Evaluate(), Is.EqualTo(-4294967295L));
        }

        context.Options.Checked = true;
        IGenericExpression<int> negMinInt = context.CompileGeneric<int>("-minInt");
        IGenericExpression<long> negMinLong = context.CompileGeneric<long>("-minLong");
        IGenericExpression<int> negMinIntLiteral = context.CompileGeneric<int>("-(-2147483648)");
        IGenericExpression<long> negMinLongLiteral = context.CompileGeneric<long>("-(-9223372036854775808)");
        using (Assert.EnterMultipleScope())
        {
            Assert.Throws<OverflowException>(() => negMinInt.Evaluate());
            Assert.Throws<OverflowException>(() => negMinLong.Evaluate());
            Assert.Throws<OverflowException>(() => negMinIntLiteral.Evaluate());
            Assert.Throws<OverflowException>(() => negMinLongLiteral.Evaluate());
            Assert.That(context.CompileGeneric<long>("-maxUInt").Evaluate(), Is.EqualTo(-4294967295L));
            Assert.That(context.CompileGeneric<int>("-2147483648").Evaluate(), Is.EqualTo(int.MinValue));
            Assert.That(context.CompileGeneric<long>("-9223372036854775808").Evaluate(), Is.EqualTo(long.MinValue));
            Assert.That(context.CompileGeneric<int>("-(-42)").Evaluate(), Is.EqualTo(42));
        }
    }

    [Test]
    public void BitwiseNotNarrowsSubInt32IntegralTypes([Values(false, true)] bool isChecked)
    {
        var context = new ExpressionContext();
        context.Options.Checked = isChecked;
        context.Variables["b"] = (byte)20;
        context.Variables["u"] = (ushort)20;
        context.Variables["sb"] = (sbyte)20;
        context.Variables["s"] = (short)20;

        using (Assert.EnterMultipleScope())
        {
            object notByte = context.CompileDynamic("not b").Evaluate();
            Assert.That(notByte, Is.TypeOf<byte>());
            Assert.That(notByte, Is.EqualTo((byte)235));
            Assert.That(context.CompileGeneric<int>("(not b) + 0").Evaluate(), Is.EqualTo(235));
            Assert.That(context.CompileGeneric<bool>("(not b) = 235").Evaluate(), Is.True);

            object notUShort = context.CompileDynamic("not u").Evaluate();
            Assert.That(notUShort, Is.TypeOf<ushort>());
            Assert.That(notUShort, Is.EqualTo((ushort)65515));
            Assert.That(context.CompileGeneric<int>("(not u) + 0").Evaluate(), Is.EqualTo(65515));
            Assert.That(context.CompileGeneric<bool>("(not u) = 65515").Evaluate(), Is.True);

            object notSByte = context.CompileDynamic("not sb").Evaluate();
            Assert.That(notSByte, Is.TypeOf<sbyte>());
            Assert.That(notSByte, Is.EqualTo((sbyte)-21));
            Assert.That(context.CompileGeneric<int>("(not sb) + 0").Evaluate(), Is.EqualTo(-21));

            object notShort = context.CompileDynamic("not s").Evaluate();
            Assert.That(notShort, Is.TypeOf<short>());
            Assert.That(notShort, Is.EqualTo((short)-21));
            Assert.That(context.CompileGeneric<int>("(not s) + 0").Evaluate(), Is.EqualTo(-21));
        }
    }

    public enum UIntBackedEnum : uint { Max = uint.MaxValue }
    public enum LongBackedEnum : long { Min = long.MinValue }

    [Test]
    public void UnaryNegationRejectsEnumTypes()
    {
        var context = new ExpressionContext();
        context.Variables["day"] = DayOfWeek.Monday;
        context.Variables["minDay"] = (DayOfWeek)int.MinValue;
        context.Variables["uintEnum"] = UIntBackedEnum.Max;
        context.Variables["longEnum"] = LongBackedEnum.Min;

        foreach (string? formula in new[] { "-day", "-minDay", "-uintEnum", "-longEnum" })
        {
            ExpressionCompileException? ex = Assert.Throws<ExpressionCompileException>(() => context.CompileDynamic(formula), formula);
            Assert.That(ex!.Reason, Is.EqualTo(CompileExceptionReason.TypeMismatch), formula);
        }
    }

    [TestCase("1.0E+30m")]
    [TestCase("999999999999999999999999999999m")]
    public void OverflowingDecimalLiteralThrowsConstantOverflowWithElementName(string formula)
    {
        var context = new ExpressionContext();
        context.Options.ParseCulture = CultureInfo.InvariantCulture;

        ExpressionCompileException? ex = Assert.Throws<ExpressionCompileException>(() => context.CompileDynamic(formula));
        Assert.That(ex?.Reason, Is.EqualTo(CompileExceptionReason.ConstantOverflow));
        Assert.That(ex?.Message, Does.StartWith("DecimalLiteralElement:"));
    }

    [TestCase("1.0E+400", "DoubleLiteralElement:")]
    [TestCase("1.0E+40f", "SingleLiteralElement:")]
    public void OverflowingFloatingPointLiteralsThrowConstantOverflow(string formula, string expectedPrefix)
    {
        var context = new ExpressionContext();
        context.Options.ParseCulture = CultureInfo.InvariantCulture;

        ExpressionCompileException? ex = Assert.Throws<ExpressionCompileException>(() => context.CompileDynamic(formula));
        Assert.That(ex?.Reason, Is.EqualTo(CompileExceptionReason.ConstantOverflow));
        Assert.That(ex?.Message, Does.StartWith(expectedPrefix));
    }
}
