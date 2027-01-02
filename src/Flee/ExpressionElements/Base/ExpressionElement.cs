// Original Flee notice from Lib/ExpressionElements/Base/ExpressionElement.vb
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

using System.Diagnostics;
using Flee.InternalTypes;
using Flee.Parsing;
using Flee.PublicTypes;
using Flee.Resources;

namespace Flee.ExpressionElements.Base;

internal abstract class ExpressionElement
{
    internal SourceSpan? Span { get; set; }

    internal ExpressionElement()
    {
    }

    /// <summary>
    /// // All expression elements must be able to emit their IL
    /// </summary>
    /// <param name="ilg"></param>
    /// <param name="services"></param>
    public abstract void Emit(FleeILGenerator ilg, IServiceProvider services);

    /// <summary>
    /// All expression elements must expose the Type they evaluate to
    /// </summary>
    public abstract Type ResultType { get; }

    public override string? ToString()
    {
        return Name;
    }

    // Expression<T>.AddServices registers the compilation services before parsing and emission.
    internal static T GetCompilationService<T>(IServiceProvider services) where T : class =>
        (T)services.GetService(typeof(T))!;

    [System.Diagnostics.CodeAnalysis.DoesNotReturn]
    protected void ThrowCompileException(string messageKey, CompileExceptionReason reason, params object[] arguments)
    {
        string messageTemplate = FleeResourceManager.Instance.GetCompileErrorString(messageKey);
        string message = string.Format(messageTemplate, arguments);
        message = string.Concat(Name, ": ", message);
        throw new ExpressionCompileException(message, reason, Span);
    }

    protected void ThrowAmbiguousCallException(Type leftType, Type rightType, object operation)
    {
        ThrowCompileException(
            CompileErrorResourceKeys.AmbiguousOverloadedOperator,
            CompileExceptionReason.AmbiguousMatch,
            leftType.Name,
            rightType.Name,
            operation);
    }

    protected string? Name
    {
        get
        {
            string key = GetType().Name;
            string? value = FleeResourceManager.Instance.GetElementNameString(key);
            Debug.Assert(value != null, $"Element name for '{key}' not in resource file");
            return value;
        }
    }
}
