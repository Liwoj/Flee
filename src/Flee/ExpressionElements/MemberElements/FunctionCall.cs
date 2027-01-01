// Original Flee notice from Lib/ExpressionElements/MemberElements/FunctionCall.vb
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
using System.Reflection;
using System.Reflection.Emit;
using Flee.ExpressionElements.Base;
using Flee.ExpressionElements.Base.Literals;
using Flee.InternalTypes;
using Flee.PublicTypes;
using Flee.Resources;

namespace Flee.ExpressionElements.MemberElements;

/// <summary>Represents a function call in an expression.</summary>
internal class FunctionCallElement : NamedMemberElement
{
    private readonly ArgumentList _arguments;
    private readonly ICollection<MethodInfo>? _methods;
    private CustomMethodInfo? _targetMethodInfo;

    private Type? _onDemandFunctionReturnType;

    // Successful resolution selects a method unless this is an on-demand function.
    private CustomMethodInfo BoundMethod => _targetMethodInfo!;

    public FunctionCallElement(string name, ArgumentList arguments)
        : base(name)
    {
        _arguments = arguments;
    }

    internal FunctionCallElement(string name, ICollection<MethodInfo> methods, ArgumentList arguments)
        : base(name)
    {
        _arguments = arguments;
        _methods = methods;
    }

    protected override void ResolveInternal()
    {
        // Get the types of our arguments
        Type[] argTypes = _arguments.GetArgumentTypes();
        // Find all methods with our name on the type
        ICollection<MethodInfo>? methods = _methods;

        if (methods == null)
        {
            // Convert member info to method info
            MemberInfo[] arr = GetMembers(MemberTypes.Method);
            var arr2 = new MethodInfo[arr.Length];
            Array.Copy(arr, arr2, arr.Length);
            methods = arr2;
        }

        if (methods.Count > 0)
        {
            // More than one method exists with this name
            BindToMethod(methods, Previous, argTypes);
            return;
        }

        // No methods with this name exist; try to bind to an on-demand function
        if (Previous == null && Import == null)
        {
            _onDemandFunctionReturnType = Context.Variables.ResolveOnDemandFunction(MemberName, argTypes);
        }

        if (_onDemandFunctionReturnType == null)
        {
            // Failed to bind to a function
            ThrowFunctionNotFoundException(Previous);
        }
    }

    private void ThrowFunctionNotFoundException(MemberElement? previous)
    {
        if (previous == null)
        {
            base.ThrowCompileException(
                CompileErrorResourceKeys.UndefinedFunction,
                CompileExceptionReason.UndefinedName,
                MemberName,
                _arguments);
        }
        else
        {
            base.ThrowCompileException(
                CompileErrorResourceKeys.UndefinedFunctionOnType,
                CompileExceptionReason.UndefinedName,
                MemberName,
                _arguments,
                previous.TargetType.Name);
        }
    }

    private void ThrowNoAccessibleMethodsException(MemberElement? previous)
    {
        if (previous == null)
        {
            base.ThrowCompileException(
                CompileErrorResourceKeys.NoAccessibleMatches,
                CompileExceptionReason.AccessDenied,
                MemberName,
                _arguments);
        }
        else
        {
            base.ThrowCompileException(
                CompileErrorResourceKeys.NoAccessibleMatchesOnType,
                CompileExceptionReason.AccessDenied,
                MemberName,
                _arguments,
                previous.TargetType.Name);
        }
    }

    private void ThrowAmbiguousMethodCallException()
    {
        base.ThrowCompileException(
            CompileErrorResourceKeys.AmbiguousCallOfFunction,
            CompileExceptionReason.AmbiguousMatch,
            MemberName,
            _arguments);
    }

