// Original Flee notice from Lib/ExpressionElements/Base/Member.vb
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

using System.Diagnostics;
using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;
using Flee.InternalTypes;
using Flee.PublicTypes;
using Flee.Resources;

namespace Flee.ExpressionElements.Base;

internal abstract class MemberElement : ExpressionElement
{
    protected MemberElement? MyPrevious;
    protected MemberElement? MyNext;

    // Resolve sets these before invoking ResolveInternal and Validate on each member.
    protected IServiceProvider MyServices = null!;
    protected ExpressionOptions MyOptions = null!;
    protected ExpressionContext MyContext = null!;
    protected ImportBase? MyImport;

    public const BindingFlags BindFlags =
        BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;

    protected MemberElement()
    {
    }

    public void Link(MemberElement? nextElement)
    {
        MyNext = nextElement;
        if ((nextElement != null))
        {
            nextElement.MyPrevious = this;
        }
    }

    public void Resolve(IServiceProvider services)
    {
        MyServices = services;
        MyOptions = GetCompilationService<ExpressionOptions>(services);
        MyContext = GetCompilationService<ExpressionContext>(services);
        ResolveInternal();
        Validate();
    }

    public void SetImport(ImportBase import)
    {
        MyImport = import;
    }

    protected abstract void ResolveInternal();
    public abstract bool IsStatic { get; }
    public abstract bool IsExtensionMethod { get; }

    protected virtual void Validate()
    {
    }

    public override void Emit(FleeILGenerator ilg, IServiceProvider services)
    {
        if ((MyPrevious != null))
        {
            MyPrevious.Emit(ilg, services);
        }
    }

    protected static void EmitLoadVariables(FleeILGenerator ilg)
    {
        ilg.Emit(OpCodes.Ldarg_2);
    }

    /// <summary>
    /// Handles a call emit for static, instance methods of reference/value types
    /// </summary>
    /// <param name="mi"></param>
    /// <param name="ilg"></param>
    protected void EmitMethodCall(MethodInfo mi, FleeILGenerator ilg)
    {
        EmitMethodCall(
            ResultType,
            NextRequiresAddress,
            mi,
            ilg);
    }

    protected static void EmitMethodCall(
        Type resultType,
        bool nextRequiresAddress,
        MethodInfo mi,
        FleeILGenerator ilg)
    {
        if (mi.ReflectedType?.IsValueType != true)
        {
            EmitReferenceTypeMethodCall(mi, ilg);
        }
        else
        {
            EmitValueTypeMethodCall(mi, ilg);
        }

        if (resultType.IsValueType & nextRequiresAddress)
        {
            EmitValueTypeLoadAddress(ilg, resultType);
        }
    }

    protected static bool IsGetTypeMethod(MethodInfo mi)
    {
        MethodInfo miGetType = typeof(object).GetMethod(
            "gettype",
            BindingFlags.Instance | BindingFlags.Public | BindingFlags.IgnoreCase)!;
        return mi.MethodHandle.Equals(miGetType.MethodHandle);
    }

    /// <summary>
    /// Emit a function call for a value type
    /// </summary>
    /// <param name="mi"></param>
    /// <param name="ilg"></param>
    private static void EmitValueTypeMethodCall(MethodInfo mi, FleeILGenerator ilg)
    {
        // EmitMethodCall dispatches here only for a non-null value-type ReflectedType.
        if (mi.IsStatic == true)
        {
            ilg.Emit(OpCodes.Call, mi);
        }
        else if ((!object.ReferenceEquals(mi.DeclaringType, mi.ReflectedType)))
        {
            // Method is not defined on the value type

            if (IsGetTypeMethod(mi) == true)
            {
                // Special GetType method which requires a box
                ilg.Emit(OpCodes.Box, mi.ReflectedType!);
                ilg.Emit(OpCodes.Call, mi);
            }
            else
            {
                // Equals, GetHashCode, and ToString methods on the base
                ilg.Emit(OpCodes.Constrained, mi.ReflectedType!);
                ilg.Emit(OpCodes.Callvirt, mi);
            }
        }
        else
        {
            // Call value type's implementation
            ilg.Emit(OpCodes.Call, mi);
        }
    }

    private static void EmitReferenceTypeMethodCall(MethodInfo mi, FleeILGenerator ilg)
    {
        if (mi.IsStatic == true)
        {
            ilg.Emit(OpCodes.Call, mi);
        }
        else
        {
            ilg.Emit(OpCodes.Callvirt, mi);
        }
    }

    protected static void EmitValueTypeLoadAddress(FleeILGenerator ilg, Type targetType)
    {
        int index = ilg.DeclareLocal(targetType).LocalIndex;
        Utility.EmitStoreLocal(ilg, index);
        Utility.EmitLoadLocalAddress(ilg, index);
    }

