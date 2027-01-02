// Original Flee notice from Lib/Parsing/FleeExpressionAnalyzer.vb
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

using System.Collections;
using System.Diagnostics;
using System.Globalization;
using System.Text.RegularExpressions;
using Flee.ExpressionElements;
using Flee.ExpressionElements.Base;
using Flee.ExpressionElements.Base.Literals;
using Flee.ExpressionElements.Literals;
using Flee.ExpressionElements.Literals.Integral;
using Flee.ExpressionElements.LogicalBitwise;
using Flee.ExpressionElements.MemberElements;
using Flee.InternalTypes;
using Flee.PublicTypes;

namespace Flee.Parsing;

internal class FleeExpressionAnalyzer : ExpressionAnalyzer
{
    private IServiceProvider? _services;
    private readonly Regex _escapeRegex;

    // ExpressionContext assigns services for each parse and resets them in finally.
    private IServiceProvider Services => _services!;

    internal FleeExpressionAnalyzer()
    {
        _escapeRegex = new Regex(
            "\\\\(?:u([0-9a-f]{4})|([\\\\\"'trn]))",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
    }

    public void SetServices(IServiceProvider services)
    {
        _services = services;
    }

    public override void Reset()
    {
        _services = null;
    }

    // AddValue skips null, and AddValues only forwards values from child nodes.
    // Keep the original IList indexing and casts, including their failure behavior.
    private static object ChildValue(IList values, int index) => values[index]!;

    // Literals and special operators validate in their constructors, before an element exists.
    public override Node Exit(Node node)
    {
        try
        {
            return base.Exit(node);
        }
        catch (ExpressionCompileException error)
        {
            Token? token = node switch
            {
                Token literal => literal,
                Production { Id: (int)ExpressionConstants.IN_EXPRESSION } => node[1] as Token,
                Production { Id: (int)ExpressionConstants.IF_EXPRESSION or (int)ExpressionConstants.CAST_EXPRESSION } => node[0] as Token,
                _ => null
            };
            if (token != null)
            {
                error.SetSourceSpan(token.Span);
            }

            throw;
        }
    }

    private static SourceSpan TokenSpan(Production node, int index) => ((Token)node.GetExistingChild(index)).Span;

    public override Node ExitExpression(Production node)
    {
        AddFirstChildValue(node);
        return node;
    }

    public override Node ExitExpressionGroup(Production node)
    {
        node.AddValues(GetChildValues(node));
        return node;
    }

    public override Node ExitXorExpression(Production node)
    {
        AddBinaryOp<XorElement>(node);
        return node;
    }

    public override Node ExitOrExpression(Production node)
    {
        AddBinaryOp<AndOrElement>(node);
        return node;
    }

    public override Node ExitAndExpression(Production node)
    {
        AddBinaryOp<AndOrElement>(node);
        return node;
    }

    public override Node ExitNotExpression(Production node)
    {
        AddUnaryOp<NotElement>(node);
        return node;
    }

    public override Node ExitCompareExpression(Production node)
    {
        AddBinaryOp<CompareElement>(node);
        return node;
    }

    public override Node ExitShiftExpression(Production node)
    {
        AddBinaryOp<ShiftElement>(node);
        return node;
    }

    public override Node ExitAdditiveExpression(Production node)
    {
        AddBinaryOp<ArithmeticElement>(node);
        return node;
    }

    public override Node ExitMultiplicativeExpression(Production node)
    {
        AddBinaryOp<ArithmeticElement>(node);
        return node;
    }

    public override Node ExitPowerExpression(Production node)
    {
        AddBinaryOp<ArithmeticElement>(node);
        return node;
    }

    // Try to fold a negated constant integer. We have to do this so that parsing Int32.MinValue and Int64.MinValue will work.
    public override Node ExitNegateExpression(Production node)
    {
        IList childValues = GetChildValues(node);

        // Get last child
        var childElement = (ExpressionElement?)childValues[childValues.Count - 1];

        if (childValues.Count == 2)
        {
            if (childElement is Int32LiteralElement int32Literal)
            {
                // Skip constant folding for Int32.MinValue so checked mode throws OverflowException
                // at evaluation time via NegateElement instead of wrapping during parsing.
                if (int32Literal.Value != int.MinValue)
                {
                    int32Literal.Negate();
                    node.AddValue(int32Literal);
                    return node;
                }
            }
            else if (childElement is Int64LiteralElement int64Literal)
            {
                // Skip constant folding for Int64.MinValue so checked mode throws OverflowException
                // at evaluation time via NegateElement instead of wrapping during parsing.
                if (int64Literal.Value != long.MinValue)
                {
                    int64Literal.Negate();
                    node.AddValue(int64Literal);
                    return node;
                }
            }
            else if (childElement is UInt32LiteralElement uint32Literal && uint32Literal.CanNegateToInt32MinValue &&
                     IsDirectLiteral(node))
            {
                node.AddValue(new Int32LiteralElement(int.MinValue));
                return node;
            }
            else if (childElement is UInt64LiteralElement uint64Literal && uint64Literal.CanNegateToInt64MinValue &&
                     IsDirectLiteral(node))
            {
                node.AddValue(new Int64LiteralElement(long.MinValue));
                return node;
            }
        }

        // Not a directly foldable integer literal, so add a regular negate
        AddUnaryOp<NegateElement>(node);
        return node;
    }

    private static bool IsDirectLiteral(Production negateNode)
    {
        Node? current = negateNode[negateNode.Count - 1];
        while (current is Production prod && prod.Count == 1)
        {
            if (prod.Id == (int)ExpressionConstants.EXPRESSION_GROUP)
            {
                return false;
            }

            current = prod[0];
        }

        return current is Token;
    }

    public override Node ExitMemberExpression(Production node)
    {
        IList childValues = GetChildValues(node);
        object? first = childValues[0];

        if (childValues.Count == 1 && !(first is MemberElement))
        {
            node.AddValue(first);
        }
        else
        {
            var list = new InvocationListElement(childValues, Services);
            node.AddValue(list);
        }

        return node;
    }

    public override Node ExitIndexExpression(Production node)
    {
        IList childValues = GetChildValues(node);
        var args = new ArgumentList(childValues);
        var e = new IndexerElement(args) { Span = TokenSpan(node, 0) };
        node.AddValue(e);
        return node;
    }

    public override Node ExitMemberAccessExpression(Production node)
    {
        node.AddValue(node.GetExistingChild(1).GetValue(0));
        return node;
    }

    public override Node ExitSpecialFunctionExpression(Production node)
    {
        AddFirstChildValue(node);
        return node;
    }

    public override Node ExitIfExpression(Production node)
    {
        IList childValues = GetChildValues(node);
        var op = new ConditionalElement(
            (ExpressionElement)ChildValue(childValues, 0),
            (ExpressionElement)ChildValue(childValues, 1),
            (ExpressionElement)ChildValue(childValues, 2));
        node.AddValue(op);
        return node;
    }

    public override Node ExitInExpression(Production node)
    {
        IList childValues = GetChildValues(node);

        if (childValues.Count == 1)
        {
            AddFirstChildValue(node);
            return node;
        }

        var operand = (ExpressionElement)ChildValue(childValues, 0);
        object second = ChildValue(childValues, 1);
        InElement op = second is IList list
            ? new InElement(operand, list)
            : new InElement(operand, (ExpressionElement)second);

        node.AddValue(op);
        return node;
    }

    public override Node ExitInTargetExpression(Production node)
    {
        IList childValues = GetChildValues(node);
        object? first = childValues[0];

        if (childValues.Count == 1 && !(first is MemberElement))
        {
            node.AddValue(first);
        }
        else
        {
            var list = new InvocationListElement(childValues, Services);
            node.AddValue(list);
        }

        return node;
    }

    public override Node ExitInListTargetExpression(Production node)
    {
        IList childValues = GetChildValues(node);
        node.AddValue(childValues);
        return node;
    }

    public override Node ExitCastExpression(Production node)
    {
        IList childValues = GetChildValues(node);
        string[] destTypeParts = (string[])ChildValue(childValues, 1);
        bool isArray = (bool)ChildValue(childValues, 2);
        var op = new CastElement(
            (ExpressionElement)ChildValue(childValues, 0),
            destTypeParts,
            isArray,
            Services);
        node.AddValue(op);
        return node;
    }

    public override Node ExitCastTypeExpression(Production node)
    {
        IList childValues = GetChildValues(node);
        var parts = new List<string>();

        foreach (string part in childValues)
        {
            parts.Add(part);
        }

        bool isArray = false;

        if (parts[parts.Count - 1] == "[]")
        {
            isArray = true;
            parts.RemoveAt(parts.Count - 1);
        }

        node.AddValue(parts.ToArray());
        node.AddValue(isArray);
        return node;
    }

    public override Node ExitMemberFunctionExpression(Production node)
    {
        AddFirstChildValue(node);
        return node;
    }

    public override Node ExitFieldPropertyExpression(Production node)
    {
        // ExitIdentifier stores the token image as the first value.
        string name = node.GetExistingChild(0).GetValue(0)!.ToString()!;
        var elem = new IdentifierElement(name) { Span = TokenSpan(node, 0) };
        node.AddValue(elem);
        return node;
    }

    public override Node ExitFunctionCallExpression(Production node)
    {
        IList childValues = GetChildValues(node);
        string name = (string)ChildValue(childValues, 0);
        childValues.RemoveAt(0);
        var args = new ArgumentList(childValues);
        var funcCall = new FunctionCallElement(name, args) { Span = TokenSpan(node, 0) };
        node.AddValue(funcCall);
        return node;
    }

    public override Node ExitArgumentList(Production node)
    {
        IList childValues = GetChildValues(node);
        node.AddValues((ArrayList)childValues);
        return node;
    }

    public override Node ExitBasicExpression(Production node)
    {
        AddFirstChildValue(node);
        return node;
    }

    public override Node ExitLiteralExpression(Production node)
    {
        AddFirstChildValue(node);
        return node;
    }

    private void AddFirstChildValue(Production node)
    {
        node.AddValue(GetChildAt(node, 0).Values[0]);
    }

    private void AddUnaryOp<TElement>(Production node)
        where TElement : UnaryElement, new()
    {
        IList childValues = GetChildValues(node);

        if (childValues.Count == 2)
        {
            var element = new TElement { Span = TokenSpan(node, 0) };
            element.SetChild((ExpressionElement)ChildValue(childValues, 1));
            node.AddValue(element);
        }
        else
        {
            node.AddValue(childValues[0]);
        }
    }

    private void AddBinaryOp<TElement>(Production node)
        where TElement : BinaryExpressionElement, new()
    {
        IList childValues = GetChildValues(node);

        if (childValues.Count > 1)
        {
            // Synthetic groups are flattened into alternating operands and operator tokens.
            var left = (ExpressionElement)ChildValue(childValues, 0);
            for (int i = 1; i < childValues.Count; i += 2)
            {
                var element = new TElement { Span = TokenSpan(node, i) };
                element.Configure(left, (ExpressionElement)ChildValue(childValues, i + 1), ChildValue(childValues, i));
                left = element;
            }

            node.AddValue(left);
        }
        else if (childValues.Count == 1)
        {
            node.AddValue(childValues[0]);
        }
        else
        {
            Debug.Assert(false, "wrong number of chilren");
        }
    }

    public override Node ExitReal(Token node)
    {
        LiteralElement element = RealLiteralElement.Create(node.Image, Services);

        node.AddValue(element);
        return node;
    }

    public override Node ExitInteger(Token node)
    {
        LiteralElement element = IntegralLiteralElement.Create(node.Image, false, Services);
        node.AddValue(element);
        return node;
    }

    public override Node ExitHexliteral(Token node)
    {
        LiteralElement element = IntegralLiteralElement.Create(node.Image, true, Services);
        node.AddValue(element);
        return node;
    }

    public override Node ExitBooleanLiteralExpression(Production node)
    {
        AddFirstChildValue(node);
        return node;
    }

    public override Node ExitTrue(Token node)
    {
        node.AddValue(new BooleanLiteralElement(true));
        return node;
    }

    public override Node ExitFalse(Token node)
    {
        node.AddValue(new BooleanLiteralElement(false));
        return node;
    }

    public override Node ExitStringLiteral(Token node)
    {
        string s = DoEscapes(node.Image);
        var element = new StringLiteralElement(s);
        node.AddValue(element);
        return node;
    }

    public override Node ExitCharLiteral(Token node)
    {
        string s = DoEscapes(node.Image);
        node.AddValue(new CharLiteralElement(s[0]));
        return node;
    }

    public override Node ExitDatetime(Token node)
    {
        // Expression.AddServices registers the owning context before parsing.
        var context = (ExpressionContext)Services.GetService(typeof(ExpressionContext))!;
        string image = node.Image.Substring(1, node.Image.Length - 2);
        var element = new DateTimeLiteralElement(image, context);
        node.AddValue(element);
        return node;
    }

    public override Node ExitTimespan(Token node)
    {
        string image = node.Image.Substring(2, node.Image.Length - 3);
        var element = new TimeSpanLiteralElement(image);
        node.AddValue(element);
        return node;
    }

    private string DoEscapes(string image)
    {
        // Remove outer quotes
        image = image.Substring(1, image.Length - 2);
        return _escapeRegex.Replace(image, EscapeMatcher);
    }

    private string EscapeMatcher(Match m)
    {
        Group unicodeGroup = m.Groups[1];
        if (unicodeGroup.Success)
        {
            int code = int.Parse(unicodeGroup.Value, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture);
            return Convert.ToChar(code).ToString();
        }

        string s = m.Groups[2].Value;
        switch (s)
        {
            case "\\":
            case "\"":
            case "'":
                return s;
            case "t":
            case "T":
                return "\t";
            case "n":
            case "N":
                return "\n";
            case "r":
            case "R":
                return "\r";
            default:
                Debug.Assert(false, "Unrecognized escape sequence");
                return m.Value;
        }
    }

    public override Node ExitIdentifier(Token node)
    {
        node.AddValue(node.Image);
        return node;
    }

    public override Node ExitNullLiteral(Token node)
    {
        node.AddValue(new NullLiteralElement());
        return node;
    }

    public override Node ExitArrayBraces(Token node)
    {
        node.AddValue("[]");
        return node;
    }

    public override Node ExitAdd(Token node)
    {
        node.AddValue(BinaryArithmeticOperation.Add);
        return node;
    }

    public override Node ExitSub(Token node)
    {
        node.AddValue(BinaryArithmeticOperation.Subtract);
        return node;
    }

    public override Node ExitMul(Token node)
    {
        node.AddValue(BinaryArithmeticOperation.Multiply);
        return node;
    }

    public override Node ExitDiv(Token node)
    {
        node.AddValue(BinaryArithmeticOperation.Divide);
        return node;
    }

    public override Node ExitMod(Token node)
    {
        node.AddValue(BinaryArithmeticOperation.Mod);
        return node;
    }

    public override Node ExitPower(Token node)
    {
        node.AddValue(BinaryArithmeticOperation.Power);
        return node;
    }

    public override Node ExitEq(Token node)
    {
        node.AddValue(LogicalCompareOperation.Equal);
        return node;
    }

    public override Node ExitNe(Token node)
    {
        node.AddValue(LogicalCompareOperation.NotEqual);
        return node;
    }

    public override Node ExitLt(Token node)
    {
        node.AddValue(LogicalCompareOperation.LessThan);
        return node;
    }

    public override Node ExitGt(Token node)
    {
        node.AddValue(LogicalCompareOperation.GreaterThan);
        return node;
    }

    public override Node ExitLte(Token node)
    {
        node.AddValue(LogicalCompareOperation.LessThanOrEqual);
        return node;
    }

    public override Node ExitGte(Token node)
    {
        node.AddValue(LogicalCompareOperation.GreaterThanOrEqual);
        return node;
    }

    public override Node ExitAnd(Token node)
    {
        node.AddValue(AndOrOperation.And);
        return node;
    }

    public override Node ExitOr(Token node)
    {
        node.AddValue(AndOrOperation.Or);
        return node;
    }

    public override Node ExitXor(Token node)
    {
        node.AddValue("Xor");
        return node;
    }

    public override Node ExitNot(Token node)
    {
        node.AddValue(string.Empty);
        return node;
    }

    public override Node ExitLeftShift(Token node)
    {
        node.AddValue(ShiftOperation.LeftShift);
        return node;
    }

    public override Node ExitRightShift(Token node)
    {
        node.AddValue(ShiftOperation.RightShift);
        return node;
    }
}