    /// <summary>
    /// Try to find a match from a set of methods
    /// </summary>
    /// <param name="methods"></param>
    /// <param name="previous"></param>
    /// <param name="argTypes"></param>
    private void BindToMethod(ICollection<MethodInfo> methods, MemberElement? previous, Type[] argTypes)
    {
        var customInfos = new List<CustomMethodInfo>();

        // Wrap the MethodInfos in our custom class
        foreach (MethodInfo mi in methods)
        {
            var cmi = new CustomMethodInfo(mi);
            customInfos.Add(cmi);
        }

        // Discard any methods that cannot qualify as overloads
        CustomMethodInfo[] arr = customInfos.ToArray();
        customInfos.Clear();

        // Qualified static calls (Previous == null && Import != null) and default-owner
        // contexts (where ExpressionOwner is the internal DefaultExpressionOwner placeholder)
        // do not have a user-supplied receiver for unqualified extension-method binding.
        bool allowExtensionMethod = Previous != null ||
                                    (Import == null &&
                                     Context.ExpressionOwner != null &&
                                     Context.ExpressionOwner.GetType() != typeof(DefaultExpressionOwner));

        foreach (CustomMethodInfo cmi in arr)
        {
            if (cmi.IsMatch(
                    argTypes,
                    Previous,
                    Context,
                    allowExtensionMethod) == true)
            {
                customInfos.Add(cmi);
            }
        }

        if (customInfos.Count == 0)
        {
            // We have no methods that can qualify as overloads; throw exception
            ThrowFunctionNotFoundException(previous);
        }
        else
        {
            // At least one method matches our criteria; do our custom overload resolution
            ResolveOverloads(customInfos.ToArray(), previous, argTypes);
        }
    }

    /// <summary>
    /// Find the best match from a set of overloaded methods
    /// </summary>
    /// <param name="infos"></param>
    /// <param name="previous"></param>
    /// <param name="argTypes"></param>
    private void ResolveOverloads(CustomMethodInfo[] infos, MemberElement? previous, Type[] argTypes)
    {
        // Compute a score for each candidate
        foreach (CustomMethodInfo cmi in infos)
        {
            cmi.ComputeScore(argTypes);
        }

        // Sort array from best to worst matches
        Array.Sort<CustomMethodInfo>(infos);

        // Discard any matches that aren't accessible
        infos = GetAccessibleInfos(infos);

        // No accessible methods left
        if (infos.Length == 0)
        {
            ThrowNoAccessibleMethodsException(previous);
        }

        // When invoked through an instance receiver (previous != null), static methods on the
        // receiver type are not applicable and would later fail NamedMemberElement.Validate().
        // Filter them out whenever at least one instance or extension candidate is available,
        // while leaving static-only matches intact so Validate() preserves its diagnostic.
        if (previous != null)
        {
            CustomMethodInfo[] instanceOrExtensionInfos = Array.FindAll(
                infos,
                cmi => !cmi.Target.IsStatic || cmi.IsExtensionMethod);
            if (instanceOrExtensionInfos.Length > 0)
            {
                infos = instanceOrExtensionInfos;
            }
        }

        // Following C# overload resolution rules, any applicable accessible non-extension
        // method takes precedence over extension methods. This runs after GetAccessibleInfos
        // and the instance-receiver static filter so inaccessible or static-on-instance
        // methods do not shadow accessible extension methods.
        CustomMethodInfo[] nonExtensionInfos = Array.FindAll(infos, cmi => cmi.IsExtensionMethod == false);
        if (nonExtensionInfos.Length > 0)
        {
            infos = nonExtensionInfos;
        }

        // Handle case where we have more than one match with the same score
        DetectAmbiguousMatches(infos);

        // If we get here, then there is only one best match
        _targetMethodInfo = infos[0];
    }

    private CustomMethodInfo[] GetAccessibleInfos(CustomMethodInfo[] infos)
    {
        var accessible = new List<CustomMethodInfo>();

        foreach (CustomMethodInfo cmi in infos)
        {
            if (cmi.IsAccessible(this) == true)
            {
                accessible.Add(cmi);
            }
        }

        return accessible.ToArray();
    }

    /// <summary>
    ///  Handle case where we have overloads with the same score
    /// </summary>
    /// <param name="infos"></param>
    private void DetectAmbiguousMatches(CustomMethodInfo[] infos)
    {
        var sameScores = new List<CustomMethodInfo>();
        CustomMethodInfo first = infos[0];

        // Find all matches with the same score as the best match
        foreach (CustomMethodInfo cmi in infos)
        {
            if (((IEquatable<CustomMethodInfo>)cmi).Equals(first) == true)
            {
                sameScores.Add(cmi);
            }
        }

        // More than one accessible match with the same score exists
        if (sameScores.Count > 1)
        {
            ThrowAmbiguousMethodCallException();
        }
    }

