using System;
using Flee.PublicTypes;

var context = new ExpressionContext();
var expression = context.CompileGeneric<int>("2 + 3");

Console.WriteLine(expression.Evaluate());
