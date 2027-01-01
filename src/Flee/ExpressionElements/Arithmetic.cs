// Original Flee notice from Lib/ExpressionElements/Arithmetic.vb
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
using Flee.ExpressionElements.Literals.Integral;
using Flee.InternalTypes;
using Flee.PublicTypes;

namespace Flee.ExpressionElements;

internal class ArithmeticElement : BinaryExpressionElement
{
    private static readonly MethodInfo s_powerMethodInfo =
        typeof(Math).GetMethod(nameof(Math.Pow), new[] { typeof(double), typeof(double) })!;

    private static readonly MethodInfo s_stringConcatMethodInfo =
        typeof(string).GetMethod(nameof(string.Concat), new[] { typeof(string), typeof(string) })!;

    private static readonly MethodInfo s_objectConcatMethodInfo =
        typeof(string).GetMethod(nameof(string.Concat), new[] { typeof(object), typeof(object) })!;

    private BinaryArithmeticOperation _operation;

    protected override void GetOperation(object operation)
    {
        _operation = (BinaryArithmeticOperation)operation;
    }

    protected override System.Type? GetResultType(System.Type leftType, System.Type rightType)
    {
        Type? binaryResultType = ImplicitConverter.GetBinaryResultType(leftType, rightType);
        MethodInfo? overloadedMethod = GetOverloadedArithmeticOperator();

        // Is an overloaded operator defined for our left and right children?
        if ((overloadedMethod != null))
        {
            // Yes, so use its return type
            return overloadedMethod.ReturnType;
        }
        else if ((binaryResultType != null))
        {
            // Operands are primitive types.  Return computed result type unless we are doing a power operation
            if (_operation == BinaryArithmeticOperation.Power)
            {
                return GetPowerResultType(leftType, rightType, binaryResultType);
            }
            else
            {
                return binaryResultType;
            }
        }
        else if (IsEitherChildOfType(typeof(string)) == true && (_operation == BinaryArithmeticOperation.Add))
        {
            // String concatenation
            return typeof(string);
        }
        else
        {
            // Invalid types
            return null;
        }
    }

    private Type GetPowerResultType(Type leftType, Type rightType, Type binaryResultType)
    {
        if (IsOptimizablePower == true)
        {
            return IsSubInt32IntegralType(leftType) ? typeof(int) : leftType;
        }
        else
        {
            return typeof(double);
        }
    }

    private static bool IsSubInt32IntegralType(Type t)
    {
        switch (Type.GetTypeCode(t))
        {
            case TypeCode.Byte:
            case TypeCode.SByte:
            case TypeCode.Int16:
            case TypeCode.UInt16:
            case TypeCode.Char:
                return true;
            default:
                return false;
        }
    }

    private MethodInfo? GetOverloadedArithmeticOperator()
    {
        // Get the name of the operator
        string? name = GetOverloadedOperatorFunctionName(_operation);
        return base.GetOverloadedBinaryOperator(name, _operation);
    }

    private static string? GetOverloadedOperatorFunctionName(BinaryArithmeticOperation op)
    {
        switch (op)
        {
            case BinaryArithmeticOperation.Add:
                return "Addition";
            case BinaryArithmeticOperation.Subtract:
                return "Subtraction";
            case BinaryArithmeticOperation.Multiply:
                return "Multiply";
            case BinaryArithmeticOperation.Divide:
                return "Division";
            case BinaryArithmeticOperation.Mod:
                return "Modulus";
            case BinaryArithmeticOperation.Power:
                return "Exponent";
            default:
                Debug.Assert(false, "unknown operator type");
                return null;
        }
    }

    public override void Emit(FleeILGenerator ilg, IServiceProvider services)
    {
        MethodInfo? overloadedMethod = GetOverloadedArithmeticOperator();

        if ((overloadedMethod != null))
        {
            // Emit a call to an overloaded operator
            EmitOverloadedOperatorCall(overloadedMethod, ilg, services);
        }
        else if (IsEitherChildOfType(typeof(string)) == true)
        {
            // One of our operands is a string so emit a concatenation
            EmitStringConcat(ilg, services);
        }
        else
        {
            // Emit a regular arithmetic operation
            EmitArithmeticOperation(_operation, ilg, services);
        }
    }

    private static bool IsUnsignedForArithmetic(Type t)
    {
        return object.ReferenceEquals(t, typeof(uint)) || object.ReferenceEquals(t, typeof(ulong));
    }

