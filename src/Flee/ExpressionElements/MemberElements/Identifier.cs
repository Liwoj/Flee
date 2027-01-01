// Original Flee notice from Lib/ExpressionElements/MemberElements/Identifier.vb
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

using System.ComponentModel;
using System.Reflection;
using System.Reflection.Emit;
using Flee.CalcEngine.PublicTypes;
using Flee.ExpressionElements.Base;
using Flee.ExpressionElements.Base.Literals;
using Flee.ExpressionElements.Literals;
using Flee.ExpressionElements.Literals.Integral;
using Flee.ExpressionElements.Literals.Real;
using Flee.InternalTypes;
using Flee.PublicTypes;
using Flee.Resources;

namespace Flee.ExpressionElements.MemberElements;

/// <summary>Represents an identifier in an expression.</summary>
internal class IdentifierElement : NamedMemberElement
{
    private FieldInfo? _field;
    private PropertyInfo? _property;
    private PropertyDescriptor? _propertyDescriptor;
    private Type? _variableType;
    private Type? _calcEngineReferenceType;

    public IdentifierElement(string name)
        : base(name)
    {
    }

    protected override void ResolveInternal()
    {
        // Try to bind to a field or property
        if (ResolveFieldProperty(Previous) == true)
        {
            AddReferencedVariable(Previous);
            return;
        }

        // Variables and CalculationEngine atoms are only usable as unqualified first elements
        if (Previous == null && Import == null)
        {
            // Try to find a variable with our name
            _variableType = Context.Variables.GetVariableTypeInternal(MemberName);

            if (_variableType != null)
            {
                AddReferencedVariable(Previous);
                return;
            }

            CalculationEngine ce = Context.CalculationEngine;

            if (ce != null && ce.HasTail(MemberName))
            {
                ce.AddDependency(MemberName, Context.CalcEngineExpressionName);
                _calcEngineReferenceType = ce.ResolveTailType(MemberName);
                return;
            }
        }

        if (Previous == null)
        {
            base.ThrowCompileException(
                CompileErrorResourceKeys.NoIdentifierWithName,
                CompileExceptionReason.UndefinedName,
                MemberName);
        }
        else
        {
            base.ThrowCompileException(
                CompileErrorResourceKeys.NoIdentifierWithNameOnType,
                CompileExceptionReason.UndefinedName,
                MemberName,
                Previous.TargetType.Name);
        }
    }

    private bool ResolveFieldProperty(MemberElement? previous)
    {
        MemberInfo[] members = GetMembers(MemberTypes.Field | MemberTypes.Property);

        // Keep only accessible non-indexed members (indexers are bound via IndexerElement)
        members = GetAccessibleMembers(members);
        members = FilterNonIndexedMembers(members);

        if (members.Length > 1)
        {
            members = FilterHiddenClassMembers(members);
        }

        if (members.Length == 0)
        {
            // No accessible members; try to resolve a virtual property
            return ResolveVirtualProperty(previous);
        }
        else if (members.Length > 1)
        {
            // More than one accessible member
            if (previous == null)
            {
                base.ThrowCompileException(
                    CompileErrorResourceKeys.IdentifierIsAmbiguous,
                    CompileExceptionReason.AmbiguousMatch,
                    MemberName);
            }
            else
            {
                base.ThrowCompileException(
                    CompileErrorResourceKeys.IdentifierIsAmbiguousOnType,
                    CompileExceptionReason.AmbiguousMatch,
                    MemberName,
                    previous.TargetType.Name);
            }
        }
        else
        {
            // Only one member; bind to it
            _field = members[0] as FieldInfo;
            if ((_field != null))
            {
                return true;
            }

            // Assume it must be a property
            _property = (PropertyInfo)members[0];
            return true;
        }

        return false;
    }

    private static MemberInfo[] FilterNonIndexedMembers(MemberInfo[] members)
    {
        List<MemberInfo>? filtered = null;

        for (int i = 0; i < members.Length; i++)
        {
            if (members[i] is PropertyInfo pi && pi.GetIndexParameters().Length > 0)
            {
                if (filtered == null)
                {
                    filtered = new List<MemberInfo>(members.Length - 1);
                    for (int j = 0; j < i; j++)
                    {
                        filtered.Add(members[j]);
                    }
                }

                continue;
            }

            filtered?.Add(members[i]);
        }

        return filtered == null ? members : filtered.ToArray();
    }

