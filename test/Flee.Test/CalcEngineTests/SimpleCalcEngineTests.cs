using System;
using Flee.CalcEngine.PublicTypes;
using Flee.PublicTypes;
using NUnit.Framework;

namespace Flee.Test.CalcEngineTests
{
    [TestFixture]
    public class SimpleCalcEngineTests
    {
        [Test]
        public void LinksGenericAndDynamicExpressionsWithTheirOwnVariables()
        {
            var engine = new SimpleCalcEngine();
            engine.Context.Imports.AddType(typeof(Math), "math");
            engine.Context.Variables["input"] = -100;
            engine.AddGeneric<int>("first", "math.Abs(input)");
            engine.Context.Variables["input"] = 200;
            engine.AddDynamic("second", "input");
            engine.AddDynamic("total", "first + second + first");

            var total = (IDynamicExpression)engine["TOTAL"];
            Assert.That(total.Evaluate(), Is.EqualTo(400));
        }

        [Test]
        public void RejectsUnknownReferencesWithoutReservingTheName()
        {
            var engine = new SimpleCalcEngine();
            Assert.Throws<InvalidOperationException>(() => engine.AddDynamic("total", "missing + 1"));
            engine.AddDynamic("total", "42");
            Assert.That(((IDynamicExpression)engine["total"]).Evaluate(), Is.EqualTo(42));
        }

        [Test]
        public void DuplicateDoesNotReplaceTheOriginalAndClearAllowsReuse()
        {
            var engine = new SimpleCalcEngine();
            engine.AddGeneric<int>("value", "1");
            Assert.Throws<InvalidOperationException>(() => engine.AddDynamic("VALUE", "2"));
            Assert.That(((IGenericExpression<int>)engine["value"]).Evaluate(), Is.EqualTo(1));

            engine.Clear();
            Assert.That(engine["value"], Is.Null);
            engine.AddDynamic("value", "3");
            Assert.That(((IDynamicExpression)engine["value"]).Evaluate(), Is.EqualTo(3));
        }

        [Test]
        public void TrailingMemberAccessesAfterGroupsCallsAndIndexersAreNotTreatedAsDependencies()
        {
            var engine = new SimpleCalcEngine();
            engine.Context.Options.ParseCulture = System.Globalization.CultureInfo.InvariantCulture;
            engine.Context.Imports.AddType(typeof(string), "String");

            engine.AddGeneric<int>("idx", "1");
            engine.AddGeneric<int>("grouped", "(\"hello\").Length");
            engine.AddGeneric<int>("fromCall", "String.Concat(\"ab\", \"cde\").Length");

            engine.Context.Variables["items"] = new[] { "hello", "world!" };
            engine.AddGeneric<int>("fromIndex", "items[idx].Length");

            engine.Context.Variables["items"] = new[] { "hello", "world!" };
            engine.AddGeneric<int>("nestedArg", "items[0].Substring(0, grouped).Length");

            using (Assert.EnterMultipleScope())
            {
                Assert.That(((IGenericExpression<int>)engine["grouped"]).Evaluate(), Is.EqualTo(5));
                Assert.That(((IGenericExpression<int>)engine["fromCall"]).Evaluate(), Is.EqualTo(5));
                Assert.That(((IGenericExpression<int>)engine["fromIndex"]).Evaluate(), Is.EqualTo(6));
                Assert.That(((IGenericExpression<int>)engine["nestedArg"]).Evaluate(), Is.EqualTo(5));
            }
        }

        [Test]
        public void BareInTargetsAndPostParseErrorRecoveryLinkDependenciesCorrectly()
        {
            var engine = new SimpleCalcEngine();
            engine.Context.Variables["source"] = new[] { 1, 2, 3 };
            engine.AddGeneric<int[]>("numbers", "source");
            engine.AddGeneric<int>("target", "2");
            engine.AddGeneric<bool>("hasLiteral", "1 in numbers");
            engine.AddGeneric<bool>("hasTarget", "target in numbers");

            Assert.Catch<Exception>(() => engine.AddDynamic("broken", "1 +"));
            engine.AddGeneric<int>("afterError", "target + 1");

            using (Assert.EnterMultipleScope())
            {
                Assert.That(((IGenericExpression<bool>)engine["hasLiteral"]).Evaluate(), Is.True);
                Assert.That(((IGenericExpression<bool>)engine["hasTarget"]).Evaluate(), Is.True);
                Assert.That(((IGenericExpression<int>)engine["afterError"]).Evaluate(), Is.EqualTo(3));
            }
        }

