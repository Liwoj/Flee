using System;
using Flee.CalcEngine.PublicTypes;
using Flee.PublicTypes;
using NUnit.Framework;

namespace Flee.Test.CalcEngineTests
{
    [TestFixture]
    public class LongScriptTests
    {
        public class TestFunction
        {
			static public Decimal Price(String s)
            {
				return 1.0m;
            }

			static public Decimal First(params object[] args)
            {
				return (Decimal)args[0];
            }
        }

        private static ExpressionContext CreateContext()
        {
            var context = new ExpressionContext();
            context.Options.ParseCulture = System.Globalization.CultureInfo.InvariantCulture;
            context.Imports.AddType(typeof(TestFunction));
            context.Imports.AddType(typeof(Math));
            context.Imports.AddType(typeof(Convert));
            context.Imports.AddType(typeof(string));
            return context;
        }

        [Test]
        public void LongScriptWithManyFunctions()
        {
			//var script = System.IO.File.ReadAllText(@"test\Flee.Test\TestScripts\LongScriptWithManyFunctions.js");
			var script = @"If((""LongTextToPushScriptLengthOver256CharactersJustToMakeSureItDoesntMatter"")=""C"", 
	(
	If((""D"") = ""E"",
			2,
			3
		)
	),
    (
	If((""D"") = ""E"",
			Ceiling((((((4000) / 46.228) + 8) * 46.228) * 3) + 5126) + 1471 / 304.8 + 20,
			Ceiling(((((((((4000) / 46.228) + 8) * 46.228) * 3) + 5126) + 1217) / 304.8) + 20)
		)
	)
)";
			
			var expr = CreateContext().CompileDynamic(script);
			var result = expr.Evaluate();

			Assert.That(result, Is.EqualTo(84.0d));
		}


		[Test]
		public void FailingLongScriptWithManyFunctions()
		{
			//var script = System.IO.File.ReadAllText(@"test\Flee.Test\TestScripts\FailingLongScriptWithManyFunctions.js");
			var script = @"
If(""A"" = ""A"",
			(
				If((""LongTextToPushScriptLengthOver256CharactersJustToMakeSureItDoesntMatter"") = ""C"",
					(
						If((""D"") = ""E"",
							2,
							3
						)
					),
					(
						If((""D"") = ""E"",
							Ceiling((((((4000) / 46.228) + 8) * 46.228) * 3) + 5126) + 1471 / 304.8 + 20,
							Ceiling(((((((((4000) / 46.228) + 8) * 46.228) * 3) + 5126) + 1217) / 304.8) + 20)
						)
					)
				)
	),0
  )
";
			var expr = CreateContext().CompileDynamic(script);
			var result = expr.Evaluate();

			Assert.That(result, Is.EqualTo(84.0d));
		}

		[Test]
		public void NestedConditionalsForLongBranches()
		{
			//var script = System.IO.File.ReadAllText(@"test\Flee.Test\TestScripts\NestedConditionals.js");
			var script = @"IF(2.1 <> 2.1, 
IF(2.1 > 2.1, 2.1, 
IF(2.1 > 2.1 AND 2.1 <= 2.1, 2.1, 
IF(2.1 > 2.1 AND 2.1 <= 2.1, 2.1, 2.1))), 
IF(2.1 > 2.1, 2.1, 
IF(2.1 > 2.1 AND 2.1 <= 2.1, 2.1, 
IF(2.1 > 2.1 AND 2.1 <= 2.1, 2.1, 2.1))))";
			var expr = CreateContext().CompileDynamic(script);
			var result = expr.Evaluate();

