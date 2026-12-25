using System.Globalization;
using System.Linq;
using Flee.PublicTypes;
using NUnit.Framework;

namespace Flee.Test.ExpressionTests
{
    [TestFixture]
    public class ExpressionCompilationTests
    {
        // Debug builds also validate the emitted IL length on the executing runtime.
        [Test]
        public void CompilesStraightLineArithmetic()
        {
            var expression = new ExpressionContext().CompileGeneric<int>("1 + 2");

            Assert.That(expression.Evaluate(), Is.EqualTo(3));
        }

        [Test, SetCulture("cs-CZ")]
        public void InvariantArgumentSeparatorIsNotParsedAsADecimalComma()
        {
            var context = new ExpressionContext();
            context.Options.ParseCulture = CultureInfo.InvariantCulture;

            var expression = context.CompileGeneric<string>("\"TEST\".Substring(0,2)");

            Assert.That(expression.Evaluate(), Is.EqualTo("TE"));
        }

        [Test]
        public void ConcatenationCombinesStringsAndBoxedValues()
        {
            var context = new ExpressionContext();
            context.Variables["name"] = "item";
            context.Variables["number"] = 42;
            var label = context.CompileDynamic("name + \" #\" + number");

            Assert.That(label.Evaluate(), Is.EqualTo("item #42"));
        }

        [Test]
        public void DurationLiteralPreservesDaysAndTime()
        {
            var result = new ExpressionContext().CompileDynamic("##1.02:03:04#").Evaluate();
            Assert.That(result, Is.EqualTo(new System.TimeSpan(1, 2, 3, 4)));
        }

        [Test, SetCulture("cs-CZ")]
        [TestCase("##23:45#", "23:45:00")]
        [TestCase("##23:00:00#", "23:00:00")]
        [TestCase("##1.23:45#", "1.23:45:00")]
        [TestCase("##1.01:00:00#", "1.01:00:00")]
        [TestCase("##12.23:45:11#", "12.23:45:11")]
        [TestCase("##129.23:45:11.44#", "129.23:45:11.4400000")]
        [TestCase("##129.23:45:11.1234567#", "129.23:45:11.1234567")]
        public void DurationLiteralUsesInvariantConstantFormat(string formula, string expectedConstant)
        {
            var expected = System.TimeSpan.ParseExact(expectedConstant, "c", CultureInfo.InvariantCulture);
            var actual = new ExpressionContext().CompileGeneric<System.TimeSpan>(formula).Evaluate();

            Assert.That(actual, Is.EqualTo(expected));
        }

        [Test]
        public void DateTimeLiteralPreservesDateTimeKind()
        {
            var context = new ExpressionContext();
            context.ParserOptions.DateTimeFormat = "yyyy-MM-ddTHH:mm:ssK";

            var expected = System.DateTime.ParseExact(
                "2026-01-01T12:00:00Z",
                context.ParserOptions.DateTimeFormat,
                CultureInfo.InvariantCulture,
                DateTimeStyles.None);
            var actual = context.CompileGeneric<System.DateTime>("#2026-01-01T12:00:00Z#").Evaluate();

            using (Assert.EnterMultipleScope())
            {
                Assert.That(actual, Is.EqualTo(expected));
                Assert.That(actual.Kind, Is.EqualTo(expected.Kind));
                Assert.That(actual.Kind, Is.Not.EqualTo(System.DateTimeKind.Unspecified));
            }
        }

        [Test]
        public void CompilesBothPathsAcrossALongBranch([Values(false, true)] bool emitToAssembly)
        {
            var context = new ExpressionContext();
            context.Options.ParseCulture = CultureInfo.InvariantCulture;
            context.Options.EmitToAssembly = emitToAssembly;
            context.Variables["skip"] = true;
            context.Variables["amount"] = 2;
            var sum = string.Join(" + ", Enumerable.Repeat("amount", 40));
            var expression = context.CompileGeneric<int>($"if(skip, {sum}, {sum}) + if(skip, 7, {sum})");

            Assert.That(expression.Evaluate(), Is.EqualTo(87));
            context.Variables["skip"] = false;
            Assert.That(expression.Evaluate(), Is.EqualTo(160));
        }

        [Test]
        public void LogicalAndConditionalOperatorsShortCircuitUntakenBranches()
        {
            var context = new ExpressionContext(new ShortCircuitOwner());
            context.Options.ParseCulture = CultureInfo.InvariantCulture;

            using (Assert.EnterMultipleScope())
            {
                Assert.That(context.CompileGeneric<bool>("true or (Fail() > 0)").Evaluate(), Is.True);
                Assert.That(context.CompileGeneric<bool>("false or (false and (Fail() > 0))").Evaluate(), Is.False);
                Assert.That(context.CompileGeneric<bool>("false and (Fail() > 0)").Evaluate(), Is.False);
                Assert.That(context.CompileGeneric<bool>("true and (true or (Fail() > 0))").Evaluate(), Is.True);
                Assert.That(context.CompileGeneric<bool>("(true xor true) and (Fail() > 0)").Evaluate(), Is.False);
                Assert.That(context.CompileGeneric<bool>("(true xor false) or (Fail() > 0)").Evaluate(), Is.True);
                Assert.That(context.CompileGeneric<int>("if(true, 1, Fail())").Evaluate(), Is.EqualTo(1));
                Assert.That(context.CompileGeneric<int>("if(false, Fail(), 2)").Evaluate(), Is.EqualTo(2));
            }
        }

