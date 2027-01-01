// Original Flee notice from Lib/InternalTypes/VariableTypes.vb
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

namespace Flee.InternalTypes;

internal interface IVariable
{
    IVariable Clone();
    Type VariableType { get; }
    object? ValueAsObject { get; set; }
    object? GetEvaluatedValue();
}

internal interface IGenericVariable<T>
{
    T? GetValue();
}

internal class DynamicExpressionVariable<T> : IVariable, IGenericVariable<T>
{
    private IDynamicExpression? _expression;

    // VariableCollection assigns ValueAsObject before publishing the wrapper. Clones copy that binding.
    private IDynamicExpression Expression => _expression!;

    public IVariable Clone()
    {
        var copy = new DynamicExpressionVariable<T>();
        copy._expression = _expression;
        return copy;
    }

    public T? GetValue()
    {
        return (T)Expression.Evaluate();
    }

    public object? GetEvaluatedValue()
    {
        return GetValue();
    }

    public object? ValueAsObject
    {
        get { return Expression; }
        set
        {
            if (value == null)
            {
                throw new ArgumentNullException(nameof(value));
            }

            var expr = value as IDynamicExpression;
            if (expr == null)
            {
                VariableCollection.ValidateSetValueType(typeof(IDynamicExpression), value);
            }

            // For a non-null value, ValidateSetValueType throws for incompatible values.
            Type? resultType = expr is ICompiledExpression compiled
                ? compiled.CompiledResultType
                : expr!.Context.Options.ResultType;
            VariableCollection.ValidateValueType(typeof(T), resultType);
            _expression = expr;
        }
    }

    public System.Type VariableType => typeof(T);
}

internal class GenericExpressionVariable<T> : IVariable, IGenericVariable<T>
{
    private IGenericExpression<T>? _expression;

    // VariableCollection assigns ValueAsObject before publishing the wrapper. Clones copy that binding.
    private IGenericExpression<T> Expression => _expression!;

    public IVariable Clone()
    {
        var copy = new GenericExpressionVariable<T>();
        copy._expression = _expression;
        return copy;
    }

    public T? GetValue()
    {
        return Expression.Evaluate();
    }

    public object? GetEvaluatedValue()
    {
        return GetValue();
    }

    public object? ValueAsObject
    {
        get { return Expression; }
        set
        {
            if (value == null)
            {
                throw new ArgumentNullException(nameof(value));
            }

            VariableCollection.ValidateSetValueType(typeof(IGenericExpression<T>), value);
            _expression = (IGenericExpression<T>)value;
        }
    }

    public System.Type VariableType => typeof(T);
}

internal class GenericVariable<T> : IVariable, IGenericVariable<T>
{
    public T? Value;

    public IVariable Clone()
    {
        var copy = new GenericVariable<T> { Value = Value };
        return copy;
    }

    public T? GetValue()
    {
        return Value;
    }

    public object? GetEvaluatedValue()
    {
        return Value;
    }

    public System.Type VariableType => typeof(T);

    public object? ValueAsObject
    {
        get { return Value; }
        set
        {
            if (value == null)
            {
                Value = default(T);
            }
            else
            {
                VariableCollection.ValidateSetValueType(typeof(T), value);
                Value = (T)value;
            }
        }
    }
}
