// Original Flee notice from Lib/InternalTypes/Expression.vb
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

using System.ComponentModel.Design;
using System.Diagnostics.CodeAnalysis;
using System.Reflection;
using System.Reflection.Emit;
using Flee.ExpressionElements;
using Flee.ExpressionElements.Base;
using Flee.PublicTypes;
using Flee.Resources;
using IDynamicExpression = Flee.PublicTypes.IDynamicExpression;

namespace Flee.InternalTypes;

internal interface ICompiledExpression
{
    Type CompiledResultType { get; }
}

internal class Expression<T> : IExpression, IDynamicExpression, IGenericExpression<T>, ICompiledExpression
{
    private readonly string _expression;
    private ExpressionContext _context;
    // MemberwiseClone keeps the diagnostic assembly alive for every clone, independently of the evaluator.
    private readonly AssemblyBuilder? _emittedAssembly;
    private readonly Type _compiledResultType;
    private readonly ExpressionInfo _info;
    private ExpressionEvaluator<T> _evaluator;

    private object _owner;
    private const string EmitAssemblyName = "FleeExpression";

    private const string DynamicMethodName = "Flee Expression";

    [RequiresDynamicCode(CompilationRequirements.DynamicCode)]
    [RequiresUnreferencedCode(CompilationRequirements.ExpressionMembers)]
    public Expression(string expression, ExpressionContext context, bool isGeneric)
    {
        Utility.AssertNotNull(expression, nameof(expression));
        _expression = expression;
        _owner = context.ExpressionOwner;

        _context = context;

        if (context.NoClone == false)
        {
            _context = context.CloneInternal(false);
        }
        else
        {
            _context.NoClone = false;
        }

        ExpressionOptions options = _context.Options;
        _info = new ExpressionInfo(options.StringComparer);
        SetupOptions(options, isGeneric);
        _context.Imports.ImportOwner(options.OwnerType);
        ValidateOwner(_owner, options);

        _evaluator = Compile(expression, options, out _compiledResultType, out _emittedAssembly);
        _info.ResultType = _compiledResultType == typeof(Null) ? null : _compiledResultType;

        if (_context.CalculationEngine != null && _context.CalcEngineExpressionName is string headName)
        {
            _context.CalculationEngine.FixTemporaryHead(this, headName, options.ResultType);
            _context.ClearCalcEngineExpressionName();
        }
    }

    private void SetupOptions(ExpressionOptions options, bool isGeneric)
    {
        options.IsGeneric = isGeneric;

        if (isGeneric)
        {
            options.ResultType = typeof(T);
        }

        options.SetOwnerType(_owner.GetType());
    }

    [RequiresDynamicCode(CompilationRequirements.DynamicCode)]
    [RequiresUnreferencedCode(CompilationRequirements.ExpressionMembers)]
    private ExpressionEvaluator<T> Compile(
        string expression,
        ExpressionOptions options,
        out Type compiledResultType,
        out AssemblyBuilder? emittedAssembly)
    {
        // Add the services that will be used by elements during the compile
        IServiceContainer services = new ServiceContainer();
        AddServices(services, options);

        // Parse and get the root element of the parse tree
        ExpressionElement topElement = _context.Parse(expression, services);

        if (options.ResultType == null)
        {
            options.ResultType = topElement.ResultType;
        }

        var rootElement = new RootExpressionElement(topElement, options.ResultType, expression.Length);
        compiledResultType = options.ResultType;

        DynamicMethod dm = CreateDynamicMethod();

        var ilg = new FleeILGenerator(dm.GetILGenerator());

        // Emit the IL
        rootElement.Emit(ilg, services);
        if (ilg.NeedsSecondPass())
        {
            // second pass required due to long branches.
            dm = CreateDynamicMethod();
            ilg.PrepareSecondPass(dm.GetILGenerator());
            rootElement.Emit(ilg, services);
        }

        ilg.ValidateLength();

        emittedAssembly = options.EmitToAssembly ? EmitToAssembly(ilg, rootElement, services) : null;

        Type delegateType = typeof(ExpressionEvaluator<>).MakeGenericType(typeof(T));
        return (ExpressionEvaluator<T>)dm.CreateDelegate(delegateType);
    }

