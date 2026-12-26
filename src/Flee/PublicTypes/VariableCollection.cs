// Original Flee notice from Lib/PublicTypes/VariableCollection.vb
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

using Flee.InternalTypes;
using Flee.Resources;
using System.ComponentModel;
using System.Reflection;

namespace Flee.PublicTypes
{
    /// <summary>Stores named, typed variables and resolves variables and functions on demand.</summary>
    /// <remarks>
    /// Define variables before compilation. Subsequent evaluations read their current values.
    /// Creating a variable from a compiled expression makes other expressions evaluate it on demand.
    /// To store the expression object itself, first call <see cref="DefineVariable"/> with
    /// <c>typeof(object)</c>, then assign the expression through the indexer.
    /// <para>
    /// Multiple expressions can share this collection. Synchronize changes to variables and event
    /// subscriptions with all other access, including compilation, cloning and evaluation. When
    /// assigning shared inputs for an evaluation, protect the entire operation from the first
    /// assignment until evaluation completes.
    /// </para>
    /// </remarks>
    public sealed class VariableCollection : IDictionary<string, object>
    {
        private IDictionary<string, IVariable> _myVariables;
        private readonly ExpressionContext _myContext;
        private Dictionary<string, Type>? _myPreResolvedVariableTypes;

        /// <summary>Occurs when Flee needs the type of an undefined variable during name resolution.</summary>
        /// <remarks>
        /// Set <see cref="ResolveVariableTypeEventArgs.VariableType"/> and handle
        /// <see cref="ResolveVariableValue"/> to supply its value.
        /// <para>
        /// A handler can compile another expression on the same thread. Waiting for another thread
        /// to parse an expression or rebuild the parser on this context or one of its clones can
        /// cause a deadlock. Handlers shared across contexts must be safe for concurrent use.
        /// </para>
        /// </remarks>
        public event EventHandler<ResolveVariableTypeEventArgs> ResolveVariableType;

        /// <summary>Occurs when evaluation needs a variable that is absent from the collection.</summary>
        /// <remarks>
        /// Set <see cref="ResolveVariableValueEventArgs.VariableValue"/> to a value compatible with the
        /// type used at compilation.
        /// <para>
        /// Evaluations can invoke the same handler concurrently. Synchronize access to any shared
        /// mutable state the handler uses.
        /// </para>
        /// </remarks>
        public event EventHandler<ResolveVariableValueEventArgs> ResolveVariableValue;

        /// <summary>
        /// Occurs when compilation needs the return type of an unresolved, unqualified function call.
        /// </summary>
        /// <remarks>
        /// Set <see cref="ResolveFunctionEventArgs.ReturnType"/> and handle
        /// <see cref="InvokeFunction"/> to supply the result.
        /// <para>
        /// A handler can compile another expression on the same thread. Waiting for another thread
        /// to parse an expression or rebuild the parser on this context or one of its clones can
        /// cause a deadlock. Handlers shared across contexts must be safe for concurrent use.
        /// </para>
        /// </remarks>
        public event EventHandler<ResolveFunctionEventArgs> ResolveFunction;

        /// <summary>
        /// Occurs when an expression evaluates a function bound through <see cref="ResolveFunction"/>.
        /// </summary>
        /// <remarks>
        /// Set <see cref="InvokeFunctionEventArgs.Result"/> to a value compatible with the declared
        /// return type.
        /// <para>
        /// Evaluations can invoke the same handler concurrently. Synchronize access to any shared
        /// mutable state the handler uses.
        /// </para>
        /// </remarks>
        public event EventHandler<InvokeFunctionEventArgs> InvokeFunction;

        internal VariableCollection(ExpressionContext context)
        {
            _myContext = context;
            this.CreateDictionary();
            this.HookOptions();
        }

        #region "Methods - Non Public"

        private void HookOptions()
        {
            _myContext.Options.CaseSensitiveChanged += OnOptionsCaseSensitiveChanged;
        }

        private void CreateDictionary()
        {
            _myVariables = new Dictionary<string, IVariable>(_myContext.Options.StringComparer);
        }

        private void OnOptionsCaseSensitiveChanged(object sender, EventArgs e)
        {
            this.CreateDictionary();
        }

