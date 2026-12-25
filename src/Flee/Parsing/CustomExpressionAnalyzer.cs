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

namespace Flee.Parsing
{
    internal class FleeExpressionAnalyzer : ExpressionAnalyzer
    {

        private IServiceProvider _myServices;
        private readonly Regex _myEscapeRegex;

        internal FleeExpressionAnalyzer()
        {
            _myEscapeRegex = new Regex("\\\\(?:u([0-9a-f]{4})|([\\\\\"'trn]))", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        }

        public void SetServices(IServiceProvider services)
        {
            _myServices = services;
        }

        public override void Reset()
        {
            _myServices = null;
        }

        public override Node ExitExpression(Production node)
        {
            this.AddFirstChildValue(node);
            return node;
        }

        public override Node ExitExpressionGroup(Production node)
        {
            node.AddValues(this.GetChildValues(node));
            return node;
        }

        public override Node ExitXorExpression(Production node)
        {
            this.AddBinaryOp(node, typeof(XorElement));
            return node;
        }

        public override Node ExitOrExpression(Production node)
        {
            this.AddBinaryOp(node, typeof(AndOrElement));
            return node;
        }

        public override Node ExitAndExpression(Production node)
        {
            this.AddBinaryOp(node, typeof(AndOrElement));
            return node;
        }

        public override Node ExitNotExpression(Production node)
        {
            this.AddUnaryOp(node, typeof(NotElement));
            return node;
        }

        public override Node ExitCompareExpression(Production node)
        {
            this.AddBinaryOp(node, typeof(CompareElement));
            return node;
        }

        public override Node ExitShiftExpression(Production node)
        {
            this.AddBinaryOp(node, typeof(ShiftElement));
            return node;
        }

        public override Node ExitAdditiveExpression(Production node)
        {
            this.AddBinaryOp(node, typeof(ArithmeticElement));
            return node;
        }

        public override Node ExitMultiplicativeExpression(Production node)
        {
            this.AddBinaryOp(node, typeof(ArithmeticElement));
            return node;
        }

        public override Node ExitPowerExpression(Production node)
        {
            this.AddBinaryOp(node, typeof(ArithmeticElement));
            return node;
        }

        // Try to fold a negated constant integer. We have to do this so that parsing Int32.MinValue and Int64.MinValue will work.
        public override Node ExitNegateExpression(Production node)
        {
            IList childValues = this.GetChildValues(node);

            // Get last child
            ExpressionElement childElement = (ExpressionElement)childValues[childValues.Count - 1];

            if (childValues.Count == 2)
            {
                if (childElement is Int32LiteralElement int32Literal)
                {
                    // Skip constant folding for Int32.MinValue so checked mode throws OverflowException
                    // at evaluation time via NegateElement instead of wrapping during parsing.
                    if (int32Literal.Value != Int32.MinValue)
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
                    if (int64Literal.Value != Int64.MinValue)
                    {
                        int64Literal.Negate();
                        node.AddValue(int64Literal);
                        return node;
                    }
                }
                else if (childElement is UInt32LiteralElement uint32Literal && uint32Literal.CanNegateToInt32MinValue && IsDirectLiteral(node))
                {
                    node.AddValue(new Int32LiteralElement(Int32.MinValue));
                    return node;
                }
                else if (childElement is UInt64LiteralElement uint64Literal && uint64Literal.CanNegateToInt64MinValue && IsDirectLiteral(node))
                {
                    node.AddValue(new Int64LiteralElement(Int64.MinValue));
                    return node;
                }
            }

            // Not a directly foldable integer literal, so add a regular negate
            this.AddUnaryOp(node, typeof(NegateElement));
            return node;
        }

        private static bool IsDirectLiteral(Production negateNode)
        {
            Node current = negateNode[negateNode.Count - 1];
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
            IList childValues = this.GetChildValues(node);
            object first = childValues[0];

            if (childValues.Count == 1 && !(first is MemberElement))
            {
                node.AddValue(first);
            }
            else
            {
                InvocationListElement list = new InvocationListElement(childValues, _myServices);
                node.AddValue(list);
            }

            return node;
        }

        public override Node ExitIndexExpression(Production node)
        {
            IList childValues = this.GetChildValues(node);
            ArgumentList args = new ArgumentList(childValues);
            IndexerElement e = new IndexerElement(args);
            node.AddValue(e);
            return node;
        }

        public override Node ExitMemberAccessExpression(Production node)
        {
            node.AddValue(node.GetChildAt(1).GetValue(0));
            return node;
        }

        public override Node ExitSpecialFunctionExpression(Production node)
        {
            this.AddFirstChildValue(node);
            return node;
        }

        public override Node ExitIfExpression(Production node)
        {
            IList childValues = this.GetChildValues(node);
            ConditionalElement op = new ConditionalElement((ExpressionElement)childValues[0], (ExpressionElement)childValues[1], (ExpressionElement)childValues[2]);
            node.AddValue(op);
            return node;
        }

        public override Node ExitInExpression(Production node)
        {
            IList childValues = this.GetChildValues(node);

            if (childValues.Count == 1)
            {
                this.AddFirstChildValue(node);
                return node;
            }

            ExpressionElement operand = (ExpressionElement)childValues[0];
            object second = childValues[1];
            InElement op = second is IList list
                ? new InElement(operand, list)
                : new InElement(operand, (ExpressionElement)second);

            node.AddValue(op);
            return node;
        }

        public override Node ExitInTargetExpression(Production node)
        {
            IList childValues = this.GetChildValues(node);
            object first = childValues[0];

            if (childValues.Count == 1 && !(first is MemberElement))
            {
                node.AddValue(first);
            }
            else
            {
                InvocationListElement list = new InvocationListElement(childValues, _myServices);
                node.AddValue(list);
            }

            return node;
        }

        public override Node ExitInListTargetExpression(Production node)
        {
            IList childValues = this.GetChildValues(node);
            node.AddValue(childValues);
            return node;
        }

        public override Node ExitCastExpression(Production node)
        {
            IList childValues = this.GetChildValues(node);
            string[] destTypeParts = (string[])childValues[1];
            bool isArray = (bool)childValues[2];
            CastElement op = new CastElement((ExpressionElement)childValues[0], destTypeParts, isArray, _myServices);
            node.AddValue(op);
            return node;
        }

        public override Node ExitCastTypeExpression(Production node)
        {
            IList childValues = this.GetChildValues(node);
            List<string> parts = new List<string>();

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
            this.AddFirstChildValue(node);
            return node;
        }

        public override Node ExitFieldPropertyExpression(Production node)
        {
            //string name = ((Token)node.GetChildAt(0))?.Image;
            string name = node.GetChildAt(0).GetValue(0).ToString();
            IdentifierElement elem = new IdentifierElement(name);
            node.AddValue(elem);
            return node;
        }

        public override Node ExitFunctionCallExpression(Production node)
        {
            IList childValues = this.GetChildValues(node);
            string name = (string)childValues[0];
            childValues.RemoveAt(0);
            ArgumentList args = new ArgumentList(childValues);
            FunctionCallElement funcCall = new FunctionCallElement(name, args);
            node.AddValue(funcCall);
            return node;
        }

        public override Node ExitArgumentList(Production node)
        {
            IList childValues = this.GetChildValues(node);
            node.AddValues((ArrayList)childValues);
            return node;
        }

        public override Node ExitBasicExpression(Production node)
        {
            this.AddFirstChildValue(node);
            return node;
        }

        public override Node ExitLiteralExpression(Production node)
        {
            this.AddFirstChildValue(node);
            return node;
        }

        private void AddFirstChildValue(Production node)
        {
            node.AddValue(this.GetChildAt(node, 0).Values[0]);
        }

        private void AddUnaryOp(Production node, Type elementType)
        {
            IList childValues = this.GetChildValues(node);

            if (childValues.Count == 2)
            {
                UnaryElement element = (UnaryElement)Activator.CreateInstance(elementType);
                element.SetChild((ExpressionElement)childValues[1]);
                node.AddValue(element);
            }
            else
            {
                node.AddValue(childValues[0]);
            }
        }

        private void AddBinaryOp(Production node, Type elementType)
        {
            IList childValues = this.GetChildValues(node);

            if (childValues.Count > 1)
            {
                BinaryExpressionElement e = BinaryExpressionElement.CreateElement(childValues, elementType);
                node.AddValue(e);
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
            string image = node.Image;
            LiteralElement element = RealLiteralElement.Create(image, _myServices);

            node.AddValue(element);
            return node;
        }

        public override Node ExitInteger(Token node)
        {
            LiteralElement element = IntegralLiteralElement.Create(node.Image, false, _myServices);
            node.AddValue(element);
            return node;
        }

        public override Node ExitHexliteral(Token node)
        {
            LiteralElement element = IntegralLiteralElement.Create(node.Image, true, _myServices);
            node.AddValue(element);
            return node;
        }

        public override Node ExitBooleanLiteralExpression(Production node)
        {
            this.AddFirstChildValue(node);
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
            string s = this.DoEscapes(node.Image);
            StringLiteralElement element = new StringLiteralElement(s);
            node.AddValue(element);
            return node;
        }

        public override Node ExitCharLiteral(Token node)
        {
            string s = this.DoEscapes(node.Image);
            node.AddValue(new CharLiteralElement(s[0]));
            return node;
        }

        public override Node ExitDatetime(Token node)
        {
            ExpressionContext context = (ExpressionContext)_myServices.GetService(typeof(ExpressionContext));
            string image = node.Image.Substring(1, node.Image.Length - 2);
            DateTimeLiteralElement element = new DateTimeLiteralElement(image, context);
            node.AddValue(element);
            return node;
        }

        public override Node ExitTimespan(Token node)
        {
            string image = node.Image.Substring(2, node.Image.Length - 3);
            TimeSpanLiteralElement element = new TimeSpanLiteralElement(image);
            node.AddValue(element);
            return node;
        }

        private string DoEscapes(string image)
        {
            // Remove outer quotes
            image = image.Substring(1, image.Length - 2);
            return _myEscapeRegex.Replace(image, EscapeMatcher);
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
}
