// Original Flee notice from Lib/ExpressionElements/Negate.vb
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

using System.Reflection.Emit;
using System.Reflection;
using Flee.ExpressionElements.Base;
using Flee.InternalTypes;
using Flee.PublicTypes;

namespace Flee.ExpressionElements
{
    internal class NegateElement : UnaryElement
    {
        private MethodInfo? _overloadedOperator;

        public NegateElement()
        {
        }

        protected override System.Type GetResultType(System.Type childType)
        {
            TypeCode tc = Type.GetTypeCode(childType);

            MethodInfo? mi = Utility.GetSimpleOverloadedOperator("UnaryNegation", childType, null);
            if (mi != null && mi.GetParameters().Length == 1)
            {
                _overloadedOperator = mi;
                return mi.ReturnType;
            }

            _overloadedOperator = null;

            if (childType.IsEnum)
            {
                return null;
            }

            switch (tc)
            {
                case TypeCode.Single:
                case TypeCode.Double:
                case TypeCode.Int32:
                case TypeCode.Int64:
                    return childType;
                case TypeCode.UInt32:
                    return typeof(Int64);
                default:
                    return null;
            }
        }

        public override void Emit(FleeILGenerator ilg, IServiceProvider services)
        {
            if (_overloadedOperator != null)
            {
                MyChild.Emit(ilg, services);
                ParameterInfo[] parameters = _overloadedOperator.GetParameters();
                ImplicitConverter.EmitImplicitConvert(MyChild.ResultType, parameters[0].ParameterType, ilg);
                ilg.Emit(OpCodes.Call, _overloadedOperator);
            }
            else
            {
                ExpressionOptions options = (ExpressionOptions)services.GetService(typeof(ExpressionOptions));
                if (options.Checked && (this.ResultType == typeof(int) || this.ResultType == typeof(long)))
                {
                    ilg.Emit(OpCodes.Ldc_I4_0);
                    if (this.ResultType == typeof(long))
                    {
                        ilg.Emit(OpCodes.Conv_I8);
                    }

                    MyChild.Emit(ilg, services);
                    ImplicitConverter.EmitImplicitConvert(MyChild.ResultType, this.ResultType, ilg);
                    ilg.Emit(OpCodes.Sub_Ovf);
                }
                else
                {
                    MyChild.Emit(ilg, services);
                    ImplicitConverter.EmitImplicitConvert(MyChild.ResultType, this.ResultType, ilg);
                    ilg.Emit(OpCodes.Neg);
                }
            }
        }
    }
}
