// Original Flee notice from Lib/ExpressionElements/MemberElements/Indexer.vb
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

using System.Reflection;
using System.Reflection.Emit;
using Flee.ExpressionElements.Base;
using Flee.InternalTypes;
using Flee.PublicTypes;
using Flee.Resources;

namespace Flee.ExpressionElements.MemberElements;

/// <summary>Represents access to an array element or an indexer.</summary>
internal class IndexerElement : MemberElement
{
    // ResolveInternal sets the array index or bound indexer call before validation and emission.
    private ExpressionElement _myIndexerElement = null!;

    private readonly ArgumentList _myIndexerElements;

    public IndexerElement(ArgumentList indexer)
    {
        _myIndexerElements = indexer;
    }

    protected override void ResolveInternal()
    {
        if (MyPrevious == null)
        {
            base.ThrowCompileException(
                CompileErrorResourceKeys.TypeNotArrayAndHasNoIndexerOfType,
                CompileExceptionReason.TypeMismatch,
                MyImport?.Name ?? string.Empty,
                _myIndexerElements);
        }

        // Are we are indexing on an array?
        Type target = Receiver.TargetType;

        // Yes, so setup for an array index
        if (target.IsArray == true)
        {
            SetupArrayIndexer();
            return;
        }

        // Not an array, so try to find an indexer on the type
        if (FindIndexer(target) == false)
        {
            base.ThrowCompileException(
                CompileErrorResourceKeys.TypeNotArrayAndHasNoIndexerOfType,
                CompileExceptionReason.TypeMismatch,
                target.Name,
                _myIndexerElements);
        }
    }

    private void SetupArrayIndexer()
    {
        _myIndexerElement = _myIndexerElements[0];

        Type target = Receiver.TargetType;
        if (_myIndexerElements.Count > 1 || target.GetArrayRank() > 1 ||
            target != target.GetElementType()!.MakeArrayType())
        {
            base.ThrowCompileException(
                CompileErrorResourceKeys.MultiArrayIndexNotSupported,
                CompileExceptionReason.TypeMismatch);
        }
        else if (ImplicitConverter.EmitImplicitConvert(_myIndexerElement.ResultType, typeof(int), null) == false)
        {
            base.ThrowCompileException(
                CompileErrorResourceKeys.ArrayIndexersMustBeOfType,
                CompileExceptionReason.TypeMismatch,
                typeof(int).Name);
        }
    }

    private bool FindIndexer(Type targetType)
    {
        // Get the default members (including base interfaces for interface target types)
        var methods = new List<MethodInfo>();
        AddDefaultIndexerGetters(targetType, methods);

        if (targetType.IsInterface)
        {
            foreach (Type baseInterface in targetType.GetInterfaces())
            {
                AddDefaultIndexerGetters(baseInterface, methods);
            }

            if (methods.Count > 1)
            {
                var filtered = new List<MethodInfo>(methods.Count);
                foreach (MethodInfo candidate in methods)
                {
                    bool hidden = false;
                    foreach (MethodInfo other in methods)
                    {
                        if (IsHiddenByInterfaceMember(candidate, other))
                        {
                            hidden = true;
                            break;
                        }
                    }

                    if (!hidden)
                    {
                        filtered.Add(candidate);
                    }
                }

                methods = filtered;
            }
        }

        if (methods.Count == 0)
        {
            return false;
        }

        var func = new FunctionCallElement("Indexer", methods.ToArray(), _myIndexerElements);
        func.Resolve(MyServices);
        _myIndexerElement = func;

        return true;
    }

    private static void AddDefaultIndexerGetters(Type targetType, List<MethodInfo> methods)
    {
        MemberInfo[] members = targetType.GetDefaultMembers();

        foreach (MemberInfo mi in members)
        {
            if (mi is PropertyInfo pi)
            {
                MethodInfo? getter = pi.GetGetMethod(true);
                if (getter != null && !methods.Contains(getter))
                {
                    methods.Add(getter);
                }
            }
        }
    }

    public override void Emit(FleeILGenerator ilg, IServiceProvider services)
    {
        base.Emit(ilg, services);

        if (IsArray == true)
        {
            EmitArrayLoad(ilg, services);
        }
        else
        {
            EmitIndexer(ilg, services);
        }
    }

    private void EmitArrayLoad(FleeILGenerator ilg, IServiceProvider services)
    {
        _myIndexerElement.Emit(ilg, services);
        ImplicitConverter.EmitImplicitConvert(_myIndexerElement.ResultType, typeof(int), ilg);

        Type elementType = ResultType;

        if (elementType.IsValueType == false)
        {
            // Simple reference load
            ilg.Emit(OpCodes.Ldelem_Ref);
        }
        else
        {
            EmitValueTypeArrayLoad(ilg, elementType);
        }
    }

    private void EmitValueTypeArrayLoad(FleeILGenerator ilg, Type elementType)
    {
        if (NextRequiresAddress == true)
        {
            ilg.Emit(OpCodes.Ldelema, elementType);
        }
        else
        {
            Utility.EmitArrayLoad(ilg, elementType);
        }
    }

    private void EmitIndexer(FleeILGenerator ilg, IServiceProvider services)
    {
        var func = (FunctionCallElement)_myIndexerElement;
        func.EmitFunctionCall(NextRequiresAddress, ilg, services);
    }

    private Type? ArrayType
    {
        get
        {
            if (IsArray == true)
            {
                return Receiver.TargetType;
            }
            else
            {
                return null;
            }
        }
    }

    // ResolveInternal rejects an indexer without a receiver.
    private MemberElement Receiver => MyPrevious!;

    private bool IsArray => Receiver.TargetType.IsArray;

    protected override bool RequiresAddress => IsArray == false;

    public override System.Type ResultType
    {
        get
        {
            if (IsArray == true)
            {
                return ArrayType!.GetElementType()!;
            }
            else
            {
                return _myIndexerElement.ResultType;
            }
        }
    }

    protected override bool IsPublic
    {
        get
        {
            if (IsArray == true)
            {
                return true;
            }
            else
            {
                return IsElementPublic((MemberElement)_myIndexerElement);
            }
        }
    }

    public override bool IsStatic => false;
    public override bool IsExtensionMethod => false;
}