        internal void Copy(VariableCollection dest)
        {
            foreach (KeyValuePair<string, IVariable> pair in _myVariables)
            {
                IVariable copyVariable = pair.Value.Clone();
                dest._myVariables.Add(pair.Key, copyVariable);
            }
        }

        internal void CopyHandlers(VariableCollection dest)
        {
            dest.ResolveVariableType = this.ResolveVariableType;
            dest.ResolveVariableValue = this.ResolveVariableValue;
            dest.ResolveFunction = this.ResolveFunction;
            dest.InvokeFunction = this.InvokeFunction;
        }

        internal bool TryPreResolveVariableType(string name)
        {
            Type variableType = this.GetVariableTypeInternal(name);
            if (variableType == null)
            {
                return false;
            }

            _myPreResolvedVariableTypes ??= new Dictionary<string, Type>(_myContext.Options.StringComparer);
            _myPreResolvedVariableTypes[name] = variableType;
            return true;
        }

        internal bool TryResolveDynamicVariableType(string name, out Type? variableType)
        {
            if (ResolveVariableType == null)
            {
                variableType = null;
                return false;
            }

            ResolveVariableTypeEventArgs args = new ResolveVariableTypeEventArgs(name);
            ResolveVariableType.Invoke(this, args);
            variableType = args.VariableType;
            return variableType != null;
        }

        internal void ClearPreResolvedVariableTypes()
        {
            _myPreResolvedVariableTypes = null;
        }

        internal void DefineVariableInternal(string name, Type variableType, object variableValue)
        {
            Utility.AssertNotNull(variableType, "variableType");

            if (_myVariables.ContainsKey(name) == true)
            {
                string msg = Utility.GetGeneralErrorMessage(GeneralErrorResourceKeys.VariableWithNameAlreadyDefined, name);
                throw new ArgumentException(msg);
            }

            IVariable v = this.CreateVariable(variableType, variableValue);
            if (variableValue != null)
            {
                v.ValueAsObject = variableValue;
            }
            _myVariables.Add(name, v);
        }

        internal Type GetVariableTypeInternal(string name)
        {
            IVariable value = null;
            bool success = _myVariables.TryGetValue(name, out value);

            if (success == true)
            {
                return value.VariableType;
            }

            if (_myPreResolvedVariableTypes != null &&
                _myPreResolvedVariableTypes.TryGetValue(name, out Type preResolvedType))
            {
                return preResolvedType;
            }

            ResolveVariableTypeEventArgs args = new ResolveVariableTypeEventArgs(name);
            ResolveVariableType?.Invoke(this, args);

            return args.VariableType;
        }

        private IVariable GetVariable(string name, bool throwOnNotFound)
        {
            IVariable value = null;
            bool success = _myVariables.TryGetValue(name, out value);

            if (success == false & throwOnNotFound == true)
            {
                string msg = Utility.GetGeneralErrorMessage(GeneralErrorResourceKeys.UndefinedVariable, name);
                throw new ArgumentException(msg);
            }
            else
            {
                return value;
            }
        }

        private IVariable CreateVariable(Type variableValueType, object variableValue)
        {
            Type variableType = default(Type);

            // Is the variable value an expression?
            IExpression expression = variableValue as IExpression;
            ExpressionOptions options = null;

            if (expression != null)
            {
                options = expression.Context.Options;
                // Get its compiled result type
                variableValueType = expression is ICompiledExpression compiled
                    ? compiled.CompiledResultType
                    : options.ResultType;

                // Create a variable that wraps the expression

                if (options.IsGeneric == false)
                {
                    variableType = typeof(DynamicExpressionVariable<>);
                }
                else
                {
                    variableType = typeof(GenericExpressionVariable<>);
                }
            }
            else
            {
                // Create a variable for a regular value
                _myContext.AssertTypeIsAccessible(variableValueType);
                variableType = typeof(GenericVariable<>);
            }

            // Create the generic variable instance
            variableType = variableType.MakeGenericType(variableValueType);
            IVariable v = (IVariable)Activator.CreateInstance(variableType);

            return v;
        }

        internal Type ResolveOnDemandFunction(string name, Type[] argumentTypes)
        {
            ResolveFunctionEventArgs args = new ResolveFunctionEventArgs(name, argumentTypes);
            ResolveFunction?.Invoke(this, args);
            return args.ReturnType;
        }