    [RequiresDynamicCode(CompilationRequirements.DynamicCode)]
    private DynamicMethod CreateDynamicMethod()
    {
        // Create the dynamic method
        Type[] parameterTypes = { typeof(object), typeof(ExpressionContext), typeof(VariableCollection) };

        // Host the DynamicMethod on DefaultExpressionOwner with skipVisibility=true:
        // - DynamicMethod rejects arrays, interfaces, pointers, and byref types as owners.
        // - On .NET Framework 4.8, hosting in Level 2 APTCA assemblies (mscorlib, System.Numerics,
        //   etc.) throws TypeAccessException at evaluation time.
        // - With skipVisibility=true, legitimate compile-time-authorized accesses to non-public
        //   runtime types (e.g. System.RuntimeType for typeof(int), List<PrivateClass>, or
        //   user owners with BindingFlags.NonPublic) execute without MethodAccessException.
        // Member accessibility is enforced by Flee at compile time in MemberElement.IsMemberAccessible.
        return new DynamicMethod(
            DynamicMethodName,
            typeof(T),
            parameterTypes,
            typeof(DefaultExpressionOwner),
            true);
    }

    private void AddServices(IServiceContainer dest, ExpressionOptions options)
    {
        dest.AddService(typeof(ExpressionOptions), options);
        dest.AddService(typeof(ExpressionParserOptions), _context.ParserOptions);
        dest.AddService(typeof(ExpressionContext), _context);
        dest.AddService(typeof(IExpression), this);
        dest.AddService(typeof(ExpressionInfo), _info);
    }

    [RequiresDynamicCode(CompilationRequirements.DynamicCode)]
    private static AssemblyBuilder EmitToAssembly(FleeILGenerator ilg, ExpressionElement rootElement, IServiceContainer services)
    {
        var assemblyName = new AssemblyName(EmitAssemblyName);

        string assemblyFileName = string.Format("{0}.dll", EmitAssemblyName);

        var assemblyBuilder = AssemblyBuilder.DefineDynamicAssembly(assemblyName, AssemblyBuilderAccess.RunAndCollect);
        ModuleBuilder moduleBuilder = assemblyBuilder.DefineDynamicModule(assemblyFileName);

        MethodBuilder mb = moduleBuilder.DefineGlobalMethod(
            "Evaluate",
            MethodAttributes.Public | MethodAttributes.Static,
            typeof(T),
            new Type[] { typeof(object), typeof(ExpressionContext), typeof(VariableCollection) });
        // Reuse the branch offsets computed for the dynamic method.
        ilg.PrepareSecondPass(mb.GetILGenerator());

        rootElement.Emit(ilg, services);

        moduleBuilder.CreateGlobalFunctions();
        return assemblyBuilder;
    }

    private static void ValidateOwner(object owner, ExpressionOptions options)
    {
        Utility.AssertNotNull(owner, nameof(owner));
        if (options.OwnerType.IsAssignableFrom(owner.GetType()) == false)
        {
            string msg =
                Utility.GetGeneralErrorMessage(GeneralErrorResourceKeys.NewOwnerTypeNotAssignableToCurrentOwner);
            throw new ArgumentException(msg);
        }
    }

    public object Evaluate()
    {
        return _evaluator(_owner, _context, _context.Variables);
    }

    public T EvaluateGeneric()
    {
        return _evaluator(_owner, _context, _context.Variables);
    }

    T IGenericExpression<T>.Evaluate()
    {
        return EvaluateGeneric();
    }

    public IExpression Clone()
    {
        var copy = (Expression<T>)MemberwiseClone();
        copy._context = _context.CloneInternal(true, preserveCalcEngine: true);
        return copy;
    }

    public override string ToString()
    {
        return _expression;
    }

    Type ICompiledExpression.CompiledResultType => _compiledResultType;

    public string Text => _expression;

    public ExpressionInfo Info1 => _info;

    ExpressionInfo IExpression.Info => Info1;

    public object Owner
    {
        get { return _owner; }
        set
        {
            ValidateOwner(value, _context.Options);
            _owner = value;
        }
    }

    public ExpressionContext Context => _context;
}
