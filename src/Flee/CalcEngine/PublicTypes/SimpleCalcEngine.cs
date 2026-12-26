// Original Flee notice from Lib/CalcEngine/PublicTypes/SimpleCalcEngine.vb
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
using Flee.CalcEngine.InternalTypes;
using Flee.ExpressionElements.Base;
using Flee.InternalTypes;
using Flee.PublicTypes;

namespace Flee.CalcEngine.PublicTypes
{
    /// <summary>Links named expressions so that one expression can evaluate another on demand.</summary>
    /// <remarks>
    /// Add referenced expressions first. Each successful addition copies the context's variables into
    /// the new expression and clears them from <see cref="Context"/>.
    /// <para>
    /// Synchronize access while configuring or replacing <see cref="Context"/> and while adding or
    /// clearing expressions. Treat setting variables and calling <see cref="AddDynamic"/> or
    /// <see cref="AddGeneric{T}"/> as a single operation.
    /// </para>
    /// <para>
    /// Once the graph is built, you can evaluate its expressions concurrently if shared inputs
    /// remain unchanged and all code invoked throughout the graph is safe for concurrent use.
    /// See <see cref="IDynamicExpression.Evaluate"/> and <see cref="IGenericExpression{T}.Evaluate"/>.
    /// </para>
    /// </remarks>
    public class SimpleCalcEngine
    {

        #region "Fields"

        private readonly IDictionary<string, KeyValuePair<string, IExpression>> _myExpressions;

        private ExpressionContext _myContext;
        #endregion

        #region "Constructor"

        /// <summary>Creates an empty engine with a new expression context.</summary>
        public SimpleCalcEngine()
        {
            _myExpressions = new Dictionary<string, KeyValuePair<string, IExpression>>(StringComparer.OrdinalIgnoreCase);
            _myContext = new ExpressionContext();
        }

        #endregion

        #region "Methods - Private"

        private void AddCompiledExpression(string expressionName, IExpression expression)
        {
            if (_myExpressions.ContainsKey(expressionName) == true)
            {
                throw new InvalidOperationException($"The calc engine already contains an expression named '{expressionName}'");
            }
            else
            {
                _myExpressions.Add(expressionName, new KeyValuePair<string, IExpression>(expressionName, expression));
                _myContext.Variables.Clear();
            }
        }

        private ExpressionContext ParseAndLink(string expressionName, string expression)
        {
            ExpressionContext context2 = _myContext.CloneInternal(true);
            context2.Options.SetOwnerType(context2.ExpressionOwner.GetType());
            context2.Imports.ImportOwner(context2.Options.OwnerType);
            ICollection<string> identifiers = Context.ParseIdentifiers(expression, context2);
            this.LinkExpression(expressionName, context2, identifiers);

            // Tell the expression not to clone the context since it's already been cloned
            context2.NoClone = true;

            return context2;
        }

        private void LinkExpression(string expressionName, ExpressionContext context, ICollection<string> identifiers)
        {
            foreach (string identifier in identifiers)
            {
                this.LinkIdentifier(identifier, expressionName, context);
            }
        }

        private void LinkIdentifier(string identifier, string expressionName, ExpressionContext context)
        {
            if (TryGetLinkedExpression(identifier, context.Options.CaseSensitive, out IExpression child) == false)
            {
                if (IsResolvableIdentifier(identifier, context))
                {
                    return;
                }

                string msg = $"Expression '{expressionName}' references unknown name '{identifier}'";
                throw new InvalidOperationException(msg);
            }

            context.Variables.Add(identifier, child);
        }

        private bool TryGetLinkedExpression(string identifier, bool caseSensitive, out IExpression expression)
        {
            if (_myExpressions.TryGetValue(identifier, out KeyValuePair<string, IExpression> entry) &&
                (!caseSensitive || string.Equals(entry.Key, identifier, StringComparison.Ordinal)))
            {
                expression = entry.Value;
                return true;
            }

            expression = null;
            return false;
        }

        private static bool IsResolvableIdentifier(string identifier, ExpressionContext context)
        {
            MemberInfo[] ownerMembers = context.Imports.FindOwnerMembers(identifier, MemberTypes.Field | MemberTypes.Property);
            foreach (MemberInfo member in ownerMembers)
            {
                if (MemberElement.IsMemberAccessible(member, context.Options))
                {
                    return true;
                }
            }

            MemberInfo[] rootMembers = context.Imports.RootImport.FindMembers(identifier, MemberTypes.Field | MemberTypes.Property);
            foreach (MemberInfo member in rootMembers)
            {
                if (MemberElement.IsMemberAccessible(member, context.Options))
                {
                    return true;
                }
            }

            return context.Variables.TryPreResolveVariableType(identifier);
        }

        #endregion

        #region "Methods - Public"

        /// <summary>
        /// Compiles and registers an <see cref="IDynamicExpression"/> and clears the context's
        /// variables on success.
        /// </summary>
        /// <param name="expressionName">A unique name for the expression.</param>
        /// <param name="expression">The expression text.</param>
        /// <exception cref="InvalidOperationException">The name already exists or a referenced identifier is unknown.</exception>
        /// <exception cref="ExpressionCompileException">The expression could not be compiled.</exception>
        public void AddDynamic(string expressionName, string expression)
        {
            ExpressionContext linkedContext = this.ParseAndLink(expressionName, expression);
            IExpression e;
            try
            {
                e = linkedContext.CompileDynamic(expression);
            }
            finally
            {
                linkedContext.Variables.ClearPreResolvedVariableTypes();
            }

            this.AddCompiledExpression(expressionName, e);
        }

        /// <summary>
        /// Compiles and registers an <see cref="IGenericExpression{T}"/> and clears the context's
        /// variables on success.
        /// </summary>
        /// <typeparam name="T">The required result type.</typeparam>
        /// <param name="expressionName">A unique name for the expression.</param>
        /// <param name="expression">The expression text.</param>
        /// <exception cref="InvalidOperationException">The name already exists or a referenced identifier is unknown.</exception>
        /// <exception cref="ExpressionCompileException">The expression could not be compiled.</exception>
        public void AddGeneric<T>(string expressionName, string expression)
        {
            ExpressionContext linkedContext = this.ParseAndLink(expressionName, expression);
            IExpression e;
            try
            {
                e = linkedContext.CompileGeneric<T>(expression);
            }
            finally
            {
                linkedContext.Variables.ClearPreResolvedVariableTypes();
            }

            this.AddCompiledExpression(expressionName, e);
        }

        /// <summary>Removes all registered expressions, retaining the current context.</summary>
        public void Clear()
        {
            _myExpressions.Clear();
        }

        #endregion

        #region "Properties - Public"

        /// <summary>Gets a compiled expression by name, or null if the name is unknown.</summary>
        /// <param name="name">The registered name, ignoring case.</param>
        public IExpression this[string name]
        {
            get
            {
                return _myExpressions.TryGetValue(name, out KeyValuePair<string, IExpression> entry) ? entry.Value : null;
            }
        }

        /// <summary>Gets or sets the context used to compile subsequent expressions.</summary>
        public ExpressionContext Context
        {
            get { return _myContext; }
            set
            {
                Utility.AssertNotNull(value, "value");
                _myContext = value;
            }
        }
        #endregion
    }

}
