using System;
using System.Diagnostics;
using System.Globalization;
using Flee.PublicTypes;

namespace FormulaExamples;

public static class Timing
{
    public sealed record Sample(TimeSpan Setup, TimeSpan Compile, TimeSpan FirstCall,
        TimeSpan Repeated, TimeSpan WithUpdates, long FixedSum, long Sum);

    public static Sample Measure(int count)
    {
        if (count < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(count));
        }

        var timer = Stopwatch.StartNew();
        var context = new ExpressionContext();
        context.Options.ParseCulture = CultureInfo.InvariantCulture;
        context.Variables["units"] = 1;
        const string text = "units * 12L + 5L";
        var setup = timer.Elapsed;

        timer.Restart();
        var total = context.CompileGeneric<long>(text);
        var compile = timer.Elapsed;

        timer.Restart();
        _ = total.Evaluate();
        var firstCall = timer.Elapsed;

        long fixedSum = 0;
        timer.Restart();
        for (int i = 0; i < count; i++)
        {
            fixedSum = checked(fixedSum + total.Evaluate());
        }

        var repeated = timer.Elapsed;

        long sum = 0;
        timer.Restart();
        for (int i = 0; i < count; i++)
        {
            context.Variables["units"] = i + 1;
            sum = checked(sum + total.Evaluate());
        }
        return new Sample(setup, compile, firstCall, repeated, timer.Elapsed, fixedSum, sum);
    }
}