    protected void EmitLoadOwner(FleeILGenerator ilg)
    {
        ilg.Emit(OpCodes.Ldarg_0);

        Type ownerType = MyOptions.OwnerType;

        if (ownerType.IsValueType == false)
        {
            return;
        }

        ilg.Emit(OpCodes.Unbox, ownerType);
        ilg.Emit(OpCodes.Ldobj, ownerType);

        // Emit usual stuff for value types but use the owner type as the target
        if (RequiresAddress == true)
        {
            EmitValueTypeLoadAddress(ilg, ownerType);
        }
    }

    /// <summary>
    /// Determine if a field, property, or method is public
    /// </summary>
    /// <param name="member"></param>
    /// <returns></returns>
    private static bool IsMemberPublic(MemberInfo member)
    {
        var fi = member as FieldInfo;

        if ((fi != null))
        {
            return fi.IsPublic;
        }

        var pi = member as PropertyInfo;

        if ((pi != null))
        {
            MethodInfo? pmi = pi.GetGetMethod(true);
            return pmi != null && pmi.IsPublic;
        }

        var mi = member as MethodInfo;

        if ((mi != null))
        {
            return mi.IsPublic;
        }

        Debug.Assert(false, "unknown member type");
        return false;
    }

    protected MemberInfo[] GetAccessibleMembers(MemberInfo[] members)
    {
        var accessible = new List<MemberInfo>();

        // Keep all members that are accessible
        foreach (MemberInfo mi in members)
        {
            if (IsMemberAccessible(mi) == true)
            {
                accessible.Add(mi);
            }
        }

        return accessible.ToArray();
    }

    protected static bool IsOwnerMemberAccessible(MemberInfo member, ExpressionOptions options)
    {
        bool accessAllowed = false;

        // Get the allowed access defined in the options
        if (IsMemberPublic(member) == true)
        {
            accessAllowed = (options.OwnerMemberAccess & BindingFlags.Public) != 0;
        }
        else
        {
            accessAllowed = (options.OwnerMemberAccess & BindingFlags.NonPublic) != 0;
        }

        // See if the member has our access attribute defined
        var attr = (ExpressionOwnerMemberAccessAttribute?)Attribute.GetCustomAttribute(
            member,
            typeof(ExpressionOwnerMemberAccessAttribute));

        if (attr == null)
        {
            // No, so return the access level
            return accessAllowed;
        }
        else
        {
            // Member has our access attribute defined; use its access value instead
            return attr.AllowAccess;
        }
    }

    public bool IsMemberAccessible(MemberInfo member)
    {
        return IsMemberAccessible(member, MyOptions);
    }

    internal static bool IsMemberAccessible(MemberInfo member, ExpressionOptions options)
    {
        return IsMemberAccessible(member, options, options.OwnerType);
    }

    internal static bool IsMemberAccessible(MemberInfo member, ExpressionOptions options, Type? ownerType)
    {
        if (member is PropertyInfo pi && pi.GetGetMethod(true) == null)
        {
            return false;
        }

        if (ownerType != null && ownerType.IsAssignableFrom(member.ReflectedType))
        {
            return IsOwnerMemberAccessible(member, options);
        }
        else
        {
            return IsMemberPublic(member);
        }
    }

    protected static List<T> FilterHiddenInterfaceMembers<T>(List<T> members)
        where T : MemberInfo
    {
        if (members.Count <= 1)
        {
            return members;
        }

        var filtered = new List<T>(members.Count);
        foreach (T candidate in members)
        {
            bool hidden = false;
            foreach (T other in members)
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

        return filtered;
    }

    internal static bool IsHiddenByInterfaceMember(MemberInfo member, MemberInfo other)
    {
        if (object.ReferenceEquals(member, other) || member.DeclaringType == null || other.DeclaringType == null)
        {
            return false;
        }

        bool otherIsMoreDerived =
            (member.DeclaringType == typeof(object) && other.DeclaringType.IsInterface) ||
            (member.DeclaringType != other.DeclaringType &&
             other.DeclaringType.IsInterface &&
             Array.IndexOf(other.DeclaringType.GetInterfaces(), member.DeclaringType) >= 0);

        if (!otherIsMoreDerived)
        {
            return false;
        }

        if (member is MethodInfo m1 && other is MethodInfo m2)
        {
            if (m2.ContainsGenericParameters || !m2.IsPublic || m2.IsStatic)
            {
                return false;
            }

            return HasSameParameterTypes(m1, m2);
        }

        if ((member is PropertyInfo || member is FieldInfo) && (other is PropertyInfo || other is FieldInfo))
        {
            if (other is PropertyInfo pi)
            {
                MethodInfo? getter = pi.GetGetMethod(false);
                if (getter == null || getter.IsStatic)
                {
                    return false;
                }
            }
            else if (other is FieldInfo fi && (!fi.IsPublic || fi.IsStatic))
            {
                return false;
            }

            return true;
        }

        return false;
    }

    internal static bool HasSameParameterTypes(MethodInfo m1, MethodInfo m2)
    {
        ParameterInfo[] p1 = m1.GetParameters();
        ParameterInfo[] p2 = m2.GetParameters();
        if (p1.Length != p2.Length)
        {
            return false;
        }

        for (int i = 0; i < p1.Length; i++)
        {
            if (p1[i].ParameterType != p2[i].ParameterType)
            {
                return false;
            }
        }

        return true;
    }

    protected bool NextRequiresAddress => MyNext != null && MyNext.RequiresAddress;

    protected virtual bool RequiresAddress => false;

    public System.Type TargetType => ResultType;
}

internal abstract class NamedMemberElement : MemberElement
{
    protected NamedMemberElement(string name)
    {
        MemberName = name;
    }