        private static T ReturnGenericValue<T>(object value)
        {
            if (value == null)
            {
                return default(T);
            }
            else
            {
                return (T)value;
            }
        }

        internal static void ValidateSetValueType(Type requiredType, object value)
        {
            if (value == null)
            {
                // Can always assign null value
                return;
            }

            ValidateValueType(requiredType, value.GetType());
        }

        internal static void ValidateValueType(Type requiredType, Type valueType)
        {
            if (valueType == null || requiredType.IsAssignableFrom(valueType) == false)
            {
                string valueTypeName = valueType?.Name ?? "null";
                string msg = Utility.GetGeneralErrorMessage(GeneralErrorResourceKeys.VariableValueNotAssignableToType, valueTypeName, requiredType.Name);
                throw new ArgumentException(msg);
            }
        }

        internal static MethodInfo GetVariableLoadMethod(Type variableType)
        {
            MethodInfo mi = typeof(VariableCollection).GetMethod("GetVariableValueInternal", BindingFlags.Public | BindingFlags.Instance);
            mi = mi.MakeGenericMethod(variableType);
            return mi;
        }

        internal static MethodInfo GetFunctionInvokeMethod(Type returnType)
        {
            MethodInfo mi = typeof(VariableCollection).GetMethod("GetFunctionResultInternal", BindingFlags.Public | BindingFlags.Instance);
            mi = mi.MakeGenericMethod(returnType);
            return mi;
        }

        internal static MethodInfo GetVirtualPropertyLoadMethod(Type returnType)
        {
            MethodInfo mi = typeof(VariableCollection).GetMethod(
                "GetVirtualPropertyValueInternal",
                BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance,
                null,
                new[] { typeof(string), typeof(object), typeof(bool) },
                null);
            mi = mi.MakeGenericMethod(returnType);
            return mi;
        }

        private Dictionary<string, object> GetNameValueDictionary()
        {
            Dictionary<string, object> dict = new Dictionary<string, object>();

            foreach (KeyValuePair<string, IVariable> pair in _myVariables)
            {
                dict.Add(pair.Key, pair.Value.ValueAsObject);
            }

            return dict;
        }

        #endregion "Methods - Non Public"

        #region "Methods - Public"

        /// <summary>Gets the declared type of a stored variable without invoking resolution events.</summary>
        /// <param name="name">The variable name.</param>
        /// <returns>
        /// The type established when the variable was defined. For an expression variable, this is
        /// the original expression's compiled result type, even after a compatible replacement.
        /// </returns>
        /// <exception cref="ArgumentException">The variable is undefined.</exception>
        public Type GetVariableType(string name)
        {
            IVariable v = this.GetVariable(name, true);
            return v.VariableType;
        }

        /// <summary>Defines a variable with an explicit type and its default value.</summary>
        /// <param name="name">A new variable name.</param>
        /// <param name="variableType">The type to use when compiling references to the variable.</param>
        /// <exception cref="ArgumentException">The name is already defined or the type is inaccessible.</exception>
        public void DefineVariable(string name, Type variableType)
        {
            this.DefineVariableInternal(name, variableType, null);
        }

        /// <summary>Reads or resolves a variable for generated expression code.</summary>
        /// <typeparam name="T">The type expected by the compiled expression.</typeparam>
        /// <param name="name">The variable name.</param>
        /// <returns>The evaluated value, or the default for <typeparamref name="T"/> if the resolved value is null.</returns>
        public T GetVariableValueInternal<T>(string name)
        {
            if (_myVariables.TryGetValue(name, out IVariable variable))
            {
                if (variable is IGenericVariable<T> generic)
                {
                    return generic.GetValue();
                }

                ValidateValueType(typeof(T), variable.VariableType);
                object value = variable.GetEvaluatedValue();
                ValidateSetValueType(typeof(T), value);
                return ReturnGenericValue<T>(value);
            }

            ResolveVariableValueEventArgs args = new ResolveVariableValueEventArgs(name, typeof(T));
            ResolveVariableValue?.Invoke(this, args);

            ValidateSetValueType(typeof(T), args.VariableValue);
            return ReturnGenericValue<T>(args.VariableValue);
        }

