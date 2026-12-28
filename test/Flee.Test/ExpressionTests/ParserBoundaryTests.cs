using System;
using System.Diagnostics;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Threading;
using Flee.PublicTypes;

namespace Flee.Test.ExpressionTests;

[TestFixture]
public class ParserBoundaryTests
{
    [Test]
    public void DeeplyNestedParenthesesPreserveTheInnerExpression()
    {
        const int depth = 256;
        string formula = new string('(', depth) + "1 + 2" + new string(')', depth) + " * 3";

        Assert.That(new ExpressionContext().CompileGeneric<int>(formula).Evaluate(), Is.EqualTo(9));
    }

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
        object result = new ExpressionContext().CompileDynamic(formula).Evaluate();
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

    [TestCase("\n")]
    [TestCase("\r\n")]
    public void UnexpectedCharacterReportsItsPositionAfterNewline(string newline)
    {
        var context = new ExpressionContext();
        ExpressionCompileException? error = Assert.Throws<ExpressionCompileException>(
            () => context.CompileDynamic("1 +" + newline + " @"));

        Assert.That(error!.Message, Does.Contain("on line: 2 column: 2"));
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
        ExpressionCompileException? error = Assert.Throws<ExpressionCompileException>(() => context.CompileDynamic(formula));
        Assert.That(error!.Reason, Is.EqualTo(CompileExceptionReason.SyntaxError));
        Assert.That(error.Message, Is.Not.Empty);
        Assert.That(context.CompileDynamic("1 + 1").Evaluate(), Is.EqualTo(2));
    }