    public string MemberName { get; }

    protected virtual bool SupportsInstance => true;

    protected virtual bool SupportsStatic => false;

    protected override void Validate()
    {
        if (MyPrevious == null)
        {
            return;
        }

        if (IsStatic == true && SupportsStatic == false && IsExtensionMethod == false)
        {
            base.ThrowCompileException(
                CompileErrorResourceKeys.StaticMemberCannotBeAccessedWithInstanceReference,
                CompileExceptionReason.TypeMismatch,
                MemberName);
        }
        else if (IsStatic == false && SupportsInstance == false)
        {
            base.ThrowCompileException(
                CompileErrorResourceKeys.ReferenceToNonSharedMemberRequiresObjectReference,
                CompileExceptionReason.TypeMismatch,
                MemberName);
        }
    }

    protected MemberInfo[] GetMembers(MemberTypes targets)
    {
        if (MyPrevious == null)
        {
            // Do we have a namespace?
            if (MyImport == null)
            {
                // Get all members in the default namespace
                return GetDefaultNamespaceMembers(MemberName, targets);
            }
            else
            {
                return MyImport.FindMembers(MemberName, targets);
            }
        }
        else
        {
            // We are not the first element; find all members with our name on the type of the previous member
            MemberInfo[] foundMembers = FindTypeMembers(MyPrevious.TargetType, targets);
            if ((targets & MemberTypes.Method) == 0)
            {
                return foundMembers;
            }

            MemberInfo[] importedMethods = MyContext.Imports.RootImport.FindMembers(MemberName, MemberTypes.Method);
            if (importedMethods.Length == 0)
            {
                return foundMembers;
            }

            List<MemberInfo>? extensionMethods = null;
            foreach (MemberInfo member in importedMethods)
            {
                if (member is MethodInfo mi &&
                    mi.IsStatic &&
                    mi.IsDefined(typeof(ExtensionAttribute), false) &&
                    Array.IndexOf(foundMembers, member) < 0)
                {
                    extensionMethods ??= new List<MemberInfo>();
                    extensionMethods.Add(member);
                }
            }

            if (extensionMethods == null)
            {
                return foundMembers;
            }

            if (foundMembers.Length == 0)
            {
                return extensionMethods.ToArray();
            }

            var allMembers = new MemberInfo[foundMembers.Length + extensionMethods.Count];
            foundMembers.CopyTo(allMembers, 0);
            extensionMethods.CopyTo(allMembers, foundMembers.Length);
            return allMembers;
        }
    }

    private MemberInfo[] FindTypeMembers(Type targetType, MemberTypes targets)
    {
        if (targetType.IsInterface == false)
        {
            return targetType.FindMembers(
                targets,
                BindFlags,
                MyOptions.MemberFilter,
                MemberName);
        }

        var members = new List<MemberInfo>();
        AddUniqueMembers(
            members,
            targetType.FindMembers(
                targets,
                BindFlags,
                MyOptions.MemberFilter,
                MemberName));

        foreach (Type baseInterface in targetType.GetInterfaces())
        {
            AddUniqueMembers(
                members,
                baseInterface.FindMembers(
                    targets,
                    BindFlags,
                    MyOptions.MemberFilter,
                    MemberName));
        }

        AddUniqueMembers(
            members,
            typeof(object).FindMembers(
                targets,
                BindingFlags.Public | BindingFlags.Instance,
                MyOptions.MemberFilter,
                MemberName));

        return FilterHiddenInterfaceMembers(members).ToArray();
    }

    private static void AddUniqueMembers(List<MemberInfo> dest, MemberInfo[] candidates)
    {
        foreach (MemberInfo member in candidates)
        {
            if (!dest.Contains(member))
            {
                dest.Add(member);
            }
        }
    }

    /// <summary>
    /// Find members in the default namespace
    /// </summary>
    /// <param name="name"></param>
    /// <param name="memberType"></param>
    /// <returns></returns>
    protected MemberInfo[] GetDefaultNamespaceMembers(string name, MemberTypes memberType)
    {
        // Search the owner first
        MemberInfo[] members = MyContext.Imports.FindOwnerMembers(name, memberType);

        // Keep only the accessible members
        members = GetAccessibleMembers(members);

        //Also search imports
        MemberInfo[] importedMembers = MyContext.Imports.RootImport.FindMembers(name, memberType);

        //if no members, just return imports
        if (members.Length == 0)
        {
            return importedMembers;
        }

        //combine members and imports
        var allMembers = new MemberInfo[members.Length + importedMembers.Length];
        members.CopyTo(allMembers, 0);
        importedMembers.CopyTo(allMembers, members.Length);
        return allMembers;
    }
}
