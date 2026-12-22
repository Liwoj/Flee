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

using Flee.CalcEngine.InternalTypes;
using Flee.PublicTypes;

namespace Flee.CalcEngine.PublicTypes
{
    public class SimpleCalcEngine
    {

        #region "Fields"

        private readonly IDictionary<string, IExpression> _myExpressions;

        private ExpressionContext _myContext;
        #endregion

        #region "Constructor"

        public SimpleCalcEngine()
        {
            _myExpressions = new Dictionary<string, IExpression>(StringComparer.OrdinalIgnoreCase);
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
                _myExpressions.Add(expressionName, expression);
            }
        }

        private ExpressionContext ParseAndLink(string expressionName, string expression)
        {
            IdentifierAnalyzer analyzer = Context.ParseIdentifiers(expression);

            ExpressionContext context2 = _myContext.CloneInternal(true);
            this.LinkExpression(expressionName, context2, analyzer);

            // Tell the expression not to clone the context since it's already been cloned
            context2.NoClone = true;

            // Clear our context's variables
            _myContext.Variables.Clear();

            return context2;
        }

        private void LinkExpression(string expressionName, ExpressionContext context, IdentifierAnalyzer analyzer)
        {
            foreach (string identifier in analyzer.GetIdentifiers(context))
            {
                this.LinkIdentifier(identifier, expressionName, context);
            }
        }

        private void LinkIdentifier(string identifier, string expressionName, ExpressionContext context)
        {
            IExpression child = null;

            if (_myExpressions.TryGetValue(identifier, out child) == false)
            {
                string msg = $"Expression '{expressionName}' references unknown name '{identifier}'";
                throw new InvalidOperationException(msg);
            }

            context.Variables.Add(identifier, child);
        }

        #endregion

        #region "Methods - Public"

        public void AddDynamic(string expressionName, string expression)
        {
            ExpressionContext linkedContext = this.ParseAndLink(expressionName, expression);
            IExpression e = linkedContext.CompileDynamic(expression);
            this.AddCompiledExpression(expressionName, e);
        }

        public void AddGeneric<T>(string expressionName, string expression)
        {
            ExpressionContext linkedContext = this.ParseAndLink(expressionName, expression);
            IExpression e = linkedContext.CompileGeneric<T>(expression);
            this.AddCompiledExpression(expressionName, e);
        }

        public void Clear()
        {
            _myExpressions.Clear();
        }

        #endregion

        #region "Properties - Public"
        public IExpression this[string name]
        {
            get
            {
                IExpression e = null;
                _myExpressions.TryGetValue(name, out e);
                return e;
            }
        }

        public ExpressionContext Context
        {
            get { return _myContext; }
            set { _myContext = value; }
        }
        #endregion
    }

}
