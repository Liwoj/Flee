using System;
using System.IO;
using System.Reflection;
using Flee.PublicTypes;

namespace Flee.Test.ExpressionTests;

[TestFixture]
public class ReaderBufferTests
{
    [Test]
    public void Dispose_CloseReentersAndThrows_ExposesFinalStateOnlyOnce()
    {
        using var reader = new ProbeReader("a\nb" + new string('c', 1024));
        var buffer = new BufferProbe(reader);
        Assert.That(buffer.Read(3), Is.EqualTo("a\nb"));
        bool observed = false;
        reader.OnClose = () =>
        {
            reader.OnClose = null;
            AssertEmpty(buffer);
            Assert.That(buffer.Line, Is.EqualTo(2));
            Assert.That(buffer.Column, Is.EqualTo(2));
            buffer.Dispose();
            observed = true;

            throw new IOException();
        };

        buffer.Dispose();
        buffer.Dispose();

        Assert.That(observed, Is.True);
        Assert.That(reader.Closes, Is.EqualTo(1));
        AssertEmpty(buffer);
    }

    [Test]
    public void Peek_EmptyInput_ReleasesStorageBeforeClose()
    {
        using var reader = new ProbeReader("");
        var buffer = new BufferProbe(reader);
        reader.OnClose = () =>
        {
            Assert.That(buffer.Storage, Is.SameAs(Array.Empty<char>()));
            Assert.That(buffer.Peek(0), Is.EqualTo(-1));
            Assert.Throws<InvalidOperationException>(buffer.Dispose);
        };

        Assert.That(buffer.Peek(0), Is.EqualTo(-1));

        AssertEmpty(buffer);
        Assert.That(buffer.Read(0), Is.Null);
        Assert.That(reader.Closes, Is.EqualTo(1));
    }

