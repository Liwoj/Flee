// Original Flee notice from Lib/PublicTypes/ExpressionImports.vb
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

namespace Flee.PublicTypes
{
    /// <summary>Makes static members available to expressions, optionally under a namespace.</summary>
    /// <example>
    /// <code>
    /// var context = new ExpressionContext();
    /// context.Imports.AddType(typeof(Math), "math");
    /// var length = context.CompileGeneric&lt;double&gt;("math.Sqrt(25)");
    /// double result = length.Evaluate(); // 5
    /// </code>
    /// </example>
    public sealed class ExpressionImports
    {

#if NET5_0_OR_GREATER
        private const DynamicallyAccessedMemberTypes BuiltinMembers = DynamicallyAccessedMemberTypes.PublicMethods
            | DynamicallyAccessedMemberTypes.PublicFields | DynamicallyAccessedMemberTypes.PublicProperties;
#endif
        private static Dictionary<string, Type> OurBuiltinTypeMap = CreateBuiltinTypeMap();
        private NamespaceImport MyRootImport;
        private TypeImport MyOwnerImport;

        private ExpressionContext MyContext;
        internal ExpressionImports()
        {
            MyRootImport = new NamespaceImport("true");
        }

        // Keep the dependencies on ImportBuiltinTypes in sync with this map.
        // Resolving a cast target alone should not preserve the imported members.
        private static Dictionary<string, Type> CreateBuiltinTypeMap()
        {
            Dictionary<string, Type> map = new Dictionary<string, Type>(StringComparer.OrdinalIgnoreCase);

            map.Add("boolean", typeof(bool));
            map.Add("byte", typeof(byte));
            map.Add("sbyte", typeof(sbyte));
            map.Add("short", typeof(short));
            map.Add("ushort", typeof(UInt16));
            map.Add("int", typeof(Int32));
            map.Add("uint", typeof(UInt32));
            map.Add("long", typeof(long));
            map.Add("ulong", typeof(ulong));
            map.Add("single", typeof(float));
            map.Add("double", typeof(double));
            map.Add("decimal", typeof(decimal));
            map.Add("char", typeof(char));
            map.Add("object", typeof(object));
            map.Add("string", typeof(string));

            return map;
        }

        #region "Methods - Non public"
        internal void SetContext(ExpressionContext context)
        {
            MyContext = context;
            MyRootImport.SetContext(context);
            MyOwnerImport?.SetContext(context);
        }

        internal ExpressionImports Clone()
        {
            ExpressionImports copy = new ExpressionImports();

            copy.MyRootImport = (NamespaceImport)MyRootImport.Clone();
            if (MyOwnerImport != null)
            {
                copy.MyOwnerImport = (TypeImport)MyOwnerImport.Clone();
            }

            return copy;
        }

        internal void ImportOwner(Type ownerType)
        {
            MyOwnerImport = new TypeImport(ownerType, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static, false);
            MyOwnerImport.SetContext(MyContext);
        }

        internal bool HasNamespace(string ns)
        {
            ImportBase import = MyRootImport.FindImport(ns);
            return import != null && import.IsContainer;
        }

        internal NamespaceImport GetImport(string ns)
        {
            if (ns.Length == 0)
            {
                return MyRootImport;
            }

            NamespaceImport import = MyRootImport.FindImport(ns) as NamespaceImport;

            if (import == null)
            {
                import = new NamespaceImport(ns);
                MyRootImport.Add(import);
            }

            return import;
        }

        internal MemberInfo[] FindOwnerMembers(string memberName, System.Reflection.MemberTypes memberType)
        {
            return MyOwnerImport.FindMembers(memberName, memberType);
        }

        internal Type FindType(string[] typeNameParts)
        {
            string[] namespaces = new string[typeNameParts.Length - 1];
            string typeName = typeNameParts[typeNameParts.Length - 1];

            System.Array.Copy(typeNameParts, namespaces, namespaces.Length);
            ImportBase currentImport = MyRootImport;

            foreach (string ns in namespaces)
            {
                currentImport = currentImport.FindImport(ns);
                if (currentImport == null)
                {
                    break; // TODO: might not be correct. Was : Exit For
                }
            }

            return currentImport?.FindType(typeName);
        }

        static internal Type GetBuiltinType(string name)
        {
            Type t = null;

            if (OurBuiltinTypeMap.TryGetValue(name, out t) == true)
            {
                return t;
            }
            else
            {
                return null;
            }
        }
        #endregion

        #region "Methods - Public"

