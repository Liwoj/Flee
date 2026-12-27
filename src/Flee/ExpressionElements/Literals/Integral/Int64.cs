// Original Flee notice from Lib/ExpressionElements/Literals/Integral/Int64.vb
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

internal class Int64LiteralElement : IntegralLiteralElement
{
    private long _myValue;

    public Int64LiteralElement(long value)
    {
        _myValue = value;
    }

    public static Int64LiteralElement? TryCreate(string image, bool isHex)
    {
        if (isHex == true)
        {
            long value = default(long);

            if (long.TryParse(
                    image,
                    NumberStyles.AllowHexSpecifier,
                    null,
                    out value) == false)
            {
                return null;
            }
            else if (value >= 0 & value <= long.MaxValue)
            {
                return new Int64LiteralElement(value);
            }
            else
            {
                return null;
            }
        }
        else
        {
            long value = default(long);

            if (long.TryParse(image, out value) == true)
            {
                return new Int64LiteralElement(value);
            }
            else
            {
                return null;
            }
        }
    }

    public override void Emit(FleeILGenerator ilg, IServiceProvider services)
    {
        EmitLoad(_myValue, ilg);
    }

    public void Negate()
    {
        _myValue = -_myValue;
    }

    public override System.Type ResultType => typeof(long);

    public long Value => _myValue;
}