    [Test]
    public void LiteralAndFollowingTokenSurviveMultipleBufferReads()
    {
        string text = new string('a', 10000);
        var context = new ExpressionContext();
        IDynamicExpression expression = context.CompileDynamic($"\"{text}\" + \"end\"");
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

                ExpressionCompileException? longIntError = Assert.Throws<ExpressionCompileException>(() => context.CompileDynamic(new string('1', 20000)));
                Assert.That(longIntError!.Reason, Is.EqualTo(CompileExceptionReason.ConstantOverflow));

                ExpressionCompileException? unterminatedStringError = Assert.Throws<ExpressionCompileException>(() => context.CompileDynamic("\"" + new string('a', 20000)));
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

        ExpressionCompileException? ex = Assert.Throws<ExpressionCompileException>(() => context.CompileDynamic("1 +"));
        Assert.That(ex?.Reason, Is.EqualTo(CompileExceptionReason.SyntaxError));

        PropertyInfo? parserProp = typeof(ExpressionContext).GetProperty("Parser", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
        object? parser = parserProp!.GetValue(context);
        PropertyInfo? analyzerProp = parser!.GetType().GetProperty("Analyzer", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public);
        object? analyzer = analyzerProp!.GetValue(parser);
        FieldInfo? servicesField = analyzer!.GetType().GetField("_myServices", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);

        Assert.That(servicesField!.GetValue(analyzer), Is.Null);
        Assert.That(context.CompileGeneric<int>("1 + 2").Evaluate(), Is.EqualTo(3));
        Assert.That(servicesField.GetValue(analyzer), Is.Null);
    }

    [Test]
    public void RepeatElementBacktrackingFindsShorterMatchWhenLongestFails()
    {
        Type regExpType = typeof(ExpressionContext).Assembly.GetType("Flee.Parsing.RegExp", throwOnError: true)!;
        MethodInfo matcherMethod = regExpType.GetMethod("Matcher", new[] { typeof(string) })!;

        static (bool matched, string value) MatchFromBeginning(Type regExpType, System.Reflection.MethodInfo matcherMethod, string pattern, string input)
        {
            object regex = Activator.CreateInstance(regExpType, pattern)!;
            object matcher = matcherMethod.Invoke(regex, new object[] { input })!;
            bool matched = (bool)matcher.GetType().GetMethod("MatchFromBeginning")!.Invoke(matcher, null)!;
            return (matched, matcher.ToString()!);
        }

        // Greedy repetition must backtrack from the longest match to a shorter match so the trailing token matches
        (bool matched1, string? value1) = MatchFromBeginning(regExpType, matcherMethod, "a+ab", "aaaab");
        Assert.That(matched1, Is.True);
        Assert.That(value1, Is.EqualTo("aaaab"));

        // Input "aaaa" also distinguishes greedy longest-first ("aaaa") from shortest-first ("aa")
        (bool matched2, string? value2) = MatchFromBeginning(regExpType, matcherMethod, "a{1,4}a", "aaaa");
        Assert.That(matched2, Is.True);
        Assert.That(value2, Is.EqualTo("aaaa"));

        // Suboptimal possessive step must not drop the true longest match on backtracking
        (bool matched3, string? value3) = MatchFromBeginning(regExpType, matcherMethod, "(aa|aaa)+b", "aaaab");
        Assert.That(matched3, Is.True);
        Assert.That(value3, Is.EqualTo("aaaab"));

        (bool matched4, string? value4) = MatchFromBeginning(regExpType, matcherMethod, "(ab|a|bc)+d", "abcd");
        Assert.That(matched4, Is.True);
        Assert.That(value4, Is.EqualTo("abcd"));

        (bool matched5, string? value5) = MatchFromBeginning(regExpType, matcherMethod, "(aa|aaa){2}", "aaaa");
        Assert.That(matched5, Is.True);
        Assert.That(value5, Is.EqualTo("aaaa"));
    }

    [Test]
    public void RepeatElementRecoversCleanlyAfterIOExceptionDuringBacktracking()
    {
        Assembly assembly = typeof(ExpressionContext).Assembly;
        Type regExpType = assembly.GetType("Flee.Parsing.RegExp", throwOnError: true)!;
        Type readerBufferType = assembly.GetType("Flee.Parsing.ReaderBuffer", throwOnError: true)!;
        MethodInfo matcherMethod = regExpType.GetMethod("Matcher", new[] { readerBufferType })!;

        object regex = Activator.CreateInstance(regExpType, "a+ab")!;
        object failingBuffer = Activator.CreateInstance(readerBufferType, new FailingAfterPrefixTextReader("aaaa"))!;
        object matcher = matcherMethod.Invoke(regex, new[] { failingBuffer })!;
        MethodInfo matchFromBeginning = matcher.GetType().GetMethod("MatchFromBeginning")!;
        MethodInfo resetMethod = matcher.GetType().GetMethod("Reset", new[] { readerBufferType })!;

        TargetInvocationException? tie = Assert.Throws<System.Reflection.TargetInvocationException>(() => matchFromBeginning.Invoke(matcher, null));
        Assert.That(tie?.InnerException, Is.TypeOf<System.IO.IOException>());

        // Reusing the same matcher with a valid buffer must succeed without stale _matchStart state.
        object validBuffer = Activator.CreateInstance(readerBufferType, new System.IO.StringReader("aaaab"))!;
        resetMethod.Invoke(matcher, new[] { validBuffer });
        Assert.That((bool)matchFromBeginning.Invoke(matcher, null)!, Is.True);
        Assert.That(matcher.ToString(), Is.EqualTo("aaaab"));
    }

    [Test]
    public void Peek_ReaderFails_PreservesExceptionOriginAndStopsReading()
    {
        using var reader = new FailingAfterPrefixTextReader("a");
        Type bufferType = typeof(ExpressionContext).Assembly.GetType("Flee.Parsing.ReaderBuffer", throwOnError: true)!;
        object buffer = Activator.CreateInstance(bufferType, reader)!;
        var peek = (Func<int, int>)bufferType.GetMethod("Peek")!.CreateDelegate(typeof(Func<int, int>), buffer);

        System.IO.IOException error = Assert.Throws<System.IO.IOException>(() => peek(1))!;

        Assert.That(error, Is.SameAs(reader.Failure));
        Assert.That(peek(0), Is.EqualTo((int)'a'));
        Assert.That(peek(1), Is.EqualTo(-1));
        MethodBase origin = new StackTrace(error).GetFrame(0)!.GetMethod()!;
        Assert.That(origin.DeclaringType, Is.EqualTo(typeof(FailingAfterPrefixTextReader)));
        Assert.That(origin.Name, Is.EqualTo(nameof(FailingAfterPrefixTextReader.Read)));
    }

    private sealed class FailingAfterPrefixTextReader : System.IO.TextReader
    {
        private readonly string _prefix;
        private bool _returnedPrefix;

        public FailingAfterPrefixTextReader(string prefix)
        {
            _prefix = prefix;
        }

        public System.IO.IOException Failure { get; } = new("Simulated read failure");

        [MethodImpl(MethodImplOptions.NoInlining)]
        public override int Read(char[] buffer, int index, int count)
        {
            if (!_returnedPrefix)
            {
                _returnedPrefix = true;
                int len = Math.Min(_prefix.Length, count);
                _prefix.CopyTo(0, buffer, index, len);
                return len;
            }

            throw Failure;
        }
    }

    [Test]
    public void RegExpMatchersDeepCloneCombineAndAlternativeChildElements()
    {
        Type regExpType = typeof(ExpressionContext).Assembly.GetType("Flee.Parsing.RegExp", throwOnError: true)!;
        MethodInfo matcherMethod = regExpType.GetMethod("Matcher", new[] { typeof(string) })!;
        const System.Reflection.BindingFlags nonPublicInstance = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;

        object regex = Activator.CreateInstance(regExpType, "a+b+|c+d+")!;
        object matcher1 = matcherMethod.Invoke(regex, new object[] { "aab" })!;
        object matcher2 = matcherMethod.Invoke(regex, new object[] { "ccd" })!;

        FieldInfo elemField = matcher1.GetType().GetField("_element", nonPublicInstance)!;
        object root1 = elemField.GetValue(matcher1)!;
        object root2 = elemField.GetValue(matcher2)!;

        object alt1Left = root1.GetType().GetField("_elem1", nonPublicInstance)!.GetValue(root1)!;
        object alt2Left = root2.GetType().GetField("_elem1", nonPublicInstance)!.GetValue(root2)!;
        object alt1Right = root1.GetType().GetField("_elem2", nonPublicInstance)!.GetValue(root1)!;
        object alt2Right = root2.GetType().GetField("_elem2", nonPublicInstance)!.GetValue(root2)!;

        object leftRep1A = alt1Left.GetType().GetField("_elem1", nonPublicInstance)!.GetValue(alt1Left)!;
        object leftRep2A = alt2Left.GetType().GetField("_elem1", nonPublicInstance)!.GetValue(alt2Left)!;
        object leftRep1B = alt1Left.GetType().GetField("_elem2", nonPublicInstance)!.GetValue(alt1Left)!;
        object leftRep2B = alt2Left.GetType().GetField("_elem2", nonPublicInstance)!.GetValue(alt2Left)!;

        object rightRep1A = alt1Right.GetType().GetField("_elem1", nonPublicInstance)!.GetValue(alt1Right)!;
        object rightRep2A = alt2Right.GetType().GetField("_elem1", nonPublicInstance)!.GetValue(alt2Right)!;
        object rightRep1B = alt1Right.GetType().GetField("_elem2", nonPublicInstance)!.GetValue(alt1Right)!;
        object rightRep2B = alt2Right.GetType().GetField("_elem2", nonPublicInstance)!.GetValue(alt2Right)!;

        using (Assert.EnterMultipleScope())
        {
            Assert.That(root1, Is.Not.SameAs(root2));
            Assert.That(alt1Left, Is.Not.SameAs(alt2Left));
            Assert.That(alt1Right, Is.Not.SameAs(alt2Right));
            Assert.That(leftRep1A, Is.Not.SameAs(leftRep2A));
            Assert.That(leftRep1B, Is.Not.SameAs(leftRep2B));
            Assert.That(rightRep1A, Is.Not.SameAs(rightRep2A));
            Assert.That(rightRep1B, Is.Not.SameAs(rightRep2B));
            Assert.That((bool)matcher1.GetType().GetMethod("MatchFromBeginning")!.Invoke(matcher1, null)!, Is.True);
            Assert.That((bool)matcher2.GetType().GetMethod("MatchFromBeginning")!.Invoke(matcher2, null)!, Is.True);
            Assert.That(matcher1.ToString(), Is.EqualTo("aab"));
            Assert.That(matcher2.ToString(), Is.EqualTo("ccd"));
        }
    }

    [Test]
    public void SystemRegexTokenizerPatternHandlesEofWithoutNullReference()
    {
        Assembly assembly = typeof(ExpressionContext).Assembly;
        Type tokenizerType = assembly.GetType("Flee.Parsing.Tokenizer", throwOnError: true)!;
        Type patternType = assembly.GetType("Flee.Parsing.TokenPattern", throwOnError: true)!;
        Type patternKindType = patternType.GetNestedType("PatternType")!;

        object tokenizer = Activator.CreateInstance(tokenizerType, new System.IO.StringReader("a"))!;
        object regexpKind = Enum.Parse(patternKindType, "REGEXP");
        object pattern = Activator.CreateInstance(patternType, 1, "A", regexpKind, "(?=a)a")!;
        tokenizerType.GetMethod("AddPattern")!.Invoke(tokenizer, new object[] { pattern, false });

        MethodInfo nextMethod = tokenizerType.GetMethod("Next")!;
        object? first = nextMethod.Invoke(tokenizer, null);
        object? second = nextMethod.Invoke(tokenizer, null);

        Assert.That(first, Is.Not.Null);
        Assert.That(second, Is.Null);
    }

    [Test]
    public void TokenNfaDoesNotAddDuplicateTransitionsForCaseInvariantCharacters()
    {
        Assembly assembly = typeof(ExpressionContext).Assembly;
        Type stateType = assembly.GetType("Flee.Parsing.NFAState", throwOnError: true)!;
        MethodInfo addOut = stateType.GetMethod("AddOut", new[] { typeof(char), typeof(bool), stateType })!;
        FieldInfo outgoingField = stateType.GetField("Outgoing", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic)!;

        object digitState = Activator.CreateInstance(stateType)!;
        object target = Activator.CreateInstance(stateType)!;
        addOut.Invoke(digitState, new object[] { '0', true, target });
        var digitTransitions = (Array)outgoingField.GetValue(digitState)!;

        object nullTargetState = Activator.CreateInstance(stateType)!;
        object firstTarget = addOut.Invoke(nullTargetState, new object?[] { '0', true, null })!;
        object secondTarget = addOut.Invoke(nullTargetState, new object?[] { '0', true, null })!;

        object letterState = Activator.CreateInstance(stateType)!;
        addOut.Invoke(letterState, new object[] { 'a', true, target });
        var letterTransitions = (Array)outgoingField.GetValue(letterState)!;

        using (Assert.EnterMultipleScope())
        {
            Assert.That(digitTransitions.Length, Is.EqualTo(1));
            Assert.That(firstTarget, Is.Not.SameAs(secondTarget));
            Assert.That(letterTransitions.Length, Is.EqualTo(2));
        }
    }

    [Test]
    public void MatcherToStringRespectsNonZeroStartOffset()
    {
        Type regExpType = typeof(ExpressionContext).Assembly.GetType("Flee.Parsing.RegExp", throwOnError: true)!;
        MethodInfo matcherMethod = regExpType.GetMethod("Matcher", new[] { typeof(string) })!;

        object regex = Activator.CreateInstance(regExpType, "bc")!;
        object matcher = matcherMethod.Invoke(regex, new object[] { "abcd" })!;
        MethodInfo matchFrom = matcher.GetType().GetMethod("MatchFrom", new[] { typeof(int) })!;

        Assert.That((bool)matchFrom.Invoke(matcher, new object[] { 1 })!, Is.True);
        Assert.That(matcher.ToString(), Is.EqualTo("bc"));
    }
}
