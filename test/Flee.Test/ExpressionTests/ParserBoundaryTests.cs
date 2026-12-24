using System;
using System.Threading;
using Flee.PublicTypes;
using NUnit.Framework;

namespace Flee.Test.ExpressionTests
{
    [TestFixture]
    public class ParserBoundaryTests
    {
        [TestCase("0x7FFFFFFF", int.MaxValue)]
        [TestCase("0x80000000", 2147483648U)]
        [TestCase("0xFFFFFFFFu", uint.MaxValue)]
        [TestCase("0x100000000", 4294967296L)]
        [TestCase("0x7fffffffffffffff", long.MaxValue)]
        [TestCase("0x8000000000000000", 9223372036854775808UL)]
        [TestCase("0xFfFfFfFfFfFfFfFfLU", ulong.MaxValue)]
        [TestCase("0xDeAdUL", 57005UL)]
        public void HexadecimalLiteralsRespectMagnitudeAndSuffix(string formula, object expected)
        {
            var result = new ExpressionContext().CompileDynamic(formula).Evaluate();
            Assert.That(result, Is.TypeOf(expected.GetType()));
            Assert.That(result, Is.EqualTo(expected));
        }

        [TestCase("\"a\\tb\\nc\\r\"", "a\tb\nc\r")]
        [TestCase("\"a\\\"b\\\\c\"", "a\"b\\c")]
        [TestCase("\"\\u017D,;\"", "Ž,;")]
        [TestCase("\"\\\\u0041\"", "\\u0041")]
        [TestCase("\"\\u005cn\"", "\\n")]
        [TestCase("\"\\u005c\\u005c\"", "\\\\")]
        [TestCase("\"\\\\u005cn\"", "\\u005cn")]
        [TestCase("\"\\\\\\u0041\"", "\\A")]
        [TestCase("'\\u017D'", 'Ž')]
        [TestCase("'\\U017D'", 'Ž')]
        [TestCase("\"\\U0041\\T\\N\\R\"", "A\t\n\r")]
        [TestCase("'\\''", '\'')]
        public void EscapesAreDecodedInsideLiterals(string formula, object expected)
        {
            Assert.That(new ExpressionContext().CompileDynamic(formula).Evaluate(), Is.EqualTo(expected));
        }

        [TestCase("1 +\n @")]
        [TestCase("\"unterminated")]
        [TestCase("\"\\u12\"")]
        [TestCase("'ab'")]
        [TestCase("0x")]
        [TestCase("1 + ) + (")]
        public void MalformedInputProducesADiagnosticAndAllowsTheNextCompilation(string formula)
        {
            var context = new ExpressionContext();
            var error = Assert.Throws<ExpressionCompileException>(() => context.CompileDynamic(formula));
            Assert.That(error!.Reason, Is.EqualTo(CompileExceptionReason.SyntaxError));
            Assert.That(error.Message, Is.Not.Empty);
            Assert.That(context.CompileDynamic("1 + 1").Evaluate(), Is.EqualTo(2));
        }

        [Test]
        public void LiteralAndFollowingTokenSurviveMultipleBufferReads()
        {
            var text = new string('a', 10000);
            var context = new ExpressionContext();
            var expression = context.CompileDynamic($"\"{text}\" + \"end\"");
            Assert.That(expression.Evaluate(), Is.EqualTo(text + "end"));
            Assert.That(context.CompileDynamic("\"short\"").Evaluate(), Is.EqualTo("short"));
        }