        /// <summary>Imports the public static members of a type under the specified namespace.</summary>
        /// <param name="t">The type to import.</param>
        /// <param name="ns">The qualifier to use in expressions, or an empty string for unqualified access.</param>
        /// <exception cref="ArgumentException">The type is inaccessible to this context.</exception>
        public void AddType(Type t, string ns)
        {
            Utility.AssertNotNull(t, "t");
            Utility.AssertNotNull(ns, "namespace");

            MyContext.AssertTypeIsAccessible(t);

            NamespaceImport import = this.GetImport(ns);
            import.Add(new TypeImport(t, BindingFlags.Public | BindingFlags.Static, false));
        }

        /// <summary>
        /// Imports public static members for use without a qualifier, such as <c>Sqrt(25)</c> after
        /// importing <see cref="Math"/>.
        /// </summary>
        /// <param name="t">The type to import.</param>
        /// <exception cref="ArgumentException">The type is inaccessible to this context.</exception>
        public void AddType(Type t)
        {
            this.AddType(t, string.Empty);
        }

        /// <summary>Imports a public static method by name using a case-insensitive lookup.</summary>
        /// <param name="methodName">The method name.</param>
        /// <param name="t">The type to search.</param>
        /// <param name="ns">The qualifier to use, or an empty string for unqualified access.</param>
        /// <exception cref="ArgumentException">No public static method matches or the type is inaccessible.</exception>
        /// <exception cref="AmbiguousMatchException">Multiple methods match. Use <see cref="AddMethod(MethodInfo, string)"/> to select an overload.</exception>
        public void AddMethod(string methodName, Type t, string ns)
        {
            Utility.AssertNotNull(methodName, "methodName");
            Utility.AssertNotNull(t, "t");
            Utility.AssertNotNull(ns, "namespace");

            MethodInfo mi = t.GetMethod(methodName, BindingFlags.Public | BindingFlags.Static | BindingFlags.IgnoreCase);

            if (mi == null)
            {
                string msg = Utility.GetGeneralErrorMessage(GeneralErrorResourceKeys.CouldNotFindPublicStaticMethodOnType, methodName, t.Name);
                throw new ArgumentException(msg);
            }

            this.AddMethod(mi, ns);
        }

        /// <summary>Imports a specific public static method or overload.</summary>
        /// <param name="mi">The method to import.</param>
        /// <param name="ns">The qualifier to use, or an empty string for unqualified access.</param>
        /// <exception cref="ArgumentException">The method is not public and static or lacks an accessible reflected type.</exception>
        public void AddMethod(MethodInfo mi, string ns)
        {
            Utility.AssertNotNull(mi, "mi");
            Utility.AssertNotNull(ns, "namespace");

            MethodImport.ValidateMethod(mi, MyContext);

            NamespaceImport import = this.GetImport(ns);
            import.Add(new MethodImport(mi));
        }

        /// <summary>
        /// Imports the public static members of built-in types under their expression names, such as
        /// <c>int.MaxValue</c>.
        /// </summary>
        /// <remarks>
        /// In trimmed applications targeting .NET 5 or later, calling this method preserves public
        /// methods, fields and properties of the built-in types. Ordinary numeric casts and decimal
        /// arithmetic work without this import. Preserve members of separately imported types
        /// that are accessed only through expression text.
        /// </remarks>
#if NET5_0_OR_GREATER
        [DynamicDependency(BuiltinMembers, typeof(bool))]
        [DynamicDependency(BuiltinMembers, typeof(byte))]
        [DynamicDependency(BuiltinMembers, typeof(sbyte))]
        [DynamicDependency(BuiltinMembers, typeof(short))]
        [DynamicDependency(BuiltinMembers, typeof(ushort))]
        [DynamicDependency(BuiltinMembers, typeof(int))]
        [DynamicDependency(BuiltinMembers, typeof(uint))]
        [DynamicDependency(BuiltinMembers, typeof(long))]
        [DynamicDependency(BuiltinMembers, typeof(ulong))]
        [DynamicDependency(BuiltinMembers, typeof(float))]
        [DynamicDependency(BuiltinMembers, typeof(double))]
        [DynamicDependency(BuiltinMembers, typeof(decimal))]
        [DynamicDependency(BuiltinMembers, typeof(char))]
        [DynamicDependency(BuiltinMembers, typeof(object))]
        [DynamicDependency(BuiltinMembers, typeof(string))]
#endif
        public void ImportBuiltinTypes()
        {
            foreach (KeyValuePair<string, Type> pair in OurBuiltinTypeMap)
            {
                this.AddType(pair.Value, pair.Key);
            }
        }
        #endregion

        #region "Properties - Public"

        /// <summary>
        /// Gets the root of the import tree. Add or remove entries here to customize name resolution.
        /// </summary>
        public NamespaceImport RootImport => MyRootImport;

        #endregion
    }
}