    /// <summary>
    /// Emit an arithmetic operation with handling for unsigned and checked contexts
    /// </summary>
    /// <param name="op"></param>
    /// <param name="ilg"></param>
    /// <param name="services"></param>
    private void EmitArithmeticOperation(BinaryArithmeticOperation op, FleeILGenerator ilg, IServiceProvider services)
    {
        ExpressionOptions options = GetCompilationService<ExpressionOptions>(services);
        bool unsigned = IsUnsignedForArithmetic(ResultType);
        bool integral = Utility.IsIntegralType(ResultType);
        bool emitOverflow = integral && options.Checked;

        EmitChildWithConvert(
            LeftChild,
            ResultType,
            ilg,
            services);

        if (IsOptimizablePower == false)
        {
            EmitChildWithConvert(
                RightChild,
                ResultType,
                ilg,
                services);
        }

        switch (op)
        {
            case BinaryArithmeticOperation.Add:
                if (emitOverflow == true)
                {
                    if (unsigned == true)
                    {
                        ilg.Emit(OpCodes.Add_Ovf_Un);
                    }
                    else
                    {
                        ilg.Emit(OpCodes.Add_Ovf);
                    }
                }
                else
                {
                    ilg.Emit(OpCodes.Add);
                }

                break;
            case BinaryArithmeticOperation.Subtract:
                if (emitOverflow == true)
                {
                    if (unsigned == true)
                    {
                        ilg.Emit(OpCodes.Sub_Ovf_Un);
                    }
                    else
                    {
                        ilg.Emit(OpCodes.Sub_Ovf);
                    }
                }
                else
                {
                    ilg.Emit(OpCodes.Sub);
                }

                break;
            case BinaryArithmeticOperation.Multiply:
                EmitMultiply(ilg, emitOverflow, unsigned);
                break;
            case BinaryArithmeticOperation.Divide:
                if (unsigned == true)
                {
                    ilg.Emit(OpCodes.Div_Un);
                }
                else
                {
                    ilg.Emit(OpCodes.Div);
                }

                break;
            case BinaryArithmeticOperation.Mod:
                if (unsigned == true)
                {
                    ilg.Emit(OpCodes.Rem_Un);
                }
                else
                {
                    ilg.Emit(OpCodes.Rem);
                }

                break;
            case BinaryArithmeticOperation.Power:
                EmitPower(ilg, emitOverflow, unsigned);
                break;
            default:
                Debug.Fail("Unknown op type");
                break;
        }
    }

    private void EmitPower(FleeILGenerator ilg, bool emitOverflow, bool unsigned)
    {
        if (IsOptimizablePower == true)
        {
            EmitOptimizedPower(ilg, emitOverflow, unsigned);
        }
        else
        {
            ilg.Emit(OpCodes.Call, s_powerMethodInfo);
        }
    }

    private void EmitOptimizedPower(FleeILGenerator ilg, bool emitOverflow, bool unsigned)
    {
        var right = (Int32LiteralElement)RightChild;

        if (right.Value == 0)
        {
            ilg.Emit(OpCodes.Pop);
            IntegralLiteralElement.EmitLoad(1, ilg);
            ImplicitConverter.EmitImplicitNumericConvert(typeof(int), ResultType, ilg);
            return;
        }

        if (right.Value == 1)
        {
            return;
        }

        // Start at 1 since left operand has already been emited once
        for (int i = 1; i <= right.Value - 1; i++)
        {
            ilg.Emit(OpCodes.Dup);
        }

        for (int i = 1; i <= right.Value - 1; i++)
        {
            EmitMultiply(ilg, emitOverflow, unsigned);
        }
    }

    private void EmitMultiply(FleeILGenerator ilg, bool emitOverflow, bool unsigned)
    {
        if (emitOverflow == true)
        {
            if (unsigned == true)
            {
                ilg.Emit(OpCodes.Mul_Ovf_Un);
            }
            else
            {
                ilg.Emit(OpCodes.Mul_Ovf);
            }
        }
        else
        {
            ilg.Emit(OpCodes.Mul);
        }
    }

    /// <summary>
    /// Emit a string concatenation
    /// </summary>
    /// <param name="ilg"></param>
    /// <param name="services"></param>
    private void EmitStringConcat(FleeILGenerator ilg, IServiceProvider services)
    {
        var argType = default(Type);
        var concatMethodInfo = default(System.Reflection.MethodInfo);

        // Pick the most specific concat method
        if (AreBothChildrenOfType(typeof(string)) == true)
        {
            concatMethodInfo = s_stringConcatMethodInfo;
            argType = typeof(string);
        }
        else
        {
            Debug.Assert(IsEitherChildOfType(typeof(string)), "one child must be a string");
            concatMethodInfo = s_objectConcatMethodInfo;
            argType = typeof(object);
        }

        // Emit the operands and call the function
        LeftChild.Emit(ilg, services);
        ImplicitConverter.EmitImplicitConvert(LeftChild.ResultType, argType, ilg);
        RightChild.Emit(ilg, services);
        ImplicitConverter.EmitImplicitConvert(RightChild.ResultType, argType, ilg);
        ilg.Emit(OpCodes.Call, concatMethodInfo);
    }

    private bool IsOptimizablePower
    {
        get
        {
            if (_operation != BinaryArithmeticOperation.Power || !(RightChild is Int32LiteralElement right))
            {
                return false;
            }

            return right.Value >= 0;
        }
    }
}