    [Test]
    public void Read_PartialReadsAndEof_PreservesCoordinatesAndRetainedTextUntilConsumed()
    {
        using var reader = new ProbeReader("a\nb") { Chunk = 1 };
        var buffer = new BufferProbe(reader);

        Assert.That(buffer.Read(0), Is.Empty);
        Assert.That(reader.Closes, Is.EqualTo(1));
        Assert.That(buffer.Read(2), Is.EqualTo("a\n"));
        Assert.That(buffer.Peek(-2), Is.EqualTo((int)'a'));
        Assert.That(buffer.Substring(0, 3), Is.EqualTo("a\nb"));
        Assert.That(buffer.Substring(3, 0), Is.Empty);
        Assert.Throws<ArgumentOutOfRangeException>(() => buffer.Substring(-1, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => buffer.Substring(0, -1));
        Assert.Throws<ArgumentOutOfRangeException>(() => buffer.Substring(4, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => buffer.Substring(1, int.MaxValue));
        Assert.Throws<ArgumentOutOfRangeException>(() => buffer.Substring(2, 2));
        Assert.Throws<ArgumentOutOfRangeException>(() => buffer.Read(-1));
        Assert.That(buffer.Read(2), Is.EqualTo("b"));

        AssertEmpty(buffer);
        Assert.That(buffer.Line, Is.EqualTo(2));
        Assert.That(buffer.Column, Is.EqualTo(2));
    }

    [Test]
    public void Peek_ReadFailureAfterPrefix_DetachesAndPreservesUnreadText()
    {
        using var reader = new ProbeReader("ab");
        var buffer = new BufferProbe(reader);
        var failure = new IOException();
        reader.OnRead = () =>
        {
            if (buffer.Length > 0)
            {
                throw failure;
            }
        };

        AssertFailurePreservesUnreadText(buffer, failure);
        Assert.That(reader.Closes, Is.Zero);
    }

    [Test]
    public void Peek_CloseFailureAfterPrefix_DetachesAndPreservesUnreadText()
    {
        using var reader = new ProbeReader("ab");
        var buffer = new BufferProbe(reader);
        var failure = new IOException();
        reader.OnClose = () => throw failure;

        AssertFailurePreservesUnreadText(buffer, failure);
        Assert.That(reader.Closes, Is.EqualTo(1));
    }

    private static void AssertFailurePreservesUnreadText(BufferProbe buffer, IOException failure)
    {
        Assert.That(Assert.Throws<IOException>(() => buffer.Peek(0)), Is.SameAs(failure));

        Assert.That(buffer.Peek(2), Is.EqualTo(-1));
        Assert.That(buffer.Read(2), Is.EqualTo("ab"));
        buffer.Dispose();
        AssertEmpty(buffer);
    }

    [Test]
    public void Read_FailureWithoutText_ReleasesStorageAndResetsGuard()
    {
        using var reader = new ProbeReader("") { OnRead = () => throw new IOException() };
        var buffer = new BufferProbe(reader);

        Assert.Throws<IOException>(() => buffer.Read(1));

        AssertEmpty(buffer);
        buffer.Dispose();
        Assert.That(reader.Closes, Is.Zero);
    }

    [Test]
    public void Peek_ReaderCallbacks_AllowObservationAndRejectMutation()
    {
        using var reader = new ProbeReader("xy") { Chunk = 1 };
        var buffer = new BufferProbe(reader);
        int observations = 0;
        void Observe()
        {
            Assert.That(buffer.Peek(0), Is.EqualTo((int)'x'));
            Assert.That(buffer.Substring(0, 1), Is.EqualTo("x"));
            Assert.Throws<InvalidOperationException>(() => buffer.Read(1));
            Assert.Throws<InvalidOperationException>(buffer.Dispose);
            observations++;
        }

        reader.OnRead = () =>
        {
            if (buffer.Length > 0)
            {
                Observe();
                Assert.Throws<InvalidOperationException>(() => buffer.Peek(buffer.Length));
            }
        };
        reader.OnClose = () =>
        {
            Observe();
            Assert.That(buffer.Peek(2), Is.EqualTo(-1));
        };

        Assert.That(buffer.Read(2), Is.EqualTo("xy"));

        Assert.That(observations, Is.EqualTo(3));
        AssertEmpty(buffer);
    }

    [Test]
    public void Peek_Compaction_RetainsExactlySixteenConsumedCharacters()
    {
        string input = new string('a', 1009) + "b" + new string('c', 3000);
        using var reader = new ProbeReader(input);
        var buffer = new BufferProbe(reader);

        Assert.That(buffer.Read(1025), Is.EqualTo(input.Substring(0, 1025)));
        Assert.That(buffer.Peek(1023), Is.EqualTo((int)'c'));

        Assert.That(buffer.Position, Is.EqualTo(16));
        Assert.That(buffer.Peek(-16), Is.EqualTo((int)'b'));
        Assert.Throws<ArgumentOutOfRangeException>(() => buffer.Peek(-17));
        Assert.Throws<ArgumentOutOfRangeException>(() => buffer.Peek(int.MinValue));
        Assert.That(buffer.Column, Is.EqualTo(1026));
    }

    [Test]
    public void Read_ExactBlock_ClosesAndReleasesWithoutAnotherPeek()
    {
        string input = new string('a', 1024);
        using var reader = new ProbeReader(input);
        var buffer = new BufferProbe(reader);

        Assert.That(buffer.Read(1024), Is.EqualTo(input));

        Assert.That(reader.Closes, Is.EqualTo(1));
        AssertEmpty(buffer);
    }

    [TestCase(1022, 0)]
    [TestCase(1023, 1)]
    public void Peek_BlockBoundary_ProbesOneExtraCharacter(int offset, int closes)
    {
        using var reader = new ProbeReader(new string('a', 1024));
        var buffer = new BufferProbe(reader);

        Assert.That(buffer.Peek(offset), Is.EqualTo((int)'a'));

        Assert.That(reader.Closes, Is.EqualTo(closes));
    }

    [Test]
    public void Read_MaximumOffset_GrowsOnlyAsInputArrives()
    {
        string input = new string('a', 1100);
        using var reader = new ProbeReader(input) { Chunk = 1 };
        var buffer = new BufferProbe(reader);
        Assert.That(buffer.Read(1), Is.EqualTo("a"));

        Assert.That(buffer.Peek(int.MaxValue), Is.EqualTo(-1));
        Assert.That(buffer.Storage.Length, Is.EqualTo(4096));
        Assert.That(buffer.Read(int.MaxValue), Is.EqualTo(input.Substring(1)));
        AssertEmpty(buffer);

        using var large = new ProbeReader(new string('b', 70_000));
        var growing = new BufferProbe(large);
        Assert.That(growing.Read(int.MaxValue), Has.Length.EqualTo(70_000));
        AssertEmpty(growing);
    }

    [Test]
    public void SystemRE_AfterFinalMatch_RepeatedlyReportsNoMatch()
    {
        using var reader = new ProbeReader("a");
        var buffer = new BufferProbe(reader);
        Type type = BufferProbe.ParsingType("SystemRE");
        object regex = Activator.CreateInstance(type, "(?=a)a", false) ?? throw new InvalidOperationException();
        MethodInfo match = type.GetMethod("Match") ?? throw new MissingMethodException();
        object[] args = [buffer.Instance];

        Assert.That(match.Invoke(regex, args), Is.EqualTo(1));
        Assert.That(buffer.Read(1), Is.EqualTo("a"));

        Assert.That(match.Invoke(regex, args), Is.Zero);
        Assert.That(match.Invoke(regex, args), Is.Zero);
    }

    private static void AssertEmpty(BufferProbe buffer)
    {
        Assert.That(buffer.Position, Is.Zero);
        Assert.That(buffer.Length, Is.Zero);
        Assert.That(buffer.Storage, Is.SameAs(Array.Empty<char>()));
        Assert.That(buffer.Peek(0), Is.EqualTo(-1));
        Assert.That(buffer.Read(1), Is.Null);
        Assert.That(buffer.Instance.ToString(), Is.Empty);
        Assert.That(buffer.Substring(0, 0), Is.Empty);
        Assert.Throws<ArgumentOutOfRangeException>(() => buffer.Peek(-1));
    }

    private sealed class ProbeReader : StringReader
    {
        public ProbeReader(string input)
            : base(input)
        {
        }

        public int Chunk { get; set; } = int.MaxValue;
        public Action? OnRead { get; set; }
        public Action? OnClose { get; set; }
        public int Closes { get; private set; }

        public override int Read(char[] buffer, int index, int count)
        {
            OnRead?.Invoke();

            return base.Read(buffer, index, Math.Min(count, Chunk));
        }

        public override void Close()
        {
            Closes++;
            OnClose?.Invoke();
            base.Close();
        }
    }

    // Bind delegates so reader exceptions reach assertions without reflection wrappers.
    private sealed class BufferProbe
    {
        private static readonly Type s_type = ParsingType("ReaderBuffer");

        public BufferProbe(TextReader reader)
        {
            Instance = Activator.CreateInstance(s_type, reader) ?? throw new InvalidOperationException();
            Peek = Bind<Func<int, int>>("Peek");
            Read = Bind<Func<int, string?>>("Read");
            Substring = Bind<Func<int, int, string>>("Substring");
            Dispose = Bind<Action>("Dispose");
        }

        public object Instance { get; }
        public Func<int, int> Peek { get; }
        public Func<int, string?> Read { get; }
        public Func<int, int, string> Substring { get; }
        public Action Dispose { get; }
        public int Position => Bind<Func<int>>("get_Position")();
        public int Length => Bind<Func<int>>("get_Length")();
        public int Line => Bind<Func<int>>("get_LineNumber")();
        public int Column => Bind<Func<int>>("get_ColumnNumber")();
        public char[] Storage => s_type.GetField("_buffer", BindingFlags.Instance | BindingFlags.NonPublic)
            ?.GetValue(Instance) as char[] ?? throw new MissingFieldException();

        public static Type ParsingType(string name) =>
            typeof(ExpressionContext).Assembly.GetType("Flee.Parsing." + name) ?? throw new TypeLoadException(name);

        private T Bind<T>(string name) where T : Delegate =>
            (T)Delegate.CreateDelegate(typeof(T), Instance, name);
    }
}
