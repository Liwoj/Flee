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
    private string? _myName;

    protected IDynamicExpression? MyExpression;

    protected ExpressionResultPair()
    {
    }

    public abstract void Recalculate();

    public void SetExpression(IDynamicExpression e)
    {
        MyExpression = e;
    }

    public void SetName(string name)
    {
        _myName = name;
    }

    public override string ToString()
    {
        return Name;
    }

    // Both temporary and compiled pairs receive a name before registration.
    public string Name => _myName!;

    public abstract Type ResultType { get; }
    public abstract object? ResultAsObject { get; set; }

    // The temporary head has no expression until FixTemporaryHead replaces it.
    public IDynamicExpression? Expression => MyExpression;
}

internal class GenericExpressionResultPair<T> : ExpressionResultPair
{
    public T? MyResult;

    public GenericExpressionResultPair()
    {
    }

    public override void Recalculate()
    {
        // FixTemporaryHead normally installs the expression before evaluation.
        // A reentrant Recalculate during Add can still reach the temporary head and throw here.
        MyResult = (T)MyExpression!.Evaluate();
    }

    public T? Result => MyResult;

    public override System.Type ResultType => typeof(T);

    public override object? ResultAsObject
    {
        get { return MyResult; }
        set { MyResult = (T?)value; }
    }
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
    private string? _myName;

    private object? _myResult;

    // Recalculate calls SetData before raising the event. The public Result signature
    // also carries null when the expression evaluates to null.
    internal NodeEventArgs()
    {
    }

    internal void SetData(string name, object? result)
    {
        _myName = name;
        _myResult = result;
    }

    /// <summary>Gets the name of the expression just evaluated.</summary>
    public string Name => _myName!;

    /// <summary>Gets its newly cached result.</summary>
    public object Result => _myResult;
}