        [Test]
        public void OnDemandFunctionEmitsTempLocalsAndRespectsShortCircuiting()
        {
            int invocations = 0;
            var context = new ExpressionContext();
            context.Options.ParseCulture = CultureInfo.InvariantCulture;
            context.Variables.ResolveFunction += (_, args) =>
            {
                if (string.Equals(args.FunctionName, "x", System.StringComparison.OrdinalIgnoreCase))
                {
                    args.ReturnType = typeof(int);
                }
            };
            context.Variables.InvokeFunction += (_, args) =>
            {
                if (string.Equals(args.FunctionName, "x", System.StringComparison.OrdinalIgnoreCase))
                {
                    invocations++;
                    args.Result = 2;
                }
            };

            using (Assert.EnterMultipleScope())
            {
                Assert.That(context.CompileGeneric<bool>("true OR (x() > 1)").Evaluate(), Is.True);
                Assert.That(invocations, Is.Zero);
                Assert.That(context.CompileGeneric<bool>("false OR (x() > 1)").Evaluate(), Is.True);
                Assert.That(invocations, Is.EqualTo(1));
            }
        }

        [Test]
        public void ShortAndLongBranchBoundaryAndLongInBranchCompileAndEvaluate()
        {
            var context = new ExpressionContext();
            context.Options.ParseCulture = CultureInfo.InvariantCulture;

            const string shortBranch127 =
                "if(false, 2.0f+2.0f+2.0f+2.0f+2.0f+2.0f+2.0f+2.0f+2.0f+2.0f+2.0f+2.0f+2.0f+2.0f+2.0f+2.0f+2.0f+2.0f+2.0f+2.0f + 1.0f, 0)";
            const string longBranch128 =
                "if(false, 2.0f+2.0f+2.0f+2.0f+2.0f+2.0f+2.0f+2.0f+2.0f+2.0f+2.0f+2.0f+2.0f+2.0f+2.0f+2.0f+2.0f+2.0f+2.0f+2.0f + 10 + 1, 0)";
            const string longInBranch =
                "(2^26) in (1, 2.0*2.0*2.0*2.0*2.0*2.0*2.0*2.0*2.0*2.0*2.0*2.0*2.0*2.0*2.0*2.0*2.0*2.0*2.0*2.0*2.0*2.0*2.0*2.0*2.0*2.0, 3)";

            using (Assert.EnterMultipleScope())
            {
                Assert.That(context.CompileGeneric<float>(shortBranch127).Evaluate(), Is.Zero);
                Assert.That(context.CompileGeneric<float>(longBranch128).Evaluate(), Is.Zero);
                Assert.That(context.CompileGeneric<bool>(longInBranch).Evaluate(), Is.True);
            }
        }

        [Test]
        public void DateTimeAndTimeSpanLiteralsSupportArithmeticComparisonAndProperties()
        {
            var context = new ExpressionContext();
            context.Options.ParseCulture = CultureInfo.InvariantCulture;
            context.ParserOptions.DateTimeFormat = "dd/MM/yyyy";

            using (Assert.EnterMultipleScope())
            {
                Assert.That(context.CompileGeneric<System.TimeSpan>("#02/11/2008# - #01/11/2008#").Evaluate(), Is.EqualTo(System.TimeSpan.FromDays(1)));
                Assert.That(context.CompileGeneric<System.DateTime>("#02/11/2008# - ##1.00:00#").Evaluate(), Is.EqualTo(new System.DateTime(2008, 11, 1)));
                Assert.That(context.CompileGeneric<System.DateTime>("#02/11/2008# + ##1.00:00#").Evaluate(), Is.EqualTo(new System.DateTime(2008, 11, 3)));
                Assert.That(context.CompileGeneric<bool>("#02/11/2008# < #22/02/2009#").Evaluate(), Is.True);
                Assert.That(context.CompileGeneric<bool>("##1.11:22# > ##1.01:22#").Evaluate(), Is.True);
                Assert.That(context.CompileGeneric<int>("(#02/11/2008# - #01/11/2008#).Days").Evaluate(), Is.EqualTo(1));
                Assert.That(context.CompileGeneric<int>("##1.22:33#.Minutes").Evaluate(), Is.EqualTo(33));
            }
        }

        private sealed class ShortCircuitOwner
        {
            public int Fail() => throw new System.InvalidOperationException("Branch should not have been evaluated.");
        }
    }
}
