// Original Flee notice from Lib/CalcEngine/InternalTypes/Miscellaneous.vb
// This library is free software; you can redistribute it and/or
// modify it under the terms of the GNU Lesser General Public License
// as published by the Free Software Foundation; either version 2.1
// of the License, or (at your option) any later version.
//
// This library is distributed in the hope that it will be useful,
// but WITHOUT ANY WARRANTY; without even the implied warranty of
// MERCHANTABILITY or FITNESS FOR A PARTICULAR PURPOSE.  See the GNU
// Lesser General Public License for more details.
//
// You should have received a copy of the GNU Lesser General Public
// License along with this library; if not, write to the Free
// Software Foundation, Inc., 59 Temple Place, Suite 330, Boston,
// MA 02111-1307, USA.
//
// Flee - Fast Lightweight Expression Evaluator
// Copyright © 2007 Eugene Ciloci

// C# port in mparlak/Flee (2017-04-10). See NOTICE.md for changes in this fork.

using Flee.PublicTypes;

namespace Flee.CalcEngine.InternalTypes;

internal class PairEqualityComparer : EqualityComparer<ExpressionResultPair>
{
    public override bool Equals(ExpressionResultPair? x, ExpressionResultPair? y)
    {
        // The dependency graph compares only non-null dictionary keys.
        return string.Equals(x!.Name, y!.Name, StringComparison.OrdinalIgnoreCase);
    }

    public override int GetHashCode(ExpressionResultPair obj)
    {
        return StringComparer.OrdinalIgnoreCase.GetHashCode(obj.Name);
    }
}

internal abstract class ExpressionResultPair
{
    private string? _name;

    protected IDynamicExpression? CompiledExpression;

    protected ExpressionResultPair()
    {
    }

    public abstract void Recalculate();

    public void SetExpression(IDynamicExpression e)
    {
        CompiledExpression = e;
    }

    public void SetName(string name)
    {
        _name = name;
    }

    public override string ToString()
    {
        return Name;
    }

    // Both temporary and compiled pairs receive a name before registration.
    public string Name => _name!;

    public abstract Type ResultType { get; }
    public abstract object? ResultAsObject { get; }

    // The temporary head has no expression until FixTemporaryHead replaces it.
    public IDynamicExpression? Expression => CompiledExpression;
}

internal class GenericExpressionResultPair<T> : ExpressionResultPair
{
    private T? _result;

    public GenericExpressionResultPair()
    {
    }

    public override void Recalculate()
    {
        // FixTemporaryHead normally installs the expression before evaluation.
        // A reentrant Recalculate during Add can still reach the temporary head and throw here.
        _result = (T)CompiledExpression!.Evaluate();
    }

    public T? Result => _result;

    public override System.Type ResultType => typeof(T);

    public override object? ResultAsObject => _result;
}

internal class BatchLoadInfo
{
    public string Name;
    public string ExpressionText;

    public ExpressionContext Context;

    public BatchLoadInfo(string name, string text, ExpressionContext context)
    {
        Name = name;
        ExpressionText = text;
        Context = context;
    }
}

/// <summary>Reports the result of one expression during recalculation.</summary>
/// <remarks>
/// The engine reuses this instance during a recalculation. Copy the name and result in the handler
/// if you need them later.
/// </remarks>
public sealed class NodeEventArgs : EventArgs
{
    private string? _name;

    private object? _result;

    // Recalculate calls SetData before raising the event. The public Result signature
    // also carries null when the expression evaluates to null.
    internal NodeEventArgs()
    {
    }

    internal void SetData(string name, object? result)
    {
        _name = name;
        _result = result;
    }

    /// <summary>Gets the name of the expression just evaluated.</summary>
    public string Name => _name!;

    /// <summary>Gets its newly cached result.</summary>
    public object Result => _result;
}
