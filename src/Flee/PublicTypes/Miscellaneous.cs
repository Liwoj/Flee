// Original Flee notice from Lib/PublicTypes/Miscellaneous.vb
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

namespace Flee.PublicTypes
{
    /// <summary>Exposes the text, context and binding information of a compiled expression.</summary>
    /// <remarks>
    /// Use this interface to inspect or clone a compiled expression. For expression variables,
    /// FleeNext supports results of <see cref="ExpressionContext.CompileDynamic"/> and
    /// <see cref="ExpressionContext.CompileGeneric{TResultType}"/> and their clones.
    /// Custom implementations, including decorators around compiled expressions, are unsupported
    /// when registering or replacing an expression variable.
    /// </remarks>
    public interface IExpression
    {
        /// <summary>Copies the expression without recompiling it.</summary>
        /// <returns>An expression with its own context and variable collection.</returns>
        /// <remarks>
        /// The copy reuses the compiled code and retains the same owner, objects held by variables,
        /// dependent expressions and any associated calculation engine. It copies the current event
        /// subscriptions, but the handlers still refer to the same targets.
        /// <para>
        /// For concurrent evaluations with different inputs, prepare one copy per worker and isolate
        /// or synchronize access to any shared mutable state.
        /// </para>
        /// </remarks>
        IExpression Clone();

        /// <summary>Gets the source text used to compile this expression.</summary>
        string Text { get; }

        /// <summary>Gets information collected while binding names in the expression.</summary>
        ExpressionInfo Info { get; }

        /// <summary>
        /// Gets the context used by this expression. Changes to its variables affect subsequent
        /// evaluations.
        /// </summary>
        ExpressionContext Context { get; }

        /// <summary>Gets or sets the instance on which this expression evaluates owner members.</summary>
        /// <remarks>
        /// Replacing the owner affects this expression only. Its type must be assignable to the
        /// original owner type.
        /// </remarks>
        /// <exception cref="ArgumentNullException">The new owner is null.</exception>
        /// <exception cref="ArgumentException">The new owner has an incompatible type.</exception>
        object Owner { get; set; }
    }

    /// <summary>Represents a compiled expression that returns its result as an object.</summary>
    /// <remarks>
    /// Use this interface to evaluate the result of <see cref="ExpressionContext.CompileDynamic"/>
    /// or its clone. For expression variables, use the compiled expression or its clone directly.
    /// Custom implementations and decorators are unsupported. See <see cref="IExpression"/>.
    /// </remarks>
    public interface IDynamicExpression : IExpression
    {
        /// <summary>Evaluates the expression with its current owner and variable values.</summary>
        /// <returns>The result, boxed if it is a value type.</returns>
        /// <remarks>
        /// Multiple threads can evaluate the same Flee expression concurrently if its owner, variables,
        /// event subscriptions and other shared inputs remain unchanged. All code the expression calls,
        /// including owner members, callbacks and dependent expressions, must be safe for concurrent use.
        /// <para>Evaluation reads variable values as needed and takes no snapshot of the inputs.</para>
        /// </remarks>
        object Evaluate();
    }

    /// <summary>Represents a compiled expression with a specified result type.</summary>
    /// <typeparam name="T">The type returned by <see cref="Evaluate"/>.</typeparam>
    /// <remarks>
    /// Use this interface to evaluate the result of <see cref="ExpressionContext.CompileGeneric{TResultType}"/>
    /// or its clone. For expression variables, use the compiled expression or its clone directly.
    /// Custom implementations and decorators are unsupported. See <see cref="IExpression"/>.
    /// </remarks>
    public interface IGenericExpression<T> : IExpression
    {
        /// <summary>Evaluates the expression with its current owner and variable values.</summary>
        /// <returns>The result as <typeparamref name="T"/>.</returns>
        /// <remarks>
        /// Multiple threads can evaluate the same Flee expression concurrently if its owner, variables,
        /// event subscriptions and other shared inputs remain unchanged. All code the expression calls,
        /// including owner members, callbacks and dependent expressions, must be safe for concurrent use.
        /// <para>Evaluation reads variable values as needed and takes no snapshot of the inputs.</para>
        /// </remarks>
        T Evaluate();
    }

    /// <summary>Describes the names bound during expression compilation.</summary>
    public sealed class ExpressionInfo
    {


        private readonly IDictionary<string, object> _myData;
        internal ExpressionInfo(IEqualityComparer<string> comparer)
        {
            _myData = new Dictionary<string, object>
            {
                {"ReferencedVariables", new Dictionary<string, string>(comparer)}
            };
        }

        internal void AddReferencedVariable(string name)
        {
            IDictionary<string, string> dict = (IDictionary<string, string>)_myData["ReferencedVariables"];
            dict[name] = name;
        }

