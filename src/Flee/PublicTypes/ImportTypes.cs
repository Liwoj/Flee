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

using System.Reflection;
using Flee.InternalTypes;
using Flee.Resources;

namespace Flee.PublicTypes
{
    /// <summary>Represents an entry in the import tree of an <see cref="ExpressionContext"/>.</summary>
    public abstract class ImportBase : IEnumerable<ImportBase>, IEquatable<ImportBase>
    {
        private ExpressionContext _myContext;

        internal ImportBase()
        {
        }

        #region "Methods - Non Public"
        internal virtual void SetContext(ExpressionContext context)
        {
            _myContext = context;
            this.Validate();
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
            return (ImportBase)this.MemberwiseClone();
        }

        /// <summary>Collects named members from another import.</summary>
        /// <param name="import">The import to search.</param>
        /// <param name="memberName">The name to resolve.</param>
        /// <param name="memberType">The requested member kinds.</param>
        /// <param name="dest">The collection to receive the matches.</param>
        protected static void AddImportMembers(ImportBase import, string memberName, MemberTypes memberType, ICollection<MemberInfo> dest)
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
        /// <param name="criteria">Unused filter criteria.</param>
        /// <returns>Always true.</returns>
        protected bool AlwaysMemberFilter(MemberInfo member, object criteria)
        {
            return true;
        }

        internal abstract bool IsMatch(string name);
        internal abstract Type FindType(string typename);

        internal virtual ImportBase FindImport(string name)
        {
            return null;
        }

        internal MemberInfo[] FindMembers(string memberName, MemberTypes memberType)
        {
            List<MemberInfo> found = new List<MemberInfo>();
            this.AddMembers(memberName, memberType, found);
            return found.ToArray();
        }
        #endregion

        #region "Methods - Public"

        /// <summary>
        /// Gets members exposed directly by this import. Enumerate child imports to inspect a
        /// container.
        /// </summary>
        /// <param name="memberType">A combination of the member kinds to include.</param>
        /// <returns>The matching members, or an empty array for a container.</returns>
        public MemberInfo[] GetMembers(MemberTypes memberType)
        {
            List<MemberInfo> found = new List<MemberInfo>();
            this.AddMembers(memberType, found);
            return found.ToArray();
        }
        #endregion

        #region "IEnumerable Implementation"

        /// <summary>Enumerates the immediate child imports. A leaf has no children.</summary>
        public virtual System.Collections.Generic.IEnumerator<ImportBase> GetEnumerator()
        {
            List<ImportBase> coll = new List<ImportBase>();
            return coll.GetEnumerator();
        }

        private System.Collections.IEnumerator GetEnumerator1()
        {
            return this.GetEnumerator();
        }
        System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator()
        {
            return GetEnumerator1();
        }
        #endregion

        #region "IEquatable Implementation"

        /// <summary>Compares imports by their target type, method or namespace name.</summary>
        /// <param name="other">The import to compare.</param>
        /// <returns>True if both imports represent the same target.</returns>
        public bool Equals(ImportBase other)
        {
            return this.EqualsInternal(other);
        }

        /// <summary>Compares this import with another using the rules for this kind of import.</summary>
        /// <param name="import">The import to compare.</param>
        /// <returns>True if both imports represent the same target.</returns>
        protected abstract bool EqualsInternal(ImportBase import);
        #endregion

        #region "Properties - Protected"

        /// <summary>Gets the context to which the import is attached, or null before attachment.</summary>
        protected ExpressionContext Context => _myContext;

        #endregion

        #region "Properties - Public"

        /// <summary>Gets the name of the imported type, method or namespace.</summary>
        public abstract string Name { get; }

        /// <summary>Gets whether the import introduces a qualifier for its contents.</summary>
        public virtual bool IsContainer => false;

        #endregion
    }

    /// <summary>Exposes the public static members of a type, optionally qualified by the type name.</summary>
    public sealed class TypeImport : ImportBase
    {
        private readonly Type _myType;
        private readonly BindingFlags _myBindFlags;
        private readonly bool _myUseTypeNameAsNamespace;

        /// <summary>Creates an import for unqualified access to public static members.</summary>
        /// <param name="importType">The type to import.</param>
        public TypeImport(Type importType) : this(importType, false)
        {
        }

        /// <summary>Creates an import with optional type-name qualification.</summary>
        /// <param name="importType">The type to import.</param>
        /// <param name="useTypeNameAsNamespace">True to require the type name, as in <c>Math.Sqrt(25)</c>.</param>
        public TypeImport(Type importType, bool useTypeNameAsNamespace) : this(importType, BindingFlags.Public | BindingFlags.Static, useTypeNameAsNamespace)
        {
        }