        [Test]
        public void LongBacktrackingInputsDoNotOverflowStack()
        {
            Exception? threadFailure = null;
            var thread = new Thread(() =>
            {
                try
                {
                    var context = new ExpressionContext();

                    var longIntError = Assert.Throws<ExpressionCompileException>(() => context.CompileDynamic(new string('1', 20000)));
                    Assert.That(longIntError!.Reason, Is.EqualTo(CompileExceptionReason.ConstantOverflow));

                    var unterminatedStringError = Assert.Throws<ExpressionCompileException>(() => context.CompileDynamic("\"" + new string('a', 20000)));
                    Assert.That(unterminatedStringError!.Reason, Is.EqualTo(CompileExceptionReason.SyntaxError));
                }
                catch (Exception ex)
                {
                    threadFailure = ex;
                }
            }, maxStackSize: 512 * 1024);

            thread.Start();
            thread.Join();

            if (threadFailure != null)
            {
                throw threadFailure;
            }
        }

        [Test]
        public void ParseExceptionDetailsHandlesNullAndNonNullDetails()
        {
            var withoutDetails = new Flee.Parsing.ParseException(
                Flee.Parsing.ParseException.ErrorType.UNEXPECTED_EOF,
                "eof",
                1,
                1);
            Assert.That(withoutDetails.Details, Is.Empty);
            Assert.That(withoutDetails.GetDetails(), Is.Empty);

            var expected = new System.Collections.ArrayList { "INTEGER", "IDENTIFIER" };
            var withDetails = new Flee.Parsing.ParseException(
                Flee.Parsing.ParseException.ErrorType.UNEXPECTED_TOKEN,
                ")",
                expected,
                1,
                3);
            Assert.That(withDetails.Details, Is.EqualTo(expected));
            Assert.That(withDetails.Details, Is.Not.SameAs(expected));
        }

        [Test]
        public void ParseResetsAnalyzerServicesWhenSyntaxErrorOccurs()
        {
            var context = new ExpressionContext();

            var ex = Assert.Throws<ExpressionCompileException>(() => context.CompileDynamic("1 +"));
            Assert.That(ex?.Reason, Is.EqualTo(CompileExceptionReason.SyntaxError));

            var parserProp = typeof(ExpressionContext).GetProperty("Parser", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            var parser = parserProp!.GetValue(context);
            var analyzerProp = parser!.GetType().GetProperty("Analyzer", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public);
            var analyzer = analyzerProp!.GetValue(parser);
            var servicesField = analyzer!.GetType().GetField("_myServices", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);

            Assert.That(servicesField!.GetValue(analyzer), Is.Null);
            Assert.That(context.CompileGeneric<int>("1 + 2").Evaluate(), Is.EqualTo(3));
            Assert.That(servicesField.GetValue(analyzer), Is.Null);
        }

        [Test]
        public void RepeatElementBacktrackingFindsShorterMatchWhenLongestFails()
        {
            var regExpType = typeof(ExpressionContext).Assembly.GetType("Flee.Parsing.RegExp", throwOnError: true)!;
            var matcherMethod = regExpType.GetMethod("Matcher", new[] { typeof(string) })!;

            static (bool matched, string value) MatchFromBeginning(Type regExpType, System.Reflection.MethodInfo matcherMethod, string pattern, string input)
            {
                var regex = Activator.CreateInstance(regExpType, pattern)!;
                var matcher = matcherMethod.Invoke(regex, new object[] { input })!;
                var matched = (bool)matcher.GetType().GetMethod("MatchFromBeginning")!.Invoke(matcher, null)!;
                return (matched, matcher.ToString()!);
            }

            // Greedy repetition must backtrack from the longest match to a shorter match so the trailing token matches
            var (matched1, value1) = MatchFromBeginning(regExpType, matcherMethod, "a+ab", "aaaab");
            Assert.That(matched1, Is.True);
            Assert.That(value1, Is.EqualTo("aaaab"));

            // Input "aaaa" also distinguishes greedy longest-first ("aaaa") from shortest-first ("aa")
            var (matched2, value2) = MatchFromBeginning(regExpType, matcherMethod, "a{1,4}a", "aaaa");
            Assert.That(matched2, Is.True);
            Assert.That(value2, Is.EqualTo("aaaa"));
        }
    }
}
