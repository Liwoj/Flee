using NUnit.Framework;

namespace Flee.Documentation.Tests;

public class ExampleValueTests
{
    [TestCase(typeof(decimal))]
    [TestCase(typeof(double))]
    [TestCase(typeof(float))]
    public void GroupSeparatorsAreInvalid(Type type) =>
        Assert.Throws<FormatException>(() => Examples.Parse("1,5", type));

    [TestCase("1.00000000000000000000000000001")]
    [TestCase("79228162514264337593543950335.1")]
    [TestCase("0.12345678901234567890123456789")]
    public void DecimalMustBeExact(string value) =>
        Assert.Throws<FormatException>(() => Examples.Parse(value, typeof(decimal)));

    [Test]
    public void DecimalKeepsSignificantDigitsAndAllowsTrailingZeros()
    {
        Assert.That(Examples.Parse("0.00000000000000000000000000010", typeof(decimal)),
            Is.EqualTo(0.0000000000000000000000000001m));
        Assert.That(Examples.Parse("-00012.500", typeof(decimal)), Is.EqualTo(-12.5m));
    }
}
