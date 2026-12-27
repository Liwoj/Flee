namespace Flee.Parsing;

internal abstract class CustomTokenPattern : TokenPattern
{
    protected CustomTokenPattern(
        int id,
        string name,
        PatternType type,
        string pattern)
        : base(
            id,
            name,
            type,
            pattern)
    {
    }

    public void Initialize(
        int id,
        string name,
        PatternType type,
        string pattern,
        ExpressionTokenizerOptions options)
    {
        ComputeToken(
            id,
            name,
            type,
            pattern,
            options);
    }

    protected abstract void ComputeToken(
        int id,
        string name,
        PatternType type,
        string pattern,
        ExpressionTokenizerOptions options);
}

internal class RealPattern : CustomTokenPattern
{
    public RealPattern(
        int id,
        string name,
        PatternType type,
        string pattern)
        : base(
            id,
            name,
            type,
            pattern)
    {
    }

    protected override void ComputeToken(
        int id,
        string name,
        PatternType type,
        string pattern,
        ExpressionTokenizerOptions options)
    {
        char digitsBeforePattern = (options.RequireDigitsBeforeDecimalPoint ? '+' : '*');

        pattern = string.Format(pattern, digitsBeforePattern, options.DecimalSeparator);

        SetData(
            id,
            name,
            type,
            pattern);
    }
}

internal class ArgumentSeparatorPattern : CustomTokenPattern
{
    public ArgumentSeparatorPattern(
        int id,
        string name,
        PatternType type,
        string pattern)
        : base(
            id,
            name,
            type,
            pattern)
    {
    }

    protected override void ComputeToken(
        int id,
        string name,
        PatternType type,
        string pattern,
        ExpressionTokenizerOptions options)
    {
        SetData(
            id,
            name,
            type,
            options.FunctionArgumentSeparator.ToString());
    }
}
