using System;
using System.IO;
using Flee.PublicTypes;

namespace Flee.Test.ExpressionTests;

[TestFixture]
public class LookAheadReaderTests
{
    [TestCase("")]
    [TestCase("x")]
    [TestCase("ab")]
    public void ReadReturnsEachPeekedCharacterOnce(string input)
    {
        using TextReader reader = CreateReader(input);
        foreach (char expected in input)
        {
            Assert.That(reader.Peek(), Is.EqualTo((int)expected));
            Assert.That(reader.Peek(), Is.EqualTo((int)expected));
            Assert.That(reader.Read(), Is.EqualTo((int)expected));
        }

        Assert.That(reader.Peek(), Is.EqualTo(-1));
        Assert.That(reader.Read(), Is.EqualTo(-1));
        Assert.That(reader.Read(), Is.EqualTo(-1));
    }

    [Test]
    public void SingleAndBlockReadsShareTheSamePosition()
    {
        using TextReader reader = CreateReader("abcd");
        char[] block = new char[2];
        Assert.That(reader.Read(), Is.EqualTo((int)'a'));
        Assert.That(reader.Read(block, 0, block.Length), Is.EqualTo(2));
        Assert.That(new string(block), Is.EqualTo("bc"));
        Assert.That(reader.Read(), Is.EqualTo((int)'d'));
        Assert.That(reader.Read(), Is.EqualTo(-1));
    }

    [Test]
    public void ReadPreservesCharactersAcrossBufferRefill()
    {
        const int blockSize = 4096;
        using TextReader reader = CreateReader(new string('x', blockSize - 1) + "ab");
        char[] prefix = new char[blockSize - 1];
        Assert.That(reader.Read(prefix, 0, prefix.Length), Is.EqualTo(prefix.Length));
        Assert.That(reader.Read(), Is.EqualTo((int)'a'));
        Assert.That(reader.Read(), Is.EqualTo((int)'b'));
        Assert.That(reader.Read(), Is.EqualTo(-1));
    }

    private static TextReader CreateReader(string input)
    {
        Type type = typeof(ExpressionContext).Assembly.GetType("Flee.Parsing.LookAheadReader", throwOnError: true)!;
        return (TextReader)Activator.CreateInstance(type, new StringReader(input))!;
    }
}
