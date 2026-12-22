// Original Flee notice from Lib/InternalTypes/VariableTypes.vb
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

namespace Flee.InternalTypes
{
    internal interface IVariable
    {
        IVariable Clone();
        Type VariableType { get; }
        object ValueAsObject { get; set; }
    }

    internal interface IGenericVariable<T>
    {
        object GetValue();
    }

    internal class DynamicExpressionVariable<T> : IVariable, IGenericVariable<T>
    {
        private IDynamicExpression _myExpression;
        public IVariable Clone()
        {
            DynamicExpressionVariable<T> copy = new DynamicExpressionVariable<T>();
            copy._myExpression = _myExpression;
            return copy;
        }

        public object GetValue()
        {
            return (T)_myExpression.Evaluate();
        }

        public object ValueAsObject
        {
            get { return _myExpression; }
            set { _myExpression = value as IDynamicExpression; }
        }

        public System.Type VariableType => _myExpression.Context.Options.ResultType;
    }

    internal class GenericExpressionVariable<T> : IVariable, IGenericVariable<T>
    {
        private IGenericExpression<T> _myExpression;
        public IVariable Clone()
        {
            GenericExpressionVariable<T> copy = new GenericExpressionVariable<T>();
            copy._myExpression = _myExpression;
            return copy;
        }

        public object GetValue()
        {
            return _myExpression.Evaluate();
        }

        public object ValueAsObject
        {
            get { return _myExpression; }
            set { _myExpression = (IGenericExpression<T>)value; }
        }

        public System.Type VariableType => _myExpression.Context.Options.ResultType;
    }

    internal class GenericVariable<T> : IVariable, IGenericVariable<T>
    {


        public object MyValue;
        public IVariable Clone()
        {
            GenericVariable<T> copy = new GenericVariable<T> { MyValue = MyValue };
            return copy;
        }

        public object GetValue()
        {
            return MyValue;
        }

        public System.Type VariableType => typeof(T);

        public object ValueAsObject
        {
            get { return MyValue; }
            set
            {
                if (value == null)
                {
                    MyValue = default(T);
                }
                else
                {
                    MyValue = value;
                }
            }
        }
    }

}
