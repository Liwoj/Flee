// Original Flee notice from Lib/ExpressionElements/Base/Binary.vb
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

using System.Collections;
using System.Diagnostics;
using System.Reflection;
using System.Reflection.Emit;
using Flee.InternalTypes;
using Flee.PublicTypes;
using Flee.Resources;

namespace Flee.ExpressionElements.Base;

/// <summary>Provides the base for expressions with two operands.</summary>
internal abstract class BinaryExpressionElement : ExpressionElement
{
    // Configure or CompareElement.Initialize supplies both operands before validation or emission.
    protected ExpressionElement MyLeftChild = null!;
    protected ExpressionElement MyRightChild = null!;
    private Type? _myResultType;

    protected BinaryExpressionElement()
    {
    }

    /// <summary>
    /// Converts a list of binary elements into a binary tree
    /// </summary>
    public static BinaryExpressionElement CreateElement<TElement>(IList childValues)
        where TElement : BinaryExpressionElement, new()
    {
        // The analyzer supplies alternating expression nodes and operator tokens, including a node for null.
        object Child(int index) => childValues[index]!;

        var firstElement = new TElement();
        firstElement.Configure((ExpressionElement)Child(0), (ExpressionElement)Child(2), Child(1));

        BinaryExpressionElement lastElement = firstElement;

        for (int i = 3; i <= childValues.Count - 1; i += 2)
        {
            var element = new TElement();
            element.Configure(lastElement, (ExpressionElement)Child(i + 1), Child(i));
            lastElement = element;
        }

        return lastElement;
    }

    protected abstract void GetOperation(object operation);

    protected void ValidateInternal(object op)
    {
        _myResultType = GetResultType(MyLeftChild.ResultType, MyRightChild.ResultType);

        if (_myResultType == null)
        {
            ThrowOperandTypeMismatch(op, MyLeftChild.ResultType, MyRightChild.ResultType);
        }
    }

    protected MethodInfo? GetOverloadedBinaryOperator(string? name, object operation)
    {
        Type leftType = MyLeftChild.ResultType;
        Type rightType = MyRightChild.ResultType;
        var binder = new BinaryOperatorBinder(leftType, rightType);

        // If both arguments are of the same type, pick either as the owner type
        if (object.ReferenceEquals(leftType, rightType))
        {
            return Utility.GetOverloadedOperator(
                name,
                leftType,
                binder,
                leftType,
                rightType);
        }

        // Get the operator for both types
        var leftMethod = default(MethodInfo);
        var rightMethod = default(MethodInfo);
        leftMethod = Utility.GetOverloadedOperator(
            name,
            leftType,
            binder,
            leftType,
            rightType);
        rightMethod = Utility.GetOverloadedOperator(
            name,
            rightType,
            binder,
            leftType,
            rightType);

        // Pick the right one
        if (leftMethod == null & rightMethod == null)
        {
            // No operator defined for either
            return null;
        }
        else if (leftMethod == null)
        {
            return rightMethod;
        }
        else if (rightMethod == null)
        {
            return leftMethod;
        }
        else if (object.ReferenceEquals(leftMethod, rightMethod))
        {
            // same operator for both (most likely defined in a common base class)
            return leftMethod;
        }
        else
        {
            // Ambiguous call
            base.ThrowAmbiguousCallException(leftType, rightType, operation);
            return null;
        }
    }

    protected void EmitOverloadedOperatorCall(MethodInfo method, FleeILGenerator ilg, IServiceProvider services)
    {
        ParameterInfo[] @params = method.GetParameters();
        ParameterInfo pLeft = @params[0];
        ParameterInfo pRight = @params[1];

        EmitChildWithConvert(
            MyLeftChild,
            pLeft.ParameterType,
            ilg,
            services);
        EmitChildWithConvert(
            MyRightChild,
            pRight.ParameterType,
            ilg,
            services);
        ilg.Emit(OpCodes.Call, method);
    }

    protected void ThrowOperandTypeMismatch(object operation, Type leftType, Type rightType)
    {
        base.ThrowCompileException(
            CompileErrorResourceKeys.OperationNotDefinedForTypes,
            CompileExceptionReason.TypeMismatch,
            operation,
            leftType.Name,
            rightType.Name);
    }

    protected abstract Type? GetResultType(Type leftType, Type rightType);

    protected static void EmitChildWithConvert(
        ExpressionElement child,
        Type resultType,
        FleeILGenerator ilg,
        IServiceProvider services)
    {
        child.Emit(ilg, services);
        bool converted = ImplicitConverter.EmitImplicitConvert(child.ResultType, resultType, ilg);
        Debug.Assert(converted, "convert failed");
    }

    protected bool AreBothChildrenOfType(Type target)
    {
        return IsChildOfType(MyLeftChild, target) & IsChildOfType(MyRightChild, target);
    }

    protected bool IsEitherChildOfType(Type target)
    {
        return IsChildOfType(MyLeftChild, target) || IsChildOfType(MyRightChild, target);
    }

    protected static bool IsChildOfType(ExpressionElement child, Type t)
    {
        return object.ReferenceEquals(child.ResultType, t);
    }

    /// <summary>
    /// Set the left and right operands, get the operation, and get the result type
    /// </summary>
    /// <param name="leftChild"></param>
    /// <param name="rightChild"></param>
    /// <param name="op"></param>
    private void Configure(ExpressionElement leftChild, ExpressionElement rightChild, object op)
    {
        MyLeftChild = leftChild;
        MyRightChild = rightChild;
        GetOperation(op);

        ValidateInternal(op);
    }

    public sealed override System.Type ResultType => _myResultType!;
}
