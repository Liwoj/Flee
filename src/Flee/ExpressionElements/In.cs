// Original Flee notice from Lib/ExpressionElements/In.vb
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
using System.Reflection;
using System.Reflection.Emit;
using Flee.ExpressionElements.Base;
using Flee.InternalTypes;
using Flee.PublicTypes;
using Flee.Resources;

namespace Flee.ExpressionElements;

internal class InElement : ExpressionElement
{
    // Element we will search for
    private readonly ExpressionElement MyOperand;

    // Elements we will compare against
    private readonly List<ExpressionElement>? MyArguments;

    // Collection to look in
    private readonly ExpressionElement? MyTargetCollectionElement;
    private readonly MethodInfo? _containsMethod;

    // Initialize for searching a list of values
    public InElement(ExpressionElement operand, IList listElements)
    {
        MyOperand = operand;

        var arr = new ExpressionElement[listElements.Count];
        listElements.CopyTo(arr, 0);

        MyArguments = new List<ExpressionElement>(arr);
        ResolveForListSearch(MyArguments);
    }

    // Initialize for searching a collection
    public InElement(ExpressionElement operand, ExpressionElement targetCollection)
    {
        MyOperand = operand;
        MyTargetCollectionElement = targetCollection;
        _containsMethod = FindContainsMethod(targetCollection.ResultType);
        if (_containsMethod == null)
        {
            base.ThrowCompileException(
                CompileErrorResourceKeys.SearchArgIsNotKnownCollectionType,
                CompileExceptionReason.TypeMismatch,
                targetCollection.ResultType.Name);
            return;
        }

        Type parameterType = _containsMethod.GetParameters()[0].ParameterType;
        if (!ImplicitConverter.EmitImplicitConvert(operand.ResultType, parameterType, null))
        {
            base.ThrowCompileException(
                CompileErrorResourceKeys.OperandNotConvertibleToCollectionType,
                CompileExceptionReason.TypeMismatch,
                operand.ResultType.Name,
                parameterType.Name);
        }
    }

    private void ResolveForListSearch(List<ExpressionElement> arguments)
    {
        var ce = new CompareElement();

        // Validate that our operand is comparable to all elements in the list
        foreach (ExpressionElement argumentElement in arguments)
        {
            ce.Initialize(MyOperand, argumentElement, LogicalCompareOperation.Equal);
            ce.Validate();

            if (ce.ResultType != typeof(bool))
            {
                base.ThrowCompileException(
                    CompileErrorResourceKeys.CannotConvertType,
                    CompileExceptionReason.TypeMismatch,
                    ce.ResultType.Name,
                    typeof(bool).Name);
            }
        }
    }

    private static MethodInfo? FindContainsMethod(Type target)
    {
        // GetInterfaces omits the declared type itself. A dictionary also implements
        // ICollection<KeyValuePair<TKey, TValue>>, but IN always searches its keys.
        Type? collection = null;
        foreach (Type candidate in target.GetInterfaces().Prepend(target))
        {
            if (!candidate.IsGenericType)
            {
                continue;
            }

            Type definition = candidate.GetGenericTypeDefinition();
            if (definition == typeof(IDictionary<,>))
            {
                return candidate.GetMethod("ContainsKey");
            }

            if (definition == typeof(ICollection<>))
            {
                collection ??= candidate;
            }
        }

        if (collection != null)
        {
            return collection.GetMethod("Contains");
        }

        if (typeof(IDictionary).IsAssignableFrom(target))
        {
            return typeof(IDictionary).GetMethod(nameof(IDictionary.Contains));
        }

        if (typeof(IList).IsAssignableFrom(target))
        {
            return typeof(IList).GetMethod(nameof(IList.Contains));
        }

        return null;
    }

    public override void Emit(FleeILGenerator ilg, IServiceProvider services)
    {
        // Only the collection constructor binds Contains. The list constructor always supplies arguments.
        if (_containsMethod != null)
        {
            EmitCollectionIn(ilg, services, _containsMethod, MyTargetCollectionElement!);
        }
        else
        {
            // Do the real emit
            EmitListIn(ilg, services, MyArguments!);
        }
    }

    private void EmitCollectionIn(
        FleeILGenerator ilg,
        IServiceProvider services,
        MethodInfo containsMethod,
        ExpressionElement targetCollection)
    {
        targetCollection.Emit(ilg, services);
        if (targetCollection.ResultType.IsValueType)
        {
            ilg.Emit(OpCodes.Box, targetCollection.ResultType);
        }

        MyOperand.Emit(ilg, services);
        ImplicitConverter.EmitImplicitConvert(
            MyOperand.ResultType,
            containsMethod.GetParameters()[0].ParameterType,
            ilg);
        ilg.Emit(OpCodes.Callvirt, containsMethod);
    }

    private void EmitListIn(FleeILGenerator ilg, IServiceProvider services, List<ExpressionElement> arguments)
    {
        var ce = new CompareElement();
        Label endLabel = ilg.DefineLabel();
        Label trueTerminal = ilg.DefineLabel();

        // Cache the operand since we will be comparing against it a lot
        LocalBuilder lb = ilg.DeclareLocal(MyOperand.ResultType);
        int targetIndex = lb.LocalIndex;

        MyOperand.Emit(ilg, services);
        Utility.EmitStoreLocal(ilg, targetIndex);

        // Wrap our operand in a local shim
        var targetShim = new LocalBasedElement(MyOperand, targetIndex);

        // Emit the compares
        foreach (ExpressionElement argumentElement in arguments)
        {
            ce.Initialize(targetShim, argumentElement, LogicalCompareOperation.Equal);
            ce.Emit(ilg, services);

            EmitBranchToTrueTerminal(ilg, trueTerminal);
        }

        ilg.Emit(OpCodes.Ldc_I4_0);
        ilg.Emit(OpCodes.Br_S, endLabel);

        ilg.MarkLabel(trueTerminal);

        ilg.Emit(OpCodes.Ldc_I4_1);

        ilg.MarkLabel(endLabel);
    }

    private static void EmitBranchToTrueTerminal(FleeILGenerator ilg, Label trueTerminal)
    {
        ilg.EmitBranchTrue(trueTerminal);
    }

    public override System.Type ResultType => typeof(bool);
}
