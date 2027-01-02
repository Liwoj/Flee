// Original Flee notice from Lib/PublicTypes/ImportTypes.vb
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

using System.Diagnostics.CodeAnalysis;
using System.Reflection;
using Flee.InternalTypes;
using Flee.Resources;

namespace Flee.PublicTypes;

/// <summary>Represents an entry in the import tree of an <see cref="ExpressionContext"/>.</summary>
public abstract class ImportBase : IEnumerable<ImportBase>, IEquatable<ImportBase>
{
    private ExpressionContext _context;

    internal ImportBase()
    {
    }

    internal virtual void SetContext(ExpressionContext context)
    {
        _context = context;
        Validate();
    }

    internal abstract void Validate();

    /// <summary>Adds matching members for a named lookup within this import.</summary>
    /// <param name="memberName">The name to resolve.</param>
    /// <param name="memberType">The requested member kinds.</param>
    /// <param name="dest">The collection to receive the matches.</param>
    protected abstract void AddMembers(string memberName, MemberTypes memberType, ICollection<MemberInfo> dest);

    /// <summary>Adds members that this import exposes directly for enumeration.</summary>
    /// <param name="memberType">The requested member kinds.</param>
    /// <param name="dest">The collection to receive the matches.</param>
    protected abstract void AddMembers(MemberTypes memberType, ICollection<MemberInfo> dest);

    internal virtual ImportBase Clone()
    {
        return (ImportBase)MemberwiseClone();
    }

    /// <summary>Collects named members from another import.</summary>
    /// <param name="import">The import to search.</param>
    /// <param name="memberName">The name to resolve.</param>
    /// <param name="memberType">The requested member kinds.</param>
    /// <param name="dest">The collection to receive the matches.</param>
    protected static void AddImportMembers(
        ImportBase import,
        string memberName,
        MemberTypes memberType,
        ICollection<MemberInfo> dest)
    {
        import.AddMembers(memberName, memberType, dest);
    }

    /// <summary>Collects directly exposed members from another import.</summary>
    /// <param name="import">The import to search.</param>
    /// <param name="memberType">The requested member kinds.</param>
    /// <param name="dest">The collection to receive the matches.</param>
    protected static void AddImportMembers(ImportBase import, MemberTypes memberType, ICollection<MemberInfo> dest)
    {
        import.AddMembers(memberType, dest);
    }

    /// <summary>Adds members that are absent from the destination.</summary>
    /// <param name="members">The candidate members.</param>
    /// <param name="dest">The collection to update.</param>
    protected static void AddMemberRange(ICollection<MemberInfo> members, ICollection<MemberInfo> dest)
    {
        foreach (MemberInfo mi in members)
        {
            if (!dest.Contains(mi))
            {
                dest.Add(mi);
            }
        }
    }

    /// <summary>Accepts every member during reflection lookup.</summary>
    /// <param name="member">The candidate member.</param>
    /// <param name="criteria">Unused filter criteria. May be <see langword="null"/>.</param>
    /// <returns>Always true.</returns>
    protected bool AlwaysMemberFilter(MemberInfo member, object? criteria)
    {
        return true;
    }

    internal abstract bool IsMatch(string name);
    internal abstract Type? FindType(string typename);

    internal virtual ImportBase? FindImport(string name)
    {
        return null;
    }

    internal MemberInfo[] FindMembers(string memberName, MemberTypes memberType)
    {
        var found = new List<MemberInfo>();
        AddMembers(memberName, memberType, found);
        return found.ToArray();
    }

    /// <summary>
    /// Gets members exposed directly by this import. Enumerate child imports to inspect a
    /// container.
    /// </summary>
    /// <param name="memberType">A combination of the member kinds to include.</param>
    /// <returns>The matching members, or an empty array for a container.</returns>
    /// <remarks>When trimming, preserve the members you need to enumerate on the imported type.</remarks>
    [RequiresUnreferencedCode("Preserve the members of the imported type that you want to enumerate.")]
    public MemberInfo[] GetMembers(MemberTypes memberType)
    {
        var found = new List<MemberInfo>();
        AddMembers(memberType, found);
        return found.ToArray();
    }

    /// <summary>Enumerates the immediate child imports. A leaf has no children.</summary>
    public virtual System.Collections.Generic.IEnumerator<ImportBase> GetEnumerator()
    {
        var coll = new List<ImportBase>();
        return coll.GetEnumerator();
    }