        #region "Methods - Non Public"
        internal TypeImport(Type t, BindingFlags flags, bool useTypeNameAsNamespace)
        {
            Utility.AssertNotNull(t, "t");
            _myType = t;
            _myBindFlags = flags;
            _myUseTypeNameAsNamespace = useTypeNameAsNamespace;
        }

        internal override void Validate()
        {
            this.Context.AssertTypeIsAccessible(_myType);
        }

        /// <summary>Adds matching members of the target type by name and kind.</summary>
        protected override void AddMembers(string memberName, MemberTypes memberType, ICollection<MemberInfo> dest)
        {
            MemberInfo[] members = _myType.FindMembers(memberType, _myBindFlags, this.Context.Options.MemberFilter, memberName);
            ImportBase.AddMemberRange(members, dest);
        }

        /// <summary>Adds members of the requested kinds when the type is imported without a qualifier.</summary>
        protected override void AddMembers(MemberTypes memberType, ICollection<MemberInfo> dest)
        {
            if (_myUseTypeNameAsNamespace == false)
            {
                MemberInfo[] members = _myType.FindMembers(memberType, _myBindFlags, this.AlwaysMemberFilter, null);
                ImportBase.AddMemberRange(members, dest);
            }
        }

        internal override bool IsMatch(string name)
        {
            if (_myUseTypeNameAsNamespace == true)
            {
                return string.Equals(_myType.Name, name, this.Context.Options.MemberStringComparison);
            }
            else
            {
                return false;
            }
        }

        internal override Type FindType(string typeName)
        {
            if (string.Equals(typeName, _myType.Name, this.Context.Options.MemberStringComparison) == true)
            {
                return _myType;
            }
            else
            {
                return null;
            }
        }

        /// <summary>Checks whether the other import targets the same type, regardless of qualification.</summary>
        protected override bool EqualsInternal(ImportBase import)
        {
            TypeImport otherSameType = import as TypeImport;
            return (otherSameType != null) && object.ReferenceEquals(_myType, otherSameType._myType);
        }
        #endregion

        #region "Methods - Public"

        /// <summary>Enumerates an unqualified child import when the type name serves as a namespace.</summary>
        public override IEnumerator<ImportBase> GetEnumerator()
        {
            if (_myUseTypeNameAsNamespace == true)
            {
                List<ImportBase> coll = new List<ImportBase>();
                coll.Add(new TypeImport(_myType, false));
                return coll.GetEnumerator();
            }
            else
            {
                return base.GetEnumerator();
            }
        }
        #endregion

        #region "Properties - Public"

        /// <summary>Gets whether the type name serves as a namespace.</summary>
        public override bool IsContainer => _myUseTypeNameAsNamespace;

        /// <summary>Gets the simple name of the imported type.</summary>
        public override string Name => _myType.Name;

        /// <summary>Gets the type whose members this import exposes.</summary>
        public Type Target => _myType;

        #endregion
    }

    /// <summary>Exposes a single public static method.</summary>
    public sealed class MethodImport : ImportBase
    {

        private readonly MethodInfo _myMethod;

        /// <summary>Creates an import for a specific method. Flee validates it when it joins a context.</summary>
        /// <param name="importMethod">The public static method to expose.</param>
        public MethodImport(MethodInfo importMethod)
        {
            Utility.AssertNotNull(importMethod, "importMethod");
            _myMethod = importMethod;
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
            ValidateMethod(_myMethod, this.Context);
        }

        /// <summary>Adds the method if its name matches and the lookup includes methods.</summary>
        protected override void AddMembers(string memberName, MemberTypes memberType, ICollection<MemberInfo> dest)
        {
            if (string.Equals(memberName, _myMethod.Name, this.Context.Options.MemberStringComparison) == true && (memberType & MemberTypes.Method) != 0 && !dest.Contains(_myMethod))
            {
                dest.Add(_myMethod);
            }
        }

        /// <summary>Adds the method if the requested member kinds include methods.</summary>
        protected override void AddMembers(MemberTypes memberType, ICollection<MemberInfo> dest)
        {
            if ((memberType & MemberTypes.Method) != 0 && !dest.Contains(_myMethod))
            {
                dest.Add(_myMethod);
            }
        }

        internal override bool IsMatch(string name)
        {
            return false;
        }

        internal override Type FindType(string typeName)
        {
            return null;
        }

        /// <summary>Checks whether the other import targets the same method handle.</summary>
        protected override bool EqualsInternal(ImportBase import)
        {
            MethodImport otherSameType = import as MethodImport;
            return (otherSameType != null) && _myMethod.MethodHandle.Equals(otherSameType._myMethod.MethodHandle);
        }

        /// <summary>Gets the imported method name.</summary>
        public override string Name => _myMethod.Name;

        /// <summary>Gets the method represented by this import.</summary>
        public MethodInfo Target => _myMethod;
    }

