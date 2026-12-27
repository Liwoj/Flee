using System;
using System.Reflection;
using Flee.PublicTypes;

namespace Flee.Test.ExpressionTests;

[TestFixture]
[SetCulture("en-US")]
public class OperatorBinderTests
{
    [TestCase("x + 2", "op_Addition")]
    [TestCase("cast(x, int)", "op_Explicit")]
    public void CompileDynamic_HostRequestsValueBinding_ThrowsNotSupported(string expression, string operatorName)
    {
        var context = new ExpressionContext();
        var type = new HostType(operatorName);
        context.Variables.ResolveVariableType += (_, args) => args.VariableType = type;

        Assert.Throws<NotSupportedException>(() => context.CompileDynamic(expression));
        Assert.That(type.BindingAttempted, Is.True);
    }

    [TestCase("x + 2", 5)]
    [TestCase("cast(x, int)", 3)]
    public void CompileDynamic_MatchingOperator_ReturnsResult(string expression, int expected)
    {
        var context = new ExpressionContext();
        context.Variables.Add("x", new Operand(3));

        object result = context.CompileDynamic(expression).Evaluate();

        Assert.That(result, Is.EqualTo(expected));
    }

    [TestCase("x + true", CompileExceptionReason.TypeMismatch)]
    [TestCase("cast(x, double)", CompileExceptionReason.InvalidExplicitCast)]
    public void CompileDynamic_UnmatchedOperator_ReportsReason(string expression, CompileExceptionReason reason)
    {
        var context = new ExpressionContext();
        context.Variables.Add("x", new Operand(3));

        ExpressionCompileException error =
            Assert.Throws<ExpressionCompileException>(() => context.CompileDynamic(expression));

        Assert.That(error.Reason, Is.EqualTo(reason));
    }

    public readonly struct Operand
    {
        private readonly int _value;

        public Operand(int value)
        {
            _value = value;
        }

        public static int operator +(Operand left, int right) => left._value + right;

        public static explicit operator int(Operand operand) => operand._value;
    }

    private sealed class HostType : TypeDelegator
    {
        private readonly string _operatorName;

        public HostType(string operatorName)
            : base(typeof(Operand))
        {
            _operatorName = operatorName;
        }

        public bool BindingAttempted { get; private set; }

        protected override MethodInfo? GetMethodImpl(
            string name,
            BindingFlags bindingAttr,
            Binder? binder,
            CallingConventions callConvention,
            Type[]? types,
            ParameterModifier[]? modifiers)
        {
            if (name == _operatorName && binder is not null)
            {
                object?[] args = name == "op_Addition" ? [new Operand(3), 2] : [new Operand(3)];
                BindingAttempted = true;

                return (MethodInfo?)binder.BindToMethod(
                    bindingAttr,
                    [typeof(Operand).GetMethod(name)!],
                    ref args,
                    modifiers,
                    culture: null,
                    names: null,
                    out _);
            }

            return base.GetMethodImpl(
                name,
                bindingAttr,
                binder,
                callConvention,
                types,
                modifiers);
        }
    }
}
