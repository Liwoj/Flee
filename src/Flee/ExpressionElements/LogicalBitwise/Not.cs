// Original Flee notice from Lib/ExpressionElements/LogicalBitwise/Not.vb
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
using Flee.ExpressionElements.Base;
using Flee.InternalTypes;


namespace Flee.ExpressionElements.LogicalBitwise
{
    internal class NotElement : UnaryElement
    {
        public override void Emit(FleeILGenerator ilg, IServiceProvider services)
        {
            if (object.ReferenceEquals(MyChild.ResultType, typeof(bool)))
            {
                this.EmitLogical(ilg, services);
            }
            else
            {
                MyChild.Emit(ilg, services);
                ilg.Emit(OpCodes.Not);
                EmitNarrowingConversion(ilg, this.ResultType);
            }
        }

        private static void EmitNarrowingConversion(FleeILGenerator ilg, Type resultType)
        {
            switch (Type.GetTypeCode(resultType))
            {
                case TypeCode.Byte:
                    ilg.Emit(OpCodes.Conv_U1);
                    break;
                case TypeCode.SByte:
                    ilg.Emit(OpCodes.Conv_I1);
                    break;
                case TypeCode.Char:
                case TypeCode.UInt16:
                    ilg.Emit(OpCodes.Conv_U2);
                    break;
                case TypeCode.Int16:
                    ilg.Emit(OpCodes.Conv_I2);
                    break;
            }
        }

        private void EmitLogical(FleeILGenerator ilg, IServiceProvider services)
        {
            MyChild.Emit(ilg, services);
            ilg.Emit(OpCodes.Ldc_I4_0);
            ilg.Emit(OpCodes.Ceq);
        }

        protected override System.Type GetResultType(System.Type childType)
        {
            if (object.ReferenceEquals(childType, typeof(bool)))
            {
                return typeof(bool);
            }
            else if (Utility.IsIntegralType(childType) == true)
            {
                return childType;
            }
            else
            {
                return null;
            }
        }
    }
}
