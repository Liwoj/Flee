// Original Flee notice from Lib/ExpressionElements/Literals/Real/Double.vb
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
using Flee.ExpressionElements.Base.Literals;
using Flee.InternalTypes;
using Flee.PublicTypes;


namespace Flee.ExpressionElements.Literals.Real
{
    internal class DoubleLiteralElement : RealLiteralElement
    {
        private readonly double _myValue;

        private DoubleLiteralElement()
        {
        }

        public DoubleLiteralElement(double value)
        {
            _myValue = value;
        }

        public static DoubleLiteralElement Parse(string image, IServiceProvider services)
        {
            ExpressionParserOptions options = (ExpressionParserOptions)services.GetService(typeof(ExpressionParserOptions));
            DoubleLiteralElement element = new DoubleLiteralElement();

            try
            {
                double value = options.ParseDouble(image);
                if (double.IsInfinity(value))
                {
                    element.OnParseOverflow(image);
                }
                return new DoubleLiteralElement(value);
            }
            catch (OverflowException ex)
            {
                element.OnParseOverflow(image);
                return null;
            }
        }

        public override void Emit(FleeILGenerator ilg, IServiceProvider services)
        {
            ilg.Emit(OpCodes.Ldc_R8, _myValue);
        }

        public override System.Type ResultType => typeof(double);
    }
}