        /// <summary>Reads a property through <see cref="TypeDescriptor"/> for expression evaluation.</summary>
        /// <typeparam name="T">The expected property type.</typeparam>
        /// <param name="name">The property name.</param>
        /// <param name="component">The object supplying the property.</param>
        /// <returns>The property value, or the default for <typeparamref name="T"/> if the value is null.</returns>
        /// <exception cref="ArgumentException">The property is missing or its value has an incompatible type.</exception>
        public T GetVirtualPropertyValueInternal<T>(string name, object component)
        {
            return GetVirtualPropertyValueInternal<T>(name, component, !_myContext.Options.CaseSensitive);
        }

        internal T GetVirtualPropertyValueInternal<T>(string name, object component, bool ignoreCase)
        {
            if (component == null)
            {
                throw new NullReferenceException();
            }

            PropertyDescriptorCollection coll = TypeDescriptor.GetProperties(component);
            PropertyDescriptor? pd = coll.Find(name, ignoreCase);

            if (pd == null)
            {
                throw new ArgumentException($"Property '{name}' was not found on type '{component.GetType().Name}'.", nameof(name));
            }

            object value = pd.GetValue(component);
            ValidateSetValueType(typeof(T), value);
            return ReturnGenericValue<T>(value);
        }

        /// <summary>Invokes an on-demand function for generated expression code.</summary>
        /// <typeparam name="T">The expected return type.</typeparam>
        /// <param name="name">The function name.</param>
        /// <param name="arguments">The evaluated arguments in call order.</param>
        /// <returns>The supplied result, or the default for <typeparamref name="T"/> if the result is null.</returns>
        public T GetFunctionResultInternal<T>(string name, object[] arguments)
        {
            InvokeFunctionEventArgs args = new InvokeFunctionEventArgs(name, arguments);
            if (InvokeFunction != null)
            {
                InvokeFunction(this, args);
            }

            object result = args.Result;
            ValidateSetValueType(typeof(T), result);

            return ReturnGenericValue<T>(result);
        }

        #endregion "Methods - Public"

        #region "IDictionary Implementation"

        private void Add1(System.Collections.Generic.KeyValuePair<string, object> item)
        {
            this.Add(item.Key, item.Value);
        }

        void System.Collections.Generic.ICollection<System.Collections.Generic.KeyValuePair<string, object>>.Add(System.Collections.Generic.KeyValuePair<string, object> item)
        {
            Add1(item);
        }

        /// <summary>Removes all stored variables. Event subscriptions remain in place.</summary>
        public void Clear()
        {
            _myVariables.Clear();
        }

        private bool ContainsPair(KeyValuePair<string, object> item)
        {
            return TryGetValue(item.Key, out object value) && Equals(value, item.Value);
        }

        bool System.Collections.Generic.ICollection<System.Collections.Generic.KeyValuePair<string, object>>.Contains(System.Collections.Generic.KeyValuePair<string, object> item)
        {
            return ContainsPair(item);
        }

        private void CopyTo(System.Collections.Generic.KeyValuePair<string, object>[] array, int arrayIndex)
        {
            Dictionary<string, object> dict = this.GetNameValueDictionary();
            ICollection<KeyValuePair<string, object>> coll = dict;
            coll.CopyTo(array, arrayIndex);
        }

        bool System.Collections.Generic.ICollection<System.Collections.Generic.KeyValuePair<string, object>>.Remove(System.Collections.Generic.KeyValuePair<string, object> item)
        {
            return ContainsPair(item) && Remove(item.Key);
        }

        /// <summary>Defines a variable using the supplied value to determine its type.</summary>
        /// <param name="name">A new variable name.</param>
        /// <param name="value">The initial value or a compiled expression to evaluate on demand.</param>
        /// <remarks>
        /// An expression variable takes the compiled result type. Each read in another formula
        /// evaluates the expression in its own context. Pass its evaluated result to store a single value.
        /// <para>
        /// To register or replace an expression variable, use an expression returned by
        /// <see cref="ExpressionContext.CompileDynamic"/> or <see cref="ExpressionContext.CompileGeneric{TResultType}"/>,
        /// or a clone of one. Custom implementations of <see cref="IExpression"/>, including
        /// decorators, are unsupported. Use the indexer to replace an existing expression.
        /// </para>
        /// </remarks>
        /// <exception cref="ArgumentNullException">The name or value is null.</exception>
        /// <exception cref="ArgumentException">The name is already defined or the value type is inaccessible.</exception>
        public void Add(string name, object value)
        {
            Utility.AssertNotNull(value, "value");
            this.DefineVariableInternal(name, value.GetType(), value);
        }

