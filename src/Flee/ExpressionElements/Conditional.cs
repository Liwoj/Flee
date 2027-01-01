// Original Flee notice from Lib/ExpressionElements/Conditional.vb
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

internal class ConditionalElement : ExpressionElement
{
    private readonly ExpressionElement _condition;
    private readonly ExpressionElement _whenTrue;
    private readonly ExpressionElement _whenFalse;
    private readonly Type _resultType;

    public ConditionalElement(ExpressionElement condition, ExpressionElement whenTrue, ExpressionElement whenFalse)
    {
        _condition = condition;
        _whenTrue = whenTrue;
        _whenFalse = whenFalse;

        if ((!object.ReferenceEquals(_condition.ResultType, typeof(bool))))
        {
            base.ThrowCompileException(
                CompileErrorResourceKeys.FirstArgNotBoolean,
                CompileExceptionReason.TypeMismatch);
        }

        // The result type is the type that is common to the true/false operands
        if (ImplicitConverter.EmitImplicitConvert(_whenFalse.ResultType, _whenTrue.ResultType, null) == true)
        {
            _resultType = _whenTrue.ResultType;
        }
        else if (ImplicitConverter.EmitImplicitConvert(_whenTrue.ResultType, _whenFalse.ResultType, null) == true)
        {
            _resultType = _whenFalse.ResultType;
        }
        else
        {
            base.ThrowCompileException(
                CompileErrorResourceKeys.NeitherArgIsConvertibleToTheOther,
                CompileExceptionReason.TypeMismatch,
                _whenTrue.ResultType.Name,
                _whenFalse.ResultType.Name);
        }
    }

    public override void Emit(FleeILGenerator ilg, IServiceProvider services)
    {
        EmitConditional(ilg, services);
    }

    private void EmitConditional(FleeILGenerator ilg, IServiceProvider services)
    {
        Label falseLabel = ilg.DefineLabel();
        Label endLabel = ilg.DefineLabel();

        // Emit the condition
        _condition.Emit(ilg, services);

        // On false go to the false operand
        ilg.EmitBranchFalse(falseLabel);

        // Emit the true operand
        _whenTrue.Emit(ilg, services);
        ImplicitConverter.EmitImplicitConvert(_whenTrue.ResultType, _resultType, ilg);

        // Jump to end
        ilg.EmitBranch(endLabel);

        ilg.MarkLabel(falseLabel);

        // Emit the false operand
        _whenFalse.Emit(ilg, services);
        ImplicitConverter.EmitImplicitConvert(_whenFalse.ResultType, _resultType, ilg);
        // Fall through to end
        ilg.MarkLabel(endLabel);
    }

    public override System.Type ResultType => _resultType;
}