        [Test]
        public void ResolvesUnqualifiedRootImportsOwnerMembersAndDynamicVariables()
        {
            var owner = new CalcOwner { Factor = 10 };
            var context = new ExpressionContext(owner);
            context.Imports.AddType(typeof(Math));
            context.Variables.ResolveVariableType += (_, args) =>
            {
                if (string.Equals(args.VariableName, "dyn", StringComparison.OrdinalIgnoreCase))
                {
                    args.VariableType = typeof(int);
                }
            };
            context.Variables.ResolveVariableValue += (_, args) =>
            {
                if (string.Equals(args.VariableName, "dyn", StringComparison.OrdinalIgnoreCase))
                {
                    args.VariableValue = 5;
                }
            };

            var engine = new SimpleCalcEngine { Context = context };
            engine.AddGeneric<double>("circumference", "2 * PI");
            engine.AddGeneric<int>("scaled", "Factor + dyn");
            engine.AddGeneric<double>("combined", "circumference + scaled");

            using (Assert.EnterMultipleScope())
            {
                Assert.That(((IGenericExpression<double>)engine["circumference"]).Evaluate(), Is.EqualTo(2 * Math.PI));
                Assert.That(((IGenericExpression<int>)engine["scaled"]).Evaluate(), Is.EqualTo(15));
                Assert.That(((IGenericExpression<double>)engine["combined"]).Evaluate(), Is.EqualTo(2 * Math.PI + 15));
                Assert.Throws<InvalidOperationException>(() => engine.AddDynamic("inaccessible", "Secret + 1"));
                Assert.Throws<InvalidOperationException>(() => engine.AddDynamic("unknown", "MissingName + 1"));
            }
        }

        [Test]
        public void CaseSensitiveContextPreservesDistinctIdentifierCasings()
        {
            var owner = new CalcOwner { Foo = 10 };
            var context = new ExpressionContext(owner);
            context.Options.CaseSensitive = true;
            context.Imports.AddType(typeof(Math));

            var engine = new SimpleCalcEngine { Context = context };
            engine.AddGeneric<int>("foo", "1");
            engine.AddGeneric<int>("sumOwner", "Foo + foo");
            engine.AddGeneric<int>("pi", "2");
            engine.AddGeneric<double>("sumImport", "PI + pi");

            using (Assert.EnterMultipleScope())
            {
                Assert.That(((IGenericExpression<int>)engine["sumOwner"]).Evaluate(), Is.EqualTo(11));
                Assert.That(((IGenericExpression<double>)engine["sumImport"]).Evaluate(), Is.EqualTo(Math.PI + 2));
                Assert.Throws<InvalidOperationException>(() => engine.AddGeneric<int>("wrongCase", "foo + FOO"));
            }
        }

        [Test]
        public void CaseSensitiveDynamicVariableDiffersFromEngineExpressionAndResolvesTypeOnce()
        {
            int resolveTypeCalls = 0;
            var context = new ExpressionContext();
            context.Options.CaseSensitive = true;
            context.Variables.ResolveVariableType += (_, args) =>
            {
                if (string.Equals(args.VariableName, "Foo", StringComparison.Ordinal))
                {
                    resolveTypeCalls++;
                    if (resolveTypeCalls == 1)
                    {
                        args.VariableType = typeof(int);
                    }
                }
            };
            context.Variables.ResolveVariableValue += (_, args) =>
            {
                if (string.Equals(args.VariableName, "Foo", StringComparison.Ordinal))
                {
                    args.VariableValue = 10;
                }
            };

            var engine = new SimpleCalcEngine { Context = context };
            engine.AddGeneric<int>("foo", "1");
            engine.AddGeneric<int>("sum", "Foo + foo");

            using (Assert.EnterMultipleScope())
            {
                Assert.That(resolveTypeCalls, Is.EqualTo(1));
                Assert.That(((IGenericExpression<int>)engine["sum"]).Evaluate(), Is.EqualTo(11));
            }
        }