        /// <summary>Checks whether the collection stores a variable with the specified name.</summary>
        /// <param name="name">The variable name.</param>
        /// <returns>True if the name is present, without consulting resolution events.</returns>
        public bool ContainsKey(string name)
        {
            return _myVariables.ContainsKey(name);
        }

        /// <summary>Removes a stored variable.</summary>
        /// <param name="name">The variable name.</param>
        /// <returns>True if the collection contained the variable.</returns>
        public bool Remove(string name)
        {
            return _myVariables.Remove(name);
        }

        /// <summary>Looks up a stored value without evaluating expressions or raising resolution events.</summary>
        /// <param name="key">The variable name.</param>
        /// <param name="value">The stored value if found, otherwise null.</param>
        /// <returns>True if the variable is defined, even when its value is null.</returns>
        public bool TryGetValue(string key, out object value)
        {
            IVariable v = this.GetVariable(key, false);
            value = v?.ValueAsObject;
            return v != null;
        }

        /// <summary>Enumerates a snapshot of the variable names and their stored values.</summary>
        public System.Collections.Generic.IEnumerator<System.Collections.Generic.KeyValuePair<string, object>> GetEnumerator()
        {
            Dictionary<string, object> dict = this.GetNameValueDictionary();
            return dict.GetEnumerator();
        }

        private System.Collections.IEnumerator GetEnumerator1()
        {
            return this.GetEnumerator();
        }

        System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator()
        {
            return GetEnumerator1();
        }

        /// <summary>Gets the number of stored variables.</summary>
        public int Count => _myVariables.Count;

        /// <summary>Gets whether the collection is read-only. Always false.</summary>
        public bool IsReadOnly => false;

        /// <summary>Gets or sets a stored value, defining the variable if necessary on assignment.</summary>
        /// <param name="name">The variable name.</param>
        /// <remarks>
        /// The getter returns the stored expression itself. A formula reading the same variable
        /// evaluates that expression in its own context.
        /// <para>
        /// When defining or replacing an expression variable, use an expression returned by
        /// <see cref="ExpressionContext.CompileDynamic"/> or <see cref="ExpressionContext.CompileGeneric{TResultType}"/>,
        /// or a clone of one. Custom implementations of <see cref="IExpression"/>, including
        /// decorators, are unsupported. A replacement must be compatible with the original definition.
        /// </para>
        /// <para>
        /// Assigning null to an ordinary variable resets it to the default for its declared type.
        /// New variables and expression variables require a non-null value.
        /// </para>
        /// </remarks>
        /// <exception cref="ArgumentException">The getter cannot find the variable or the new value is incompatible with its definition.</exception>
        /// <exception cref="ArgumentNullException">A new variable or an expression variable is assigned null.</exception>
        public object this[string name]
        {
            get
            {
                IVariable v = this.GetVariable(name, true);
                return v.ValueAsObject;
            }
            set
            {
                IVariable v = null;

                if (_myVariables.TryGetValue(name, out v) == true)
                {
                    v.ValueAsObject = value;
                }
                else
                {
                    this.Add(name, value);
                }
            }
        }

        /// <summary>Gets the names of the stored variables.</summary>
        public System.Collections.Generic.ICollection<string> Keys => _myVariables.Keys;

        /// <summary>Gets a snapshot of the stored values without evaluating expression variables.</summary>
        public System.Collections.Generic.ICollection<object> Values
        {
            get
            {
                Dictionary<string, object> dict = this.GetNameValueDictionary();
                return dict.Values;
            }
        }

        void ICollection<KeyValuePair<string, object>>.CopyTo(KeyValuePair<string, object>[] array, int arrayIndex)
        {
            CopyTo(array, arrayIndex);
        }

        #endregion "IDictionary Implementation"
    }
}
