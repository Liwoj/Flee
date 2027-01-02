// Original Flee notice from Lib/ExpressionElements/Root.vb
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
using Flee.PublicTypes;
using Flee.Resources;

namespace Flee.ExpressionElements;

internal class RootExpressionElement : ExpressionElement
{
    private readonly ExpressionElement _child;
    private readonly Type _resultType;

    public RootExpressionElement(ExpressionElement child, Type resultType, int expressionLength)
    {
        Span = new Parsing.SourceSpan(1, 1, 0, expressionLength);
        _child = child;
        _resultType = resultType;
        Validate();
    }

    public override void Emit(FleeILGenerator ilg, IServiceProvider services)
    {
        _child.Emit(ilg, services);
        ImplicitConverter.EmitImplicitConvert(_child.ResultType, _resultType, ilg);

        ExpressionOptions options = GetCompilationService<ExpressionOptions>(services);

        if (options.IsGeneric == false)
        {
            ImplicitConverter.EmitImplicitConvert(_resultType, typeof(object), ilg);
        }

        ilg.Emit(OpCodes.Ret);
    }

    private void Validate()
    {
        if (ImplicitConverter.EmitImplicitConvert(_child.ResultType, _resultType, null) == false)
        {
            base.ThrowCompileException(
                CompileErrorResourceKeys.CannotConvertTypeToExpressionResult,
                CompileExceptionReason.TypeMismatch,
                _child.ResultType.Name,
                _resultType.Name);
        }
    }

    public override System.Type ResultType => typeof(object);
}