    protected override void Validate()
    {
        base.Validate();

        Type returnType = _onDemandFunctionReturnType ?? Method.ReturnType;

        // Any function reference in an expression must return a value
        if (object.ReferenceEquals(returnType, typeof(void)))
        {
            base.ThrowCompileException(
                CompileErrorResourceKeys.FunctionHasNoReturnValue,
                CompileExceptionReason.FunctionHasNoReturnValue,
                MemberName);
        }
    }

    public override void Emit(FleeILGenerator ilg, IServiceProvider services)
    {
        base.Emit(ilg, services);

        ExpressionElement[] elements = _arguments.ToArray();

        // If we are an on-demand function, then emit that and exit
        if ((_onDemandFunctionReturnType != null))
        {
            EmitOnDemandFunction(elements, ilg, services, _onDemandFunctionReturnType);
            return;
        }

        bool isOwnerMember = Options.IsOwnerType(Method.ReflectedType);

        // Load the owner if required
        if (Previous == null && isOwnerMember == true && IsStatic == false)
        {
            EmitLoadOwner(ilg);
        }

        EmitFunctionCall(NextRequiresAddress, ilg, services);
    }

    private void EmitOnDemandFunction(
        ExpressionElement[] elements,
        FleeILGenerator ilg,
        IServiceProvider services,
        Type returnType)
    {
        // Load the variable collection
        EmitLoadVariables(ilg);
        // Load the function name
        ilg.Emit(OpCodes.Ldstr, MemberName);
        // Load the arguments array
        EmitElementArrayLoad(
            elements,
            typeof(object),
            ilg,
            services);

        // Call the function to get the result
        MethodInfo mi = VariableCollection.GetFunctionInvokeMethod(returnType);

        EmitMethodCall(mi, ilg);
    }

    // Emit the arguments to a paramArray method call (regular or extension method)
    private void EmitParamArrayArguments(
        int fixedCount,
        Type elementType,
        ParameterInfo[] parameters,
        ExpressionElement[] elements,
        FleeILGenerator ilg,
        IServiceProvider services)
    {
        int fixedParamOffset = 0;
        if (BoundMethod.IsExtensionMethod)
        {
            EmitExtensionReceiver(parameters[0], ilg);
            fixedParamOffset = 1;
        }

        // Get the fixed parameters (skipping the extension receiver when present)
        var fixedParameters = new ParameterInfo[fixedCount];
        Array.Copy(
            parameters,
            fixedParamOffset,
            fixedParameters,
            0,
            fixedParameters.Length);

        // Get the corresponding fixed arguments
        var fixedElements = new ExpressionElement[fixedCount];
        Array.Copy(elements, fixedElements, fixedElements.Length);

        // Emit the fixed arguments
        EmitRegularFunctionInternal(
            fixedParameters,
            fixedElements,
            ilg,
            services);

        // Get the paramArray arguments
        var paramArrayElements = new ExpressionElement[elements.Length - fixedElements.Length];
        Array.Copy(
            elements,
            fixedElements.Length,
            paramArrayElements,
            0,
            paramArrayElements.Length);

        // Emit them into an array
        EmitElementArrayLoad(
            paramArrayElements,
            elementType,
            ilg,
            services);
    }

    /// <summary>
    /// Emit elements into an array
    /// </summary>
    /// <param name="elements"></param>
    /// <param name="arrayElementType"></param>
    /// <param name="ilg"></param>
    /// <param name="services"></param>
    private static void EmitElementArrayLoad(
        ExpressionElement[] elements,
        Type arrayElementType,
        FleeILGenerator ilg,
        IServiceProvider services)
    {
        // Load the array length
        LiteralElement.EmitLoad(elements.Length, ilg);

        // Create the array
        ilg.Emit(OpCodes.Newarr, arrayElementType);

        // Store the new array in a unique local and remember the index
        LocalBuilder local = ilg.DeclareLocal(arrayElementType.MakeArrayType());
        int arrayLocalIndex = local.LocalIndex;
        Utility.EmitStoreLocal(ilg, arrayLocalIndex);

        for (int i = 0; i <= elements.Length - 1; i++)
        {
            // Load the array
            Utility.EmitLoadLocal(ilg, arrayLocalIndex);
            // Load the index
            LiteralElement.EmitLoad(i, ilg);
            // Emit the element (with any required conversions)
            ExpressionElement element = elements[i];
            element.Emit(ilg, services);
            ImplicitConverter.EmitImplicitConvert(element.ResultType, arrayElementType, ilg);
            // Store it into the array
            Utility.EmitArrayStore(ilg, arrayElementType);
        }

        // Load the array
        Utility.EmitLoadLocal(ilg, arrayLocalIndex);
    }

