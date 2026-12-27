// Original Flee notice from Lib/ExpressionElements/Base/Unary.vb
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

using Flee.PublicTypes;
using Flee.Resources;

namespace Flee.ExpressionElements.Base;

internal abstract class UnaryElement : ExpressionElement
{
    // The analyzer calls SetChild before publishing the unary element.
    protected ExpressionElement MyChild = null!;

    private Type? _myResultType;

    public void SetChild(ExpressionElement child)
    {
        MyChild = child;
        _myResultType = GetResultType(child.ResultType);

        if (_myResultType == null)
        {
            base.ThrowCompileException(
                CompileErrorResourceKeys.OperationNotDefinedForType,
                CompileExceptionReason.TypeMismatch,
                MyChild.ResultType.Name);
        }
    }

    protected abstract Type? GetResultType(Type childType);

    public override System.Type ResultType => _myResultType!;
}