        [Test]
        public void SyntaxErrorsInSimpleCalcEngineAndBatchLoaderThrowExpressionCompileException()
        {
            var simpleEngine = new SimpleCalcEngine();
            var dynError = Assert.Throws<ExpressionCompileException>(() => simpleEngine.AddDynamic("bad1", "1 +"));
            var genError = Assert.Throws<ExpressionCompileException>(() => simpleEngine.AddGeneric<int>("bad2", "1 +"));

            // Context remains usable after syntax error.
            simpleEngine.AddGeneric<int>("ok", "2 + 3");

            var calcEngine = new CalculationEngine();
            var loader = calcEngine.CreateBatchLoader();
            var ctx = new ExpressionContext();
            var batchError = Assert.Throws<ExpressionCompileException>(() => loader.Add("bad", "1 +", ctx));

            loader.Add("good", "4 + 5", ctx);
            calcEngine.BatchLoad(loader);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(dynError?.Reason, Is.EqualTo(CompileExceptionReason.SyntaxError));
                Assert.That(genError?.Reason, Is.EqualTo(CompileExceptionReason.SyntaxError));
                Assert.That(batchError?.Reason, Is.EqualTo(CompileExceptionReason.SyntaxError));
                Assert.That(((IGenericExpression<int>)simpleEngine["ok"]).Evaluate(), Is.EqualTo(5));
                Assert.That(calcEngine.GetResult<int>("good"), Is.EqualTo(9));
            }
        }

        [Test]
        public void TypeImportWithUseTypeNameAsNamespaceWorksInSimpleCalcEngineAndBatchLoader()
        {
            var simpleEngine = new SimpleCalcEngine();
            simpleEngine.Context.Imports.RootImport.Add(new TypeImport(typeof(Math), useTypeNameAsNamespace: true));
            simpleEngine.AddGeneric<double>("x", "Math.PI");

            var calcEngine = new CalculationEngine();
            var ctx = new ExpressionContext();
            ctx.Imports.RootImport.Add(new TypeImport(typeof(Math), useTypeNameAsNamespace: true));
            var loader = calcEngine.CreateBatchLoader();
            loader.Add("Math", "Math.PI", ctx);
            calcEngine.BatchLoad(loader);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(((IGenericExpression<double>)simpleEngine["x"]).Evaluate(), Is.EqualTo(Math.PI));
                Assert.That(calcEngine.GetResult<double>("Math"), Is.EqualTo(Math.PI));
            }
        }

        [Test]
        public void FailedAddDynamicOrAddGenericPreservesContextVariables()
        {
            var engine = new SimpleCalcEngine();
            engine.AddDynamic("a", "1");
            engine.Context.Variables["x"] = 42;

            // Duplicate name rejection must not clear Context.Variables.
            Assert.Throws<InvalidOperationException>(() => engine.AddDynamic("a", "x + 1"));
            Assert.That(engine.Context.Variables["x"], Is.EqualTo(42));

            // Compile-time type mismatch must not clear Context.Variables.
            Assert.Throws<ExpressionCompileException>(() => engine.AddDynamic("badType", "x AND true"));
            Assert.That(engine.Context.Variables["x"], Is.EqualTo(42));

            // Null expression name must not clear Context.Variables.
            Assert.Throws<ArgumentNullException>(() => engine.AddGeneric<int>(null!, "x + 1"));
            Assert.That(engine.Context.Variables["x"], Is.EqualTo(42));

            // Once an addition succeeds, Context.Variables is cleared as expected.
            engine.AddGeneric<int>("ok", "x + 1");
            using (Assert.EnterMultipleScope())
            {
                Assert.That(((IGenericExpression<int>)engine["ok"]).Evaluate(), Is.EqualTo(43));
                Assert.That(engine.Context.Variables.Count, Is.Zero);
            }
        }

        [Test]
        public void NullArgumentsThrowArgumentNullException()
        {
            var calcEngine = new CalculationEngine();
            var simpleEngine = new SimpleCalcEngine();

            using (Assert.EnterMultipleScope())
            {
                Assert.Throws<ArgumentNullException>(() => calcEngine.Recalculate(null!));
                Assert.Throws<ArgumentNullException>(() => simpleEngine.Context = null!);
                Assert.That(simpleEngine.Context, Is.Not.Null);
            }
        }

        private sealed class CalcOwner
        {
            public int Factor { get; set; }
            public int Foo { get; set; }
            private int Secret => 99;
        }
    }
}