    private System.Collections.IEnumerator GetEnumerator1()
    {
        return GetEnumerator();
    }

    System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator()
    {
        return GetEnumerator1();
    }

    /// <summary>Compares imports by their target type, method or namespace name.</summary>
    /// <param name="other">The import to compare, or <see langword="null"/>.</param>
    /// <returns>True if the other import is non-null and represents the same target.</returns>
    public bool Equals(ImportBase? other)
    {
        return EqualsInternal(other);
    }

    /// <summary>Compares this import with another using the rules for this kind of import.</summary>
    /// <param name="import">The import to compare, or <see langword="null"/>.</param>
    /// <returns>True if the other import is non-null and represents the same target.</returns>
    protected abstract bool EqualsInternal(ImportBase? import);

    /// <summary>Gets the context to which the import is attached, or null before attachment.</summary>
    protected ExpressionContext Context => _context;

    /// <summary>Gets the name of the imported type, method or namespace.</summary>
    public abstract string Name { get; }

    /// <summary>Gets whether the import introduces a qualifier for its contents.</summary>
    public virtual bool IsContainer => false;
}

/// <summary>Exposes the public static members of a type, optionally qualified by the type name.</summary>
public sealed class TypeImport : ImportBase
{
    private readonly Type _type;
    private readonly BindingFlags _bindFlags;
    private readonly bool _useTypeNameAsNamespace;

    /// <summary>Creates an import for unqualified access to public static members.</summary>
    /// <param name="importType">The type to import.</param>
    public TypeImport(Type importType)
        : this(importType, false)
    {
    }

    /// <summary>Creates an import with optional type-name qualification.</summary>
    /// <param name="importType">The type to import.</param>
    /// <param name="useTypeNameAsNamespace">True to qualify static members with the type name, as in <c>Math.Sqrt(25)</c>.</param>
    /// <remarks>
    /// A cast can use the type name once, as in <c>cast(value, DateTime)</c>, even when members require qualification.
    /// Imports without type-name qualification take precedence for cast targets in the same namespace.
    /// </remarks>
    public TypeImport(Type importType, bool useTypeNameAsNamespace)
        : this(importType, BindingFlags.Public | BindingFlags.Static, useTypeNameAsNamespace)
    {
    }

    internal TypeImport(Type t, BindingFlags flags, bool useTypeNameAsNamespace)
    {
        Utility.AssertNotNull(t, nameof(t));
        _type = t;
        _bindFlags = flags;
        _useTypeNameAsNamespace = useTypeNameAsNamespace;
    }

    internal override void Validate()
    {
        Context.AssertTypeIsAccessible(_type);
    }

    /// <summary>Adds matching members of the target type by name and kind.</summary>
    protected override void AddMembers(string memberName, MemberTypes memberType, ICollection<MemberInfo> dest)
    {
        MemberInfo[] members = _type.FindMembers(
            memberType,
            _bindFlags,
            Context.Options.MemberFilter,
            memberName);
        ImportBase.AddMemberRange(members, dest);
    }

    /// <summary>Adds members of the requested kinds when the type is imported without a qualifier.</summary>
    protected override void AddMembers(MemberTypes memberType, ICollection<MemberInfo> dest)
    {
        if (_useTypeNameAsNamespace == false)
        {
            MemberInfo[] members = _type.FindMembers(
                memberType,
                _bindFlags,
                AlwaysMemberFilter,
                null);
            ImportBase.AddMemberRange(members, dest);
        }
    }

    internal override bool IsMatch(string name)
    {
        if (_useTypeNameAsNamespace == true)
        {
            return string.Equals(_type.Name, name, Context.Options.MemberStringComparison);
        }
        else
        {
            return false;
        }
    }

    internal override Type? FindType(string typeName)
    {
        if (string.Equals(typeName, _type.Name, Context.Options.MemberStringComparison) == true)
        {
            return _type;
        }
        else
        {
            return null;
        }
    }

    /// <summary>Checks whether the other import targets the same type, regardless of qualification.</summary>
    protected override bool EqualsInternal(ImportBase? import)
    {
        return import is TypeImport other && object.ReferenceEquals(_type, other._type);
    }