    public void EmitFunctionCall(bool nextRequiresAddress, FleeILGenerator ilg, IServiceProvider services)
    {
        ParameterInfo[] parameters = Method.GetParameters();
        ExpressionElement[] elements = _arguments.ToArray();

        // Emit either a regular or paramArray call
        if (BoundMethod.ExpandedArguments is { } arguments)
        {
            EmitParamArrayArguments(
                arguments.Fixed.Length,
                arguments.ElementType,
                parameters,
                elements,
                ilg,
                services);
        }
        else if (BoundMethod.IsExtensionMethod)
        {
            EmitExtensionFunctionInternal(
                parameters,
                elements,
                ilg,
                services);
        }
        else
        {
            EmitRegularFunctionInternal(
                parameters,
                elements,
                ilg,
                services);
        }

        MemberElement.EmitMethodCall(
            ResultType,
            nextRequiresAddress,
            Method,
            ilg);
    }

    private void EmitExtensionReceiver(ParameterInfo receiverParameter, FleeILGenerator ilg)
    {
        Type receiverType;
        if (Previous == null)
        {
            EmitLoadOwner(ilg);
            receiverType = Options.OwnerType;
        }
        else
        {
            receiverType = Previous.TargetType;
        }

        ImplicitConverter.EmitRequiredImplicitConvert(
            receiverType,
            receiverParameter.ParameterType,
            ilg,
            "extension method receiver");
    }

    private void EmitExtensionFunctionInternal(
        ParameterInfo[] parameters,
        ExpressionElement[] elements,
        FleeILGenerator ilg,
        IServiceProvider services)
    {
        Debug.Assert(parameters.Length == elements.Length + 1, "argument count mismatch");
        EmitExtensionReceiver(parameters[0], ilg);

        //Emit each element and any required conversions to the actual parameter type
        for (int i = 1; i <= parameters.Length - 1; i++)
        {
            ExpressionElement element = elements[i - 1];
            ParameterInfo pi = parameters[i];
            element.Emit(ilg, services);
            ImplicitConverter.EmitRequiredImplicitConvert(
                element.ResultType,
                pi.ParameterType,
                ilg,
                "extension method argument");
        }
    }

    /// <summary>
    ///  Emit the arguments to a regular method call
    /// </summary>
    /// <param name="parameters"></param>
    /// <param name="elements"></param>
    /// <param name="ilg"></param>
    /// <param name="services"></param>
    private void EmitRegularFunctionInternal(
        ParameterInfo[] parameters,
        ExpressionElement[] elements,
        FleeILGenerator ilg,
        IServiceProvider services)
    {
        Debug.Assert(parameters.Length == elements.Length, "argument count mismatch");

        // Emit each element and any required conversions to the actual parameter type
        for (int i = 0; i <= parameters.Length - 1; i++)
        {
            ExpressionElement element = elements[i];
            ParameterInfo pi = parameters[i];
            element.Emit(ilg, services);
            ImplicitConverter.EmitRequiredImplicitConvert(
                element.ResultType,
                pi.ParameterType,
                ilg,
                "method argument");
        }
    }

    /// <summary>
    /// The method info we will be calling
    /// </summary>
    private MethodInfo Method => BoundMethod.Target;

    public override Type ResultType
    {
        get
        {
            if ((_onDemandFunctionReturnType != null))
            {
                return _onDemandFunctionReturnType;
            }
            else
            {
                return Method.ReturnType;
            }
        }
    }

    protected override bool RequiresAddress =>
        _onDemandFunctionReturnType == null && !IsExtensionMethod && !IsGetTypeMethod(Method);

    public override bool IsStatic => _onDemandFunctionReturnType == null && Method.IsStatic;

    public override bool IsExtensionMethod =>
        _onDemandFunctionReturnType == null && BoundMethod.IsExtensionMethod;
}