    /// <summary>Groups imports under a name that expressions can use as a qualifier.</summary>
    public sealed class NamespaceImport : ImportBase, ICollection<ImportBase>
    {
        private readonly string _myNamespace;
        private readonly List<ImportBase> _myImports;

        /// <summary>Creates an empty namespace.</summary>
        /// <param name="importNamespace">The namespace name.</param>
        /// <exception cref="ArgumentException">The name is empty.</exception>
        public NamespaceImport(string importNamespace)
        {
            Utility.AssertNotNull(importNamespace, "importNamespace");
            if (importNamespace.Length == 0)
            {
                string msg = Utility.GetGeneralErrorMessage(GeneralErrorResourceKeys.InvalidNamespaceName);
                throw new ArgumentException(msg);
            }

            _myNamespace = importNamespace;
            _myImports = new List<ImportBase>();
        }

        internal override ImportBase Clone()
        {
            // SetContext rebinds every child, so no child can be shared with the original tree.
            var copy = new NamespaceImport(_myNamespace);
            foreach (var import in _myImports)
            {
                copy.Add(import.Clone());
            }
            return copy;
        }

        internal override void SetContext(ExpressionContext context)
        {
            base.SetContext(context);

            foreach (ImportBase import in _myImports)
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
            foreach (ImportBase import in this.NonContainerImports)
            {
                AddImportMembers(import, memberName, memberType, dest);
            }
        }

        /// <summary>Adds no members because a namespace exposes its contents through child imports.</summary>
        protected override void AddMembers(MemberTypes memberType, ICollection<MemberInfo> dest)
        {
        }

        internal override Type FindType(string typeName)
        {
            foreach (ImportBase import in this.NonContainerImports)
            {
                Type t = import.FindType(typeName);

                if ((t != null))
                {
                    return t;
                }
            }

            return null;
        }

        internal override ImportBase FindImport(string name)
        {
            foreach (ImportBase import in _myImports)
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
            return string.Equals(_myNamespace, name, this.Context.Options.MemberStringComparison);
        }

        private ICollection<ImportBase> NonContainerImports
        {
            get
            {
                List<ImportBase> found = new List<ImportBase>();

                foreach (ImportBase import in _myImports)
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
        protected override bool EqualsInternal(ImportBase import)
        {
            NamespaceImport otherSameType = import as NamespaceImport;
            if (otherSameType == null)
            {
                return false;
            }

            StringComparison comparison = (this.Context ?? otherSameType.Context)?.Options.MemberStringComparison
                ?? StringComparison.OrdinalIgnoreCase;
            return _myNamespace.Equals(otherSameType._myNamespace, comparison);
        }

        /// <summary>Gets whether this import is a container. Always true for a namespace.</summary>
        public override bool IsContainer => true;

        /// <summary>Gets the namespace name.</summary>
        public override string Name => _myNamespace;

        #region "ICollection implementation"

        /// <summary>Appends an import and attaches it to this namespace's context if available.</summary>
        /// <param name="item">The child import to add.</param>
        /// <exception cref="ArgumentException">
        /// The attached context rejects this import or a nested import. Imported types must be
        /// accessible. Methods must be public and static and have an accessible reflected type.
        /// </exception>
        public void Add(ImportBase item)
        {
            Utility.AssertNotNull(item, "item");

            if ((this.Context != null))
            {
                item.SetContext(this.Context);
            }

            _myImports.Add(item);
        }

        /// <summary>Removes all imports from this namespace.</summary>
        public void Clear()
        {
            _myImports.Clear();
        }

        /// <summary>Checks whether this namespace contains an equal child import.</summary>
        /// <param name="item">The import to find.</param>
        /// <returns>True if a matching child exists.</returns>
        public bool Contains(ImportBase item)
        {
            return _myImports.Contains(item);
        }

        /// <summary>Copies the child imports into an array in enumeration order.</summary>
        /// <param name="array">The destination array.</param>
        /// <param name="arrayIndex">The zero-based starting index in the destination.</param>
        public void CopyTo(ImportBase[] array, int arrayIndex)
        {
            _myImports.CopyTo(array, arrayIndex);
        }

        /// <summary>Removes the first matching child import.</summary>
        /// <param name="item">The import to remove.</param>
        /// <returns>True if an import was removed.</returns>
        public bool Remove(ImportBase item)
        {
            return _myImports.Remove(item);
        }

        /// <summary>Enumerates the immediate child imports in insertion order.</summary>
        public override System.Collections.Generic.IEnumerator<ImportBase> GetEnumerator()
        {
            return _myImports.GetEnumerator();
        }

        /// <summary>Gets the number of immediate child imports.</summary>
        public int Count => _myImports.Count;

        /// <summary>Gets whether the namespace is read-only. Always false.</summary>
        public bool IsReadOnly => false;

        #endregion
    }
}