    /// <summary>Enumerates an unqualified child import when the type name serves as a namespace.</summary>
    public override IEnumerator<ImportBase> GetEnumerator()
    {
        if (_useTypeNameAsNamespace == true)
        {
            var coll = new List<ImportBase>();
            coll.Add(new TypeImport(_type, false));
            return coll.GetEnumerator();
        }
        else
        {
            return base.GetEnumerator();
        }
    }

    /// <summary>Gets whether the type name serves as a namespace.</summary>
    public override bool IsContainer => _useTypeNameAsNamespace;

    /// <summary>Gets the simple name of the imported type.</summary>
    public override string Name => _type.Name;

    /// <summary>Gets the type whose members this import exposes.</summary>
    public Type Target => _type;
}

/// <summary>Exposes a single public static method.</summary>
public sealed class MethodImport : ImportBase
{
    private readonly MethodInfo _method;

    /// <summary>Creates an import for a specific method. Flee validates it when it joins a context.</summary>
    /// <param name="importMethod">The public static method to expose.</param>
    public MethodImport(MethodInfo importMethod)
    {
        Utility.AssertNotNull(importMethod, nameof(importMethod));
        _method = importMethod;
    }

    internal static void ValidateMethod(MethodInfo method, ExpressionContext context)
    {
        if (method.ReflectedType == null || method.IsStatic == false || method.IsPublic == false)
        {
            string msg = Utility.GetGeneralErrorMessage(GeneralErrorResourceKeys.OnlyPublicStaticMethodsCanBeImported);
            throw new ArgumentException(msg);
        }

        context.AssertTypeIsAccessible(method.ReflectedType);
    }

    internal override void Validate()
    {
        ValidateMethod(_method, Context);
    }

    /// <summary>Adds the method if its name matches and the lookup includes methods.</summary>
    protected override void AddMembers(string memberName, MemberTypes memberType, ICollection<MemberInfo> dest)
    {
        if (string.Equals(memberName, _method.Name, Context.Options.MemberStringComparison) == true &&
            (memberType & MemberTypes.Method) != 0 && !dest.Contains(_method))
        {
            dest.Add(_method);
        }
    }

    /// <summary>Adds the method if the requested member kinds include methods.</summary>
    protected override void AddMembers(MemberTypes memberType, ICollection<MemberInfo> dest)
    {
        if ((memberType & MemberTypes.Method) != 0 && !dest.Contains(_method))
        {
            dest.Add(_method);
        }
    }

    internal override bool IsMatch(string name)
    {
        return false;
    }

    internal override Type? FindType(string typeName)
    {
        return null;
    }

    /// <summary>Checks whether the other import targets the same method handle.</summary>
    protected override bool EqualsInternal(ImportBase? import)
    {
        return import is MethodImport other && _method.MethodHandle.Equals(other._method.MethodHandle);
    }

    /// <summary>Gets the imported method name.</summary>
    public override string Name => _method.Name;

    /// <summary>Gets the method represented by this import.</summary>
    public MethodInfo Target => _method;
}

/// <summary>Groups imports under a name that expressions can use as a qualifier.</summary>
public sealed class NamespaceImport : ImportBase, ICollection<ImportBase>
{
    private readonly string _namespace;
    private readonly List<ImportBase> _imports;

    /// <summary>Creates an empty namespace.</summary>
    /// <param name="importNamespace">The namespace name.</param>
    /// <exception cref="ArgumentException">The name is empty.</exception>
    public NamespaceImport(string importNamespace)
    {
        Utility.AssertNotNull(importNamespace, nameof(importNamespace));
        if (importNamespace.Length == 0)
        {
            string msg = Utility.GetGeneralErrorMessage(GeneralErrorResourceKeys.InvalidNamespaceName);
            throw new ArgumentException(msg);
        }

        _namespace = importNamespace;
        _imports = new List<ImportBase>();
    }

    internal override ImportBase Clone()
    {
        // SetContext rebinds every child, so no child can be shared with the original tree.
        var copy = new NamespaceImport(_namespace);
        foreach (ImportBase import in _imports)
        {
            copy.Add(import.Clone());
        }

        return copy;
    }

    internal override void SetContext(ExpressionContext context)
    {
        base.SetContext(context);

        foreach (ImportBase import in _imports)
        {
            import.SetContext(context);
        }
    }

