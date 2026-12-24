// Original Flee notice from Lib/ExpressionElements/Literals/Integral/Int32.vb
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

using System.Globalization;
using Flee.ExpressionElements.Base.Literals;

using Flee.InternalTypes;


namespace Flee.ExpressionElements.Literals.Integral
{
    internal class Int32LiteralElement : IntegralLiteralElement
    {
        private Int32 _myValue;
        private const string MinValue = "2147483648";
        private readonly bool _myIsMinValue;
        public Int32LiteralElement(Int32 value)
        {
            _myValue = value;
        }

        private Int32LiteralElement()
        {
            _myIsMinValue = true;
        }

        public static Int32LiteralElement TryCreate(string image, bool isHex, bool negated)
        {
            if (!isHex && negated && image == MinValue)
            {
                return new Int32LiteralElement();
            }
            else if (isHex == true)
            {
                Int32 value = default(Int32);

                // Since Int32.TryParse will succeed for a string like 0xFFFFFFFF we have to do some special handling
                if (Int32.TryParse(image, NumberStyles.AllowHexSpecifier, null, out value) == false)
                {
                    return null;
                }
                else if (value >= 0 & value <= Int32.MaxValue)
                {
                    return new Int32LiteralElement(value);
                }
                else
                {
                    return null;
                }
            }
            else
            {
                Int32 value = default(Int32);

                if (Int32.TryParse(image,out value) == true)
                {
                    return new Int32LiteralElement(value);
                }
                else
                {
                    return null;
                }
            }
        }

        public void Negate()
        {
            if (_myIsMinValue == true)
            {
                _myValue = Int32.MinValue;
            }
            else
            {
                _myValue = -_myValue;
            }
        }

        public override void Emit(FleeILGenerator ilg, IServiceProvider services)
        {
            EmitLoad(_myValue, ilg);
        }

        public override System.Type ResultType => typeof(Int32);

        public int Value => _myValue;
    }
}