    private static MemberInfo[] FilterHiddenClassMembers(MemberInfo[] members)
    {
        var filtered = new List<MemberInfo>(members.Length);

        foreach (MemberInfo candidate in members)
        {
            bool hidden = false;
            foreach (MemberInfo other in members)
            {
                if (!object.ReferenceEquals(candidate, other) &&
                    candidate.ReflectedType != null &&
                    object.ReferenceEquals(candidate.ReflectedType, other.ReflectedType) &&
                    candidate.DeclaringType != null &&
                    other.DeclaringType != null &&
                    other.DeclaringType.IsSubclassOf(candidate.DeclaringType) &&
                    string.Equals(candidate.Name, other.Name, StringComparison.Ordinal))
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

        return filtered.ToArray();
    }

    private bool ResolveVirtualProperty(MemberElement? previous)
    {
        if (previous == null)
        {
            // We can't use virtual properties if we are the first element
            return false;
        }

        PropertyDescriptorCollection coll = TypeDescriptor.GetProperties(previous.ResultType);
        _propertyDescriptor = coll.Find(MemberName, !Options.CaseSensitive);
        return (_propertyDescriptor != null);
    }

    private void AddReferencedVariable(MemberElement? previous)
    {
        if ((previous != null))
        {
            return;
        }

        if ((_variableType != null) || Options.IsOwnerType(MemberOwnerType) == true)
        {
            ExpressionInfo info = GetCompilationService<ExpressionInfo>(Services);
            info.AddReferencedVariable(MemberName);
        }
    }

    public override void Emit(FleeILGenerator ilg, IServiceProvider services)
    {
        base.Emit(ilg, services);

        EmitFirst(ilg);

        if ((_calcEngineReferenceType != null))
        {
            EmitReferenceLoad(ilg);
        }
        else if ((_variableType != null))
        {
            EmitVariableLoad(ilg, _variableType);
        }
        else if ((_field != null))
        {
            EmitFieldLoad(_field, ilg, services);
        }
        else if ((_propertyDescriptor != null))
        {
            EmitVirtualPropertyLoad(ilg, Previous!);
        }
        else
        {
            EmitPropertyLoad(ilg);
        }
    }

    private void EmitReferenceLoad(FleeILGenerator ilg)
    {
        ilg.Emit(OpCodes.Ldarg_1);
        Context.CalculationEngine.EmitLoad(MemberName, ilg);

        if (ResultType.IsValueType && NextRequiresAddress)
        {
            EmitValueTypeLoadAddress(ilg, ResultType);
        }
    }

    private void EmitFirst(FleeILGenerator ilg)
    {
        if ((Previous != null))
        {
            return;
        }

        bool isVariable = (_variableType != null);

        if (isVariable == true)
        {
            // Load variables
            EmitLoadVariables(ilg);
        }
        else if (Options.IsOwnerType(MemberOwnerType) == true && IsStatic == false)
        {
            EmitLoadOwner(ilg);
        }
    }

    private void EmitVariableLoad(FleeILGenerator ilg, Type variableType)
    {
        MethodInfo mi = VariableCollection.GetVariableLoadMethod(variableType);
        ilg.Emit(OpCodes.Ldstr, MemberName);
        EmitMethodCall(mi, ilg);
    }

    private void EmitFieldLoad(System.Reflection.FieldInfo fi, FleeILGenerator ilg, IServiceProvider services)
    {
        if (fi.IsLiteral == true)
        {
            EmitLiteral(fi, ilg, services);
            if (ResultType.IsValueType && NextRequiresAddress)
            {
                EmitValueTypeLoadAddress(ilg, ResultType);
            }
        }
        else if (ResultType.IsValueType == true && NextRequiresAddress == true)
        {
            if (fi.IsInitOnly == true)
            {
                EmitLdfld(fi, false, ilg);
                EmitValueTypeLoadAddress(ilg, ResultType);
            }
            else
            {
                EmitLdfld(fi, true, ilg);
            }
        }
        else
        {
            EmitLdfld(fi, false, ilg);
        }
    }

    private static void EmitLdfld(System.Reflection.FieldInfo fi, bool indirect, FleeILGenerator ilg)
    {
        if (fi.IsStatic == true)
        {
            if (indirect == true)
            {
                ilg.Emit(OpCodes.Ldsflda, fi);
            }
            else
            {
                ilg.Emit(OpCodes.Ldsfld, fi);
            }
        }
        else
        {
            if (indirect == true)
            {
                ilg.Emit(OpCodes.Ldflda, fi);
            }
            else
            {
                ilg.Emit(OpCodes.Ldfld, fi);
            }
        }
    }

    /// <summary>
    /// Emit the load of a constant field.  We can't emit a ldsfld/ldfld of a constant so we have to get its value
    /// and then emit a ldc.
    /// </summary>
    /// <param name="fi"></param>
    /// <param name="ilg"></param>
    /// <param name="services"></param>
    private void EmitLiteral(System.Reflection.FieldInfo fi, FleeILGenerator ilg, IServiceProvider services)
    {
        object? value = fi.GetValue(null);
        if (value == null)
        {
            ilg.Emit(OpCodes.Ldnull);
            return;
        }

        Type t = value.GetType();
        TypeCode code = Type.GetTypeCode(t);
        LiteralElement elem;

        switch (code)
        {
            case TypeCode.Char:
            case TypeCode.Byte:
            case TypeCode.SByte:
            case TypeCode.Int16:
            case TypeCode.UInt16:
            case TypeCode.Int32:
                elem = new Int32LiteralElement(System.Convert.ToInt32(value));
                break;
            case TypeCode.UInt32:
                elem = new UInt32LiteralElement((uint)value);
                break;
            case TypeCode.Int64:
                elem = new Int64LiteralElement((long)value);
                break;
            case TypeCode.UInt64:
                elem = new UInt64LiteralElement((ulong)value);
                break;
            case TypeCode.Double:
                elem = new DoubleLiteralElement((double)value);
                break;
            case TypeCode.Single:
                elem = new SingleLiteralElement((float)value);
                break;
            case TypeCode.Boolean:
                elem = new BooleanLiteralElement((bool)value);
                break;
            case TypeCode.String:
                elem = new StringLiteralElement((string)value);
                break;
            case TypeCode.DateTime:
                elem = new DateTimeLiteralElement((DateTime)value);
                break;
            default:
                ThrowCompileException(
                    CompileErrorResourceKeys.OperationNotDefinedForType,
                    CompileExceptionReason.TypeMismatch,
                    t.Name);
                return;
        }

        elem.Emit(ilg, services);
    }

    // The remaining binding after excluding other identifier kinds is a property.
    // IsMemberAccessible excludes properties without a getter.
    private MethodInfo PropertyGetter => _property!.GetGetMethod(true)!;

    private void EmitPropertyLoad(FleeILGenerator ilg)
    {
        System.Reflection.MethodInfo getter = PropertyGetter;
        base.EmitMethodCall(getter, ilg);
    }

    /// <summary>
    /// Load a PropertyDescriptor based property
    /// </summary>
    /// <param name="ilg"></param>
    /// <param name="previous">The receiver required by ResolveVirtualProperty.</param>
    private void EmitVirtualPropertyLoad(FleeILGenerator ilg, MemberElement previous)
    {
        // The previous value is already on the top of the stack but we need it at the bottom

        // Get a temporary local index
        int index = ilg.GetTempLocalIndex(previous.ResultType);

        // Store the previous value there
        Utility.EmitStoreLocal(ilg, index);

        // Load the variable collection
        EmitLoadVariables(ilg);
        // Load the property name
        ilg.Emit(OpCodes.Ldstr, MemberName);

        // Load the previous value and convert it to object
        Utility.EmitLoadLocal(ilg, index);
        ImplicitConverter.EmitImplicitConvert(previous.ResultType, typeof(object), ilg);

        // Load compile-time ignoreCase flag
        ilg.Emit(Options.CaseSensitive ? OpCodes.Ldc_I4_0 : OpCodes.Ldc_I4_1);

        // Call the method to get the actual value
        MethodInfo mi = VariableCollection.GetVirtualPropertyLoadMethod(ResultType);
        EmitMethodCall(mi, ilg);
    }

    private Type? MemberOwnerType
    {
        get
        {
            if ((_field != null))
            {
                return _field.ReflectedType;
            }
            else if ((_propertyDescriptor != null))
            {
                return _propertyDescriptor.ComponentType;
            }
            else if ((_property != null))
            {
                return _property.ReflectedType;
            }
            else
            {
                return null;
            }
        }
    }

    public override System.Type ResultType
    {
        get
        {
            if ((_calcEngineReferenceType != null))
            {
                return _calcEngineReferenceType;
            }
            else if ((_variableType != null))
            {
                return _variableType;
            }
            else if ((_propertyDescriptor != null))
            {
                return _propertyDescriptor.PropertyType;
            }
            else if ((_field != null))
            {
                return _field.FieldType;
            }
            else
            {
                MethodInfo mi = PropertyGetter;
                return mi.ReturnType;
            }
        }
    }

    protected override bool RequiresAddress => _propertyDescriptor == null;

    protected override bool SupportsStatic
    {
        get
        {
            if ((_variableType != null))
            {
                // Variables never support static
                return false;
            }
            else if ((_propertyDescriptor != null))
            {
                // Neither do virtual properties
                return false;
            }
            else if (Options.IsOwnerType(MemberOwnerType) == true && Previous == null)
            {
                // Owner members support static if we are the first element
                return true;
            }
            else
            {
                // Support static if we are the first (ie: we are a static import)
                return Previous == null;
            }
        }
    }

    protected override bool SupportsInstance
    {
        get
        {
            if ((_variableType != null))
            {
                // Variables always support instance
                return true;
            }
            else if ((_propertyDescriptor != null))
            {
                // So do virtual properties
                return true;
            }
            else if (Options.IsOwnerType(MemberOwnerType) == true && Previous == null)
            {
                // Owner members support instance if we are the first element
                return true;
            }
            else
            {
                // We always support instance if we are not the first element
                return (Previous != null);
            }
        }
    }

    public override bool IsStatic
    {
        get
        {
            if ((_variableType != null) || (_calcEngineReferenceType != null))
            {
                return false;
            }
            else if ((_field != null))
            {
                return _field.IsStatic;
            }
            else if ((_propertyDescriptor != null))
            {
                return false;
            }
            else
            {
                MethodInfo mi = PropertyGetter;
                return mi.IsStatic;
            }
        }
    }

    public override bool IsExtensionMethod => false;
}
