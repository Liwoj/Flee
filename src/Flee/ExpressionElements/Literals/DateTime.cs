// Original Flee notice from Lib/ExpressionElements/Literals/DateTime.vb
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
using System.Reflection;
using System.Reflection.Emit;
using Flee.ExpressionElements.Base.Literals;
using Flee.InternalTypes;
using Flee.PublicTypes;
using Flee.Resources;

namespace Flee.ExpressionElements.Literals;

internal class DateTimeLiteralElement : LiteralElement
{
    private DateTime _myValue;

    internal DateTimeLiteralElement(DateTime value)
    {
        _myValue = value;
    }

    public DateTimeLiteralElement(string image, ExpressionContext context)
    {
        ExpressionParserOptions options = context.ParserOptions;

        if (DateTime.TryParseExact(
                image,
                options.DateTimeFormat,
                CultureInfo.InvariantCulture,
                DateTimeStyles.None,
                out _myValue) == false)
        {
            base.ThrowCompileException(
                CompileErrorResourceKeys.CannotParseType,
                CompileExceptionReason.InvalidFormat,
                typeof(DateTime).Name);
        }
    }

    public override void Emit(FleeILGenerator ilg, IServiceProvider services)
    {
        int index = ilg.GetTempLocalIndex(typeof(DateTime));

        Utility.EmitLoadLocalAddress(ilg, index);

        LiteralElement.EmitLoad(_myValue.Ticks, ilg);
        LiteralElement.EmitLoad((int)_myValue.Kind, ilg);

        ConstructorInfo ci = typeof(DateTime).GetConstructor(new Type[] { typeof(long), typeof(DateTimeKind) })!;

        ilg.Emit(OpCodes.Call, ci);

        Utility.EmitLoadLocal(ilg, index);
    }

    public override System.Type ResultType => typeof(DateTime);
}