			Assert.That(Convert.ToDecimal(result), Is.EqualTo(2.1d));
		}

		[Test]
		public void ShortCircuitLongBranches()
		{
			//var script = System.IO.File.ReadAllText(@"test\Flee.Test\TestScripts\NestedConditionals.js");
			var script = @"IF(
1 = 2 AND (16 * 24 + 8 * -1 < 0 OR 1+1+1+1+1+1+1+1+1+1+1+1+2+3+4+5+6+7+8+9+1+2+3+4+5+6+7+8+9+1+2+3+4+5+6+7+8+9+1+2+3*3-900 < 0)
AND (5*6+13-6*9-3+1+2+3+4+5+6+7+8 = 5+6+7+8+9+1+2+3+4+5+6+1+2+3+4+9-48 OR 6+5+2+3+8+1*9-6*7 > 8+6*4*(15-6)*(5+1+1+1+1+1+1+1+2))
,
1.4d,2.6d
)";
			var expr = CreateContext().CompileDynamic(script);
			var result = expr.Evaluate();

			Assert.That(result, Is.EqualTo(2.6d));
		}


static string crashscript= @"
if(ceiling(First(6.29,if(6.39<100.01,6.39*0.66,6.39*.25)))-.01 = 10.99, ceiling(First(6.29,if(6.39<100.01,6.39*0.66,6.39*.25)))-.01 + 1,
if(ceiling(First(6.29,if(6.39<100.01,6.39*0.66,6.39*.25)))-.01 = 20.99, ceiling(First(6.29,if(6.39<100.01,6.39*0.66,6.39*.25)))-.01 + 1,
if(ceiling(First(6.29,if(6.39<100.01,6.39*0.66,6.39*.25)))-.01 = 30.99, ceiling(First(6.29,if(6.39<100.01,6.39*0.66,6.39*.25)))-.01 + 1,
if(ceiling(First(6.29,if(6.39<100.01,6.39*0.66,6.39*.25)))-.01 = 40.99, ceiling(First(6.29,if(6.39<100.01,6.39*0.66,6.39*.25)))-.01 + 1,
if(ceiling(First(6.29,if(6.39<100.01,6.39*0.66,6.39*.25)))-.01 = 50.99, ceiling(First(6.29,if(6.39<100.01,6.39*0.66,6.39*.25)))-.01 + 1,
if(ceiling(First(6.29,if(6.39<100.01,6.39*0.66,6.39*.25)))-.01 = 60.99, ceiling(First(6.29,if(6.39<100.01,6.39*0.66,6.39*.25)))-.01 + 1,
if(ceiling(First(6.29,if(6.39<100.01,6.39*0.66,6.39*.25)))-.01 = 70.99, ceiling(First(6.29,if(6.39<100.01,6.39*0.66,6.39*.25)))-.01 + 1,
if(ceiling(First(6.29,if(6.39<100.01,6.39*0.66,6.39*.25)))-.01 = 80.99, ceiling(First(6.29,if(6.39<100.01,6.39*0.66,6.39*.25)))-.01 + 1,
if(ceiling(First(6.29,if(6.39<100.01,6.39*0.66,6.39*.25)))-.01 = 90.99, ceiling(First(6.29,if(6.39<100.01,6.39*0.66,6.39*.25)))-.01 + 1,";



		[Test]
		public void CrashTest()
		{
			var context = CreateContext();
			context.Options.RealLiteralDataType = RealLiteralDataType.Decimal;
			var ex = Assert.Throws<ExpressionCompileException>(() => context.CompileDynamic(crashscript));
			Assert.That(ex?.Reason, Is.EqualTo(CompileExceptionReason.SyntaxError));
		}


		[Test]
		public void SeparatorExpressionParse()
		{
			var context = new ExpressionContext();
			context.Options.ParseCulture = new System.Globalization.CultureInfo("de-DE");
			context.ParserOptions.RecreateParser();
			var script = @"If(2,57 < 2,7; 3,57; 1000)";
			var expr = context.CompileDynamic(script);
			var result = expr.Evaluate();

			Assert.That(result, Is.EqualTo(3.57d));
		}


		[Test]
		public void StringTest()
        {
			var e = CreateContext().CompileDynamic("\"TEST\".Substring(0,2)");
			var result = e.Evaluate();

			Assert.That(result, Is.EqualTo("TE"));
		}


		[Test]
		public void DivideByZero()
        {
			var context = new ExpressionContext();
			context.Options.IntegersAsDoubles = true;

			var script = @"1 / (1/0)";
			var expr = context.CompileDynamic(script);
			var result = expr.Evaluate();

			Assert.That(result, Is.Zero);
		}

	}
}
