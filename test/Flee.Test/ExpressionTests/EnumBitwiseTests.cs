using System;
using System.Reflection;
using Flee.PublicTypes;

namespace Flee.Test.ExpressionTests;

[TestFixture]
public class EnumBitwiseTests
{
    public enum Signed8 : sbyte { }
    public enum Unsigned8 : byte { }
    public enum Signed16 : short { }
    public enum Unsigned16 : ushort { }
    public enum Signed32 : int { }
    public enum Unsigned32 : uint { }
    public enum Signed64 : long { }
    public enum Unsigned64 : ulong { }

    [TestCase("a and b", 2)]
    [TestCase("a or b", -1)]
    [TestCase("a xor b", -3)]
    public void MatchingOperandsPreserveEnumTypeAndBits(string formula, int expected)
    {
        foreach (Type type in new[] { typeof(Signed8), typeof(Unsigned8), typeof(Signed16), typeof(Unsigned16),
            typeof(Signed32), typeof(Unsigned32), typeof(Signed64), typeof(Unsigned64) })
        {
            var context = new ExpressionContext();
            context.Variables["a"] = Enum.ToObject(type, -2L);
            context.Variables["b"] = Enum.ToObject(type, 3);

            object result = context.CompileDynamic(formula).Evaluate();

            Assert.That(result, Is.TypeOf(type));
            Assert.That(result, Is.EqualTo(Enum.ToObject(type, (long)expected)), type.Name);
        }
    }

    [TestCase("and")]
    [TestCase("or")]
    [TestCase("xor")]
    public void MixedOperandsAreRejected(string op)
    {
        var context = new ExpressionContext();
        context.Variables["a"] = BindingFlags.Public;
        context.Variables["b"] = DayOfWeek.Monday;

        foreach (string formula in new[] { $"a {op} b", $"a {op} 1", $"1 {op} a" })
        {
            ExpressionCompileException? error = Assert.Throws<ExpressionCompileException>(() => context.CompileDynamic(formula));
            Assert.That(error!.Reason, Is.EqualTo(CompileExceptionReason.TypeMismatch), formula);
        }
    }
}
