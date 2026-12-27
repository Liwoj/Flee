using System.Text.Json;
using Flee.PublicTypes;
using FormulaExamples.Loyalty;
using NUnit.Framework;

namespace Flee.Documentation.Tests;

public class VariableExamplesTests
{
    private record Stock(int Available, int Requested, bool CanShip);
    private record Assignment(string Type, string Value, bool Accepted);

    private static T[] Rows<T>(string file) =>
        JsonSerializer.Deserialize<T[]>(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, file)),
            JsonSerializerOptions.Web) ?? throw new InvalidDataException(file);

    [Test]
    public void SameRuleReadsUpdatedStock()
    {
        Stock[] orders = Rows<Stock>("stock-results.json");
        Assert.That(orders, Has.Length.GreaterThanOrEqualTo(6));
        Assert.That(StockChecks.Run(orders.Select(o => (o.Available, o.Requested))),
            Is.EqualTo(orders.Select(o => o.CanShip)));
    }

    [TestCase(9, 9, true)]
    [TestCase(9, 10, false)]
    [TestCase(9, 0, false)]
    public void CheckStock(int available, int requested, bool expected) =>
        Assert.That(new Inventory().CanShip(available, requested), Is.EqualTo(expected));

    [Test]
    public void RegistrationAndUpdates()
    {
        VariableCollection v = new ExpressionContext().Variables;
        v.Add("weight", 2m);
        Assert.Throws<ArgumentException>(() => v.Add("weight", 4m));
        Assert.Throws<ArgumentException>(() => v.DefineVariable("weight", typeof(decimal)));
        Assert.That(v["weight"], Is.EqualTo(2m));
        v["weight"] = 4m;
        Assert.That(v["weight"], Is.EqualTo(4m));
        v["available"] = 7;
        Assert.Throws<ArgumentException>(() => v["available"] = 7m);
        Assert.That(v.GetVariableType("available"), Is.EqualTo(typeof(int)));
        Assert.That(v["available"], Is.EqualTo(7));
    }

    [TestCase(true, false)]
    [TestCase(true, true)]
    [TestCase(false, false)]
    [TestCase(false, true)]
    public void ExpressionVariablesReadTheirOwnInputsAndAllowReplacement(bool generic, bool clone)
    {
        var inputs = new ExpressionContext();
        inputs.Variables["units"] = 2;
        IExpression Compile(string formula)
        {
            IExpression expression = generic
                ? inputs.CompileGeneric<decimal>(formula)
                : inputs.CompileDynamic(formula);
            return clone ? expression.Clone() : expression;
        }

        var context = new ExpressionContext();
        IExpression subtotal = Compile("units * 12m");
        context.Variables.Add("subtotal", subtotal);
        IGenericExpression<decimal> total = context.CompileGeneric<decimal>("subtotal + 5m");
        Assert.That(total.Evaluate(), Is.EqualTo(29m));

        subtotal.Context.Variables["units"] = 3;
        Assert.That(context.Variables["subtotal"], Is.SameAs(subtotal));
        Assert.That(context.Variables.GetVariableType("subtotal"), Is.EqualTo(typeof(decimal)));
        Assert.That(context.CompileDynamic("subtotal").Evaluate(), Is.EqualTo(36m));
        Assert.That(total.Evaluate(), Is.EqualTo(41m));

        IExpression replacement = Compile("10m");
        context.Variables["subtotal"] = replacement;
        Assert.That(context.Variables["subtotal"], Is.SameAs(replacement));
        Assert.That(total.Evaluate(), Is.EqualTo(15m));
    }

    [Test]
    public void OnlyTheExpressionIsReevaluatedOnEveryRead()
    {
        var counter = new FormulaExamples.CalculationModels.Counter();
        var context = new ExpressionContext(counter);
        IGenericExpression<int> item = context.CompileGeneric<int>("Read()");
        context.Variables["item"] = item;
        Assert.That(context.Variables["item"], Is.SameAs(item));
        Assert.That(counter.Calls, Is.Zero);

        context.Variables["saved"] = item.Evaluate();
        IGenericExpression<int> total = context.CompileGeneric<int>("item + item + saved + saved");
        Assert.That(counter.Calls, Is.EqualTo(1));
        Assert.That(total.Evaluate(), Is.EqualTo(20));
        Assert.That(counter.Calls, Is.EqualTo(3));
    }

    [Test]
    public void AssignmentCompatibility()
    {
        Assignment[] rows = Rows<Assignment>("assignments.json");
        Assert.That(rows, Is.Not.Empty);
        foreach (Assignment row in rows)
        {
            VariableCollection v = new ExpressionContext().Variables;
            Type type = row.Type switch
            {
                "int" => typeof(int),
                "long" => typeof(long),
                "decimal" => typeof(decimal),
                "int?" => typeof(int?),
                "Customer" => typeof(Customer),
                "PremiumCustomer" => typeof(PremiumCustomer),
                _ => throw new InvalidDataException(row.Type)
            };
            object value = row.Value switch
            {
                "7" => 7,
                "7L" => 7L,
                "7m" => 7m,
                "new PremiumCustomer(120)" => new PremiumCustomer(120),
                "new Customer(50)" => new Customer(50),
                _ => throw new InvalidDataException(row.Value)
            };
            v.DefineVariable("x", type);
            if (row.Accepted)
            {
                v["x"] = value;
                Assert.That(v["x"], Is.EqualTo(value), row.ToString());
            }
            else
            {
                Assert.Throws<ArgumentException>(() => v["x"] = value, row.ToString());
            }

            Assert.That(v.GetVariableType("x"), Is.EqualTo(type));
        }
    }

    [Test]
    public void ObjectInputs()
    {
        Assert.That(VariableExamples.CheckCustomers(), Is.EqualTo((true, false)));
        VariableCollection v = new ExpressionContext().Variables;
        v["customer"] = new PremiumCustomer(120);
        Assert.That(v.GetVariableType("customer"), Is.EqualTo(typeof(PremiumCustomer)));
        Assert.Throws<ArgumentException>(() => v["customer"] = new Customer(50));
    }

    [Test]
    public void MissingAndDefaultValues()
    {
        VariableCollection v = new ExpressionContext().Variables;
        Assert.Throws<ArgumentNullException>(() => v["label"] = null!);
        Assert.That(v.ContainsKey("label"), Is.False);
        Assert.That(v.TryGetValue("label", out _), Is.False);
        Assert.Throws<ArgumentException>(() => _ = v["label"]);
        Assert.Throws<ArgumentException>(() => v.GetVariableType("label"));
        v.DefineVariable("label", typeof(string));
        Assert.That(v.TryGetValue("label", out object? label), Is.True);
        Assert.That(label, Is.Null);
        v["label"] = "Gift";
        v["label"] = null!;
        Assert.That(v["label"], Is.Null);
        v.DefineVariable("quantity", typeof(int));
        Assert.That(v["quantity"], Is.EqualTo(0));
        v["quantity"] = 7;
        v["quantity"] = null!;
        Assert.That(v["quantity"], Is.EqualTo(0));
    }

    [Test]
    public void NullableInputs()
    {
        Assert.That(VariableExamples.ReadQuantity(), Is.EqualTo((4, 0)));
        var c = new ExpressionContext();
        c.Variables.DefineVariable("quantity", typeof(int?));
        IGenericExpression<bool> present = c.CompileGeneric<bool>("quantity.HasValue");
        c.Variables["quantity"] = 4;
        Assert.That(present.Evaluate(), Is.True);
        c.Variables["quantity"] = null!;
        Assert.That(present.Evaluate(), Is.False);
        Assert.That(c.Variables["quantity"], Is.Null);
        Assert.That(c.Variables.GetVariableType("quantity"), Is.EqualTo(typeof(int?)));
    }

    [TestCase("quantity + 1")]
    [TestCase("quantity > 0")]
    [TestCase("quantity = null")]
    public void NullableOperators(string text)
    {
        var c = new ExpressionContext();
        c.Variables.DefineVariable("quantity", typeof(int?));
        ExpressionCompileException? error = Assert.Throws<ExpressionCompileException>(() => c.CompileDynamic(text));
        Assert.That(error!.Reason, Is.EqualTo(CompileExceptionReason.TypeMismatch));
    }

    [Test]
    public void RemovalBeforeAndAfterCompilation()
    {
        var c = new ExpressionContext();
        c.Variables["quantity"] = 7;
        IGenericExpression<int> expression = c.CompileGeneric<int>("quantity");
        c.Variables.Remove("quantity");
        ExpressionCompileException? error = Assert.Throws<ExpressionCompileException>(() => c.CompileGeneric<int>("quantity"));
        Assert.That(error!.Reason, Is.EqualTo(CompileExceptionReason.UndefinedName));
        Assert.That(VariableExamples.RemoveInput(), Is.Zero);
        c.Variables.ResolveVariableValue += (_, e) => e.VariableValue = 5;
        Assert.That(expression.Evaluate(), Is.EqualTo(5));
    }
}
