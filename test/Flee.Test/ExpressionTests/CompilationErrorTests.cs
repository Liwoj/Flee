using System.Globalization;
using Flee.PublicTypes;
using NUnit.Framework;

namespace Flee.Test.ExpressionTests
{
    [TestFixture]
    public class CompilationErrorTests
    {
        [TestCase("1 +", CompileExceptionReason.SyntaxError)]
        [TestCase("(1 + 2", CompileExceptionReason.SyntaxError)]
        [TestCase("missing + 1", CompileExceptionReason.UndefinedName)]
        [TestCase("unknown(1)", CompileExceptionReason.UndefinedName)]
        [TestCase("\"abc\".Missing", CompileExceptionReason.UndefinedName)]
        [TestCase("cast(1, missing.Type[])", CompileExceptionReason.UndefinedName)]
        [TestCase("true + 1", CompileExceptionReason.TypeMismatch)]
        [TestCase("1.5 << 2", CompileExceptionReason.TypeMismatch)]
        [TestCase("1 >> 2.5", CompileExceptionReason.TypeMismatch)]
        [TestCase("if(1, 2, 3)", CompileExceptionReason.TypeMismatch)]
        [TestCase("cast(true, int)", CompileExceptionReason.InvalidExplicitCast)]
        [TestCase("cast(\"text\", int)", CompileExceptionReason.InvalidExplicitCast)]
        [TestCase("cast(42, string)", CompileExceptionReason.InvalidExplicitCast)]
        [TestCase("null + 1", CompileExceptionReason.TypeMismatch)]
        [TestCase("cast(null, int)", CompileExceptionReason.InvalidExplicitCast)]
        [TestCase("100 in (1, 2, \"abc\")", CompileExceptionReason.TypeMismatch)]
        [TestCase("'a' in ()", CompileExceptionReason.SyntaxError)]
        [TestCase("##1.44:30#", CompileExceptionReason.InvalidFormat)]
        [TestCase("##0.24:00#", CompileExceptionReason.InvalidFormat)]
        [TestCase("##0.00:60#", CompileExceptionReason.InvalidFormat)]
        [TestCase("##0.00:44.12345678#", CompileExceptionReason.SyntaxError)]
        [TestCase("##24:00#", CompileExceptionReason.InvalidFormat)]
        [TestCase("##24:00:00#", CompileExceptionReason.InvalidFormat)]
        [TestCase("##25:00:00#", CompileExceptionReason.InvalidFormat)]
        [TestCase("##24:01:02#", CompileExceptionReason.InvalidFormat)]
        [TestCase("##24:01:02.5#", CompileExceptionReason.InvalidFormat)]
        [TestCase("##0.24:00:00#", CompileExceptionReason.InvalidFormat)]
        [TestCase("##99:23:59#", CompileExceptionReason.InvalidFormat)]
        public void InvalidExpressionReportsReasonAndContextCanBeReused(
            string formula, CompileExceptionReason reason)
        {
            var context = new ExpressionContext();
            context.Options.ParseCulture = CultureInfo.InvariantCulture;

            var error = Assert.Throws<ExpressionCompileException>(() => context.CompileDynamic(formula));

            Assert.That(error!.Reason, Is.EqualTo(reason));
            Assert.That(error.Message, Is.Not.Empty);
            Assert.That(context.CompileDynamic("1 + 2").Evaluate(), Is.EqualTo(3));
        }

        [Test]
        public void VoidMethodAndNullForValueTypeArgumentFailAtCompilation()
        {
            var context = new ExpressionContext(new ErrorOwner());
            context.Options.ParseCulture = CultureInfo.InvariantCulture;
            context.Imports.AddType(typeof(System.Math), "Math");

            using (Assert.EnterMultipleScope())
            {
                var voidError = Assert.Throws<ExpressionCompileException>(() => context.CompileDynamic("DoNothing()"));
                Assert.That(voidError?.Reason, Is.EqualTo(CompileExceptionReason.FunctionHasNoReturnValue));

                var nullArgError = Assert.Throws<ExpressionCompileException>(() => context.CompileDynamic("Math.Cos(null)"));
                Assert.That(nullArgError?.Reason, Is.EqualTo(CompileExceptionReason.UndefinedName));
            }
        }

        private sealed class ErrorOwner
        {
            public void DoNothing() { }
        }
    }
}