        /// <summary>
        /// Returns the distinct variable and owner field or property names referenced at the start of
        /// member chains.
        /// </summary>
        /// <returns>A new array of names, including variables resolved on demand.</returns>
        public string[] GetReferencedVariables()
        {
            IDictionary<string, string> dict = (IDictionary<string, string>)_myData["ReferencedVariables"];
            string[] arr = new string[dict.Count];
            dict.Keys.CopyTo(arr, 0);
            return arr;
        }
    }

    /// <summary>
    /// Overrides <see cref="ExpressionOptions.OwnerMemberAccess"/> for an individual field, property or
    /// method on the expression owner.
    /// </summary>
    [AttributeUsage(AttributeTargets.Field | AttributeTargets.Method | AttributeTargets.Property, AllowMultiple = false, Inherited = false)]
    public sealed class ExpressionOwnerMemberAccessAttribute : Attribute
    {


        private readonly bool _myAllowAccess;

        /// <summary>Specifies whether expressions can access this member.</summary>
        /// <param name="allowAccess">True to allow access, or false to deny it.</param>
        public ExpressionOwnerMemberAccessAttribute(bool allowAccess)
        {
            _myAllowAccess = allowAccess;
        }

        internal bool AllowAccess => _myAllowAccess;
    }

    /// <summary>
    /// Supplies the name and requested type binding for
    /// <see cref="VariableCollection.ResolveVariableType"/>.
    /// </summary>
    public class ResolveVariableTypeEventArgs : EventArgs
    {
        private readonly string _myName;
        private Type _myType;
        internal ResolveVariableTypeEventArgs(string name)
        {
            this._myName = name;
        }

        /// <summary>Gets the variable name used in the expression.</summary>
        public string VariableName => _myName;

        /// <summary>
        /// Gets or sets the type to use when compiling this variable. Leave it null if the name is
        /// unknown.
        /// </summary>
        public Type VariableType
        {
            get { return _myType; }
            set { _myType = value; }
        }
    }

    /// <summary>
    /// Supplies the name, expected type and value for
    /// <see cref="VariableCollection.ResolveVariableValue"/>.
    /// </summary>
    public class ResolveVariableValueEventArgs : EventArgs
    {
        private readonly string _myName;
        private readonly Type _myType;

        private object MyValue;
        internal ResolveVariableValueEventArgs(string name, Type t)
        {
            _myName = name;
            _myType = t;
        }

        /// <summary>Gets the variable name used in the expression.</summary>
        public string VariableName
        {
            get { return _myName; }
        }

        /// <summary>Gets the type bound to the variable at compilation.</summary>
        public Type VariableType
        {
            get { return _myType; }
        }

        /// <summary>
        /// Gets or sets the value to use for this evaluation. A null value yields the default for
        /// <see cref="VariableType"/>.
        /// </summary>
        public object VariableValue
        {
            get { return MyValue; }
            set { MyValue = value; }
        }
    }

    /// <summary>Describes a function call for <see cref="VariableCollection.ResolveFunction"/>.</summary>
    public class ResolveFunctionEventArgs : EventArgs
    {

        private readonly string MyName;
        private readonly Type[] MyArgumentTypes;

        private Type _myReturnType;
        internal ResolveFunctionEventArgs(string name, Type[] argumentTypes)
        {
            MyName = name;
            MyArgumentTypes = argumentTypes;
        }

        /// <summary>Gets the function name used in the expression.</summary>
        public string FunctionName
        {
            get { return MyName; }
        }

        /// <summary>Gets the compile-time types of the arguments in call order.</summary>
        public Type[] ArgumentTypes
        {
            get { return MyArgumentTypes; }
        }

        /// <summary>
        /// Gets or sets the return type to bind to this call. Leave it null if the function is unknown.
        /// </summary>
        public Type ReturnType
        {
            get { return _myReturnType; }
            set { _myReturnType = value; }
        }
    }

    /// <summary>Supplies the arguments and result for <see cref="VariableCollection.InvokeFunction"/>.</summary>
    public class InvokeFunctionEventArgs : EventArgs
    {

        private readonly string _myName;
        private readonly object[] _myArguments;

        private object _myFunctionResult;
        internal InvokeFunctionEventArgs(string name, object[] arguments)
        {
            _myName = name;
            _myArguments = arguments;
        }

        /// <summary>Gets the name of the function being evaluated.</summary>
        public string FunctionName
        {
            get { return _myName; }
        }

        /// <summary>Gets the evaluated arguments in call order.</summary>
        public object[] Arguments
        {
            get { return _myArguments; }
        }

        /// <summary>
        /// Gets or sets the function result. A null value yields the default for the bound return type.
        /// </summary>
        public object Result
        {
            get { return _myFunctionResult; }
            set { _myFunctionResult = value; }
        }
    }

    /// <summary>Specifies how to interpret real literals without an explicit type suffix.</summary>
    public enum RealLiteralDataType
    {
        /// <summary>Use single-precision floating point (<see cref="float"/>).</summary>
        Single,
        /// <summary>Use double-precision floating point (<see cref="double"/>).</summary>
        Double,
        /// <summary>Use decimal arithmetic (<see cref="decimal"/>).</summary>
        Decimal
    }
}