    internal override void Validate()
    {
    }

    /// <summary>Searches the immediate non-container imports for the requested name and member kinds.</summary>
    protected override void AddMembers(string memberName, MemberTypes memberType, ICollection<MemberInfo> dest)
    {
        foreach (ImportBase import in NonContainerImports)
        {
            AddImportMembers(
                import,
                memberName,
                memberType,
                dest);
        }
    }

    /// <summary>Adds no members because a namespace exposes its contents through child imports.</summary>
    protected override void AddMembers(MemberTypes memberType, ICollection<MemberInfo> dest)
    {
    }

    internal override Type? FindType(string typeName)
    {
        Type? fallback = null;
        foreach (ImportBase import in _imports)
        {
            if (import is not TypeImport typeImport)
            {
                continue;
            }

            // Preserve existing bindings even when a type container was added first.
            if (typeImport.IsContainer)
            {
                fallback ??= typeImport.FindType(typeName);
            }
            else if (typeImport.FindType(typeName) is Type match)
            {
                return match;
            }
        }

        return fallback;
    }

    internal override ImportBase? FindImport(string name)
    {
        foreach (ImportBase import in _imports)
        {
            if (import.IsContainer && import.IsMatch(name) == true)
            {
                return import;
            }
        }

        return null;
    }

    internal override bool IsMatch(string name)
    {
        return string.Equals(_namespace, name, Context.Options.MemberStringComparison);
    }

    private ICollection<ImportBase> NonContainerImports
    {
        get
        {
            var found = new List<ImportBase>();

            foreach (ImportBase import in _imports)
            {
                if (import.IsContainer == false)
                {
                    found.Add(import);
                }
            }

            return found;
        }
    }

    /// <summary>
    /// Compares namespace names using the attached context's case rules, ignoring case if neither
    /// import is attached.
    /// </summary>
    protected override bool EqualsInternal(ImportBase? import)
    {
        if (import is not NamespaceImport other)
        {
            return false;
        }

        StringComparison comparison = (Context ?? other.Context)?.Options.MemberStringComparison
                                      ?? StringComparison.OrdinalIgnoreCase;
        return _namespace.Equals(other._namespace, comparison);
    }

    /// <summary>Gets whether this import is a container. Always true for a namespace.</summary>
    public override bool IsContainer => true;

    /// <summary>Gets the namespace name.</summary>
    public override string Name => _namespace;

    /// <summary>Appends an import and attaches it to this namespace's context if available.</summary>
    /// <param name="item">The child import to add.</param>
    /// <exception cref="ArgumentException">
    /// The attached context rejects this import or a nested import. Imported types must be
    /// accessible. Methods must be public and static and have an accessible reflected type.
    /// </exception>
    public void Add(ImportBase item)
    {
        Utility.AssertNotNull(item, nameof(item));

        if ((Context != null))
        {
            item.SetContext(Context);
        }

        _imports.Add(item);
    }

    /// <summary>Removes all imports from this namespace.</summary>
    public void Clear()
    {
        _imports.Clear();
    }

    /// <summary>Checks whether this namespace contains an equal child import.</summary>
    /// <param name="item">The import to find.</param>
    /// <returns>True if a matching child exists.</returns>
    public bool Contains(ImportBase item)
    {
        return _imports.Contains(item);
    }

    /// <summary>Copies the child imports into an array in enumeration order.</summary>
    /// <param name="array">The destination array.</param>
    /// <param name="arrayIndex">The zero-based starting index in the destination.</param>
    public void CopyTo(ImportBase[] array, int arrayIndex)
    {
        _imports.CopyTo(array, arrayIndex);
    }

    /// <summary>Removes the first matching child import.</summary>
    /// <param name="item">The import to remove.</param>
    /// <returns>True if an import was removed.</returns>
    public bool Remove(ImportBase item)
    {
        return _imports.Remove(item);
    }

    /// <summary>Enumerates the immediate child imports in insertion order.</summary>
    public override System.Collections.Generic.IEnumerator<ImportBase> GetEnumerator()
    {
        return _imports.GetEnumerator();
    }

    /// <summary>Gets the number of immediate child imports.</summary>
    public int Count => _imports.Count;

    /// <summary>Gets whether the namespace is read-only. Always false.</summary>
    public bool IsReadOnly => false;
}
