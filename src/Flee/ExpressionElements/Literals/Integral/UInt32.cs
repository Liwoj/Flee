// Original Flee notice from Lib/ExpressionElements/Literals/Integral/UInt32.vb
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

using Flee.ExpressionElements.Base.Literals;
using Flee.InternalTypes;

namespace Flee.ExpressionElements.Literals.Integral
{
    internal class UInt32LiteralElement : IntegralLiteralElement
    {
        private readonly UInt32 _myValue;
        public UInt32LiteralElement(UInt32 value)
        {
            _myValue = value;
        }

        public static UInt32LiteralElement TryCreate(string image, System.Globalization.NumberStyles ns)
        {
            UInt32 value = default(UInt32);
            if (UInt32.TryParse(image, ns, null, out value) == true)
            {
                return new UInt32LiteralElement(value);
            }
            else
            {
                return null;
            }
        }

        public override void Emit(FleeILGenerator ilg, IServiceProvider services)
        {
            EmitLoad(unchecked((int)_myValue), ilg);
        }

        public override System.Type ResultType => typeof(UInt32);
    }
}
