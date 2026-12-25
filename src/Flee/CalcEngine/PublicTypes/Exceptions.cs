// Original Flee notice from Lib/CalcEngine/PublicTypes/Exceptions.vb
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

using Flee.PublicTypes;

namespace Flee.CalcEngine.PublicTypes
{

    /// <summary>Reports a cycle in the dependencies between expressions.</summary>
    public class CircularReferenceException : System.Exception
    {
        private readonly string _myCircularReferenceSource;

        internal CircularReferenceException()
        {
        }

        internal CircularReferenceException(string circularReferenceSource)
        {
            _myCircularReferenceSource = circularReferenceSource;
        }

        /// <summary>Gets the cycle description, including the expression name when available.</summary>
        public override string Message
        {
            get
            {
                if (_myCircularReferenceSource == null)
                {
                    return "Circular reference detected in calculation engine";
                }
                else
                {
                    return $"Circular reference detected in calculation engine at '{_myCircularReferenceSource}'";
                }
            }
        }
    }

    /// <summary>
    /// Identifies the expression that failed to compile during
    /// <see cref="CalculationEngine.BatchLoad"/>.
    /// </summary>
    /// <remarks>The inner exception is the original <see cref="ExpressionCompileException"/>.</remarks>
    public class BatchLoadCompileException : Exception
    {

        private readonly string _myAtomName;

        private readonly string _myExpressionText;
        internal BatchLoadCompileException(string atomName, string expressionText, ExpressionCompileException innerException) : base(
            $"Batch Load: The expression for atom '{atomName}' could not be compiled", innerException)
        {
            _myAtomName = atomName;
            _myExpressionText = expressionText;
        }

        /// <summary>Gets the name assigned to the failing expression.</summary>
        public string AtomName => _myAtomName;

        /// <summary>Gets the source text that failed to compile.</summary>
        public string ExpressionText => _myExpressionText;
    }

}

