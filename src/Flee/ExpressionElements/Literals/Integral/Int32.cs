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

namespace Flee.ExpressionElements.Literals.Integral;

internal class Int32LiteralElement : IntegralLiteralElement
{
    private int _myValue;

    public Int32LiteralElement(int value)
    {
        _myValue = value;
    }

    public static Int32LiteralElement? TryCreate(string image, bool isHex)
    {
        if (isHex == true)
        {
            int value = default(int);

            // Since Int32.TryParse will succeed for a string like 0xFFFFFFFF we have to do some special handling
            if (int.TryParse(
                    image,
                    NumberStyles.AllowHexSpecifier,
                    null,
                    out value) == false)
            {
                return null;
            }
            else if (value >= 0 & value <= int.MaxValue)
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
            int value = default(int);

            if (int.TryParse(image, out value) == true)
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
        _myValue = -_myValue;
    }

    public override void Emit(FleeILGenerator ilg, IServiceProvider services)
    {
        EmitLoad(_myValue, ilg);
    }

    public override System.Type ResultType => typeof(int);

    public int Value => _myValue;
}
