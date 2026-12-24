// Original Flee notice from Lib/CalcEngine/InternalTypes/IdentifierAnalyzer.vb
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
// Copyright (c) 2007 Eugene Ciloci

// C# port in mparlak/Flee (2017-04-10). See NOTICE.md for changes in this fork.

using Flee.Parsing;
using Flee.PublicTypes;

namespace Flee.CalcEngine.InternalTypes
{
    internal class IdentifierAnalyzer : Analyzer
    {
        private readonly List<string> _myIdentifiers;
        private readonly Stack<int> _myContextStack;
        private bool _myInFieldPropertyExpression;

        public IdentifierAnalyzer()
        {
            _myIdentifiers = new List<string>();
            _myContextStack = new Stack<int>();
        }

        public override Node Exit(Node node)
        {
            switch (node.Id)
            {
                case (int)ExpressionConstants.IDENTIFIER:
                    this.ExitIdentifier((Token)node);
                    break;
                case (int)ExpressionConstants.FIELD_PROPERTY_EXPRESSION:
                    this.ExitFieldPropertyExpression();
                    break;
                case (int)ExpressionConstants.BASIC_EXPRESSION:
                case (int)ExpressionConstants.IN_TARGET_EXPRESSION:
                case (int)ExpressionConstants.MEMBER_ACCESS_EXPRESSION:
                    if (_myContextStack.Count > 0)
                    {
                        _myContextStack.Pop();
                    }
                    break;
            }

            return node;
        }

        public override void Enter(Node node)
        {
            switch (node.Id)
            {
                case (int)ExpressionConstants.BASIC_EXPRESSION:
                case (int)ExpressionConstants.IN_TARGET_EXPRESSION:
                case (int)ExpressionConstants.MEMBER_ACCESS_EXPRESSION:
                    _myContextStack.Push(node.Id);
                    break;
                case (int)ExpressionConstants.FIELD_PROPERTY_EXPRESSION:
                    this.EnterFieldPropertyExpression();
                    break;
            }
        }

        private void ExitIdentifier(Token node)
        {
            if (_myInFieldPropertyExpression == false)
            {
                return;
            }

            if (_myContextStack.Count > 0 &&
                (_myContextStack.Peek() == (int)ExpressionConstants.BASIC_EXPRESSION ||
                 _myContextStack.Peek() == (int)ExpressionConstants.IN_TARGET_EXPRESSION))
            {
                _myIdentifiers.Add(node.Image);
            }
        }

        private void EnterFieldPropertyExpression()
        {
            _myInFieldPropertyExpression = true;
        }

        private void ExitFieldPropertyExpression()
        {
            _myInFieldPropertyExpression = false;
        }

        public override void Reset()
        {
            _myIdentifiers.Clear();
            _myContextStack.Clear();
            _myInFieldPropertyExpression = false;
        }

        public ICollection<string> GetIdentifiers(ExpressionContext context)
        {
            Dictionary<string, object?> dict = new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase);
            ExpressionImports ei = context.Imports;

            foreach (string identifier in _myIdentifiers)
            {
                // Skip names registered as namespaces
                if (ei.HasNamespace(identifier) == true)
                {
                    continue;
                }
                else if (context.Variables.ContainsKey(identifier) == true)
                {
                    // Identifier is a variable
                    continue;
                }

                // Get only the unique values
                dict[identifier] = null;
            }

            return dict.Keys;
        }
    }
}
