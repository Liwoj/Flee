using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using Flee.PublicTypes;
using NUnit.Framework;

namespace Flee.Test.ExpressionTests
{
    [TestFixture]
    public class CollectionTests
    {
        [Test]
        public void NestedIndexersReadCurrentDictionaryAndArrayValues()
        {
            var context = new ExpressionContext();
            var positions = new Dictionary<string, int> { ["prior"] = 0, ["current"] = 1 };
            context.Variables["positions"] = positions;
            context.Variables["amounts"] = new[] { 10.0, 25.5 };
            var delta = context.CompileDynamic("amounts[positions[\"current\"]] - amounts[positions[\"prior\"]]");

            Assert.That(delta.Evaluate(), Is.EqualTo(15.5));
            positions["current"] = 0;
            Assert.That(delta.Evaluate(), Is.Zero);
        }

        [TestCase("dates[0].Year", 2026)]
        [TestCase("names[1].Length", 3)]
        [TestCase("numbers[0]", 42)]
        [TestCase("names[0][1]", 'b')]
        public void IndexersSupportValueAndReferenceTypeMembers(string formula, object expected)
        {
            var context = new ExpressionContext();
            context.Variables["dates"] = new[] { new DateTime(2026, 1, 1) };
            context.Variables["names"] = new[] { "ab", "xyz" };
            context.Variables["numbers"] = new List<int> { 42 };

            var result = context.CompileDynamic(formula).Evaluate();

            Assert.That(result, Is.TypeOf(expected.GetType()));
            Assert.That(result, Is.EqualTo(expected));
        }

        [TestCase("items[true]")]
        [TestCase("items[1, 2]")]
        [TestCase("\"text\" in items")]
        [TestCase("1 in number")]
        public void IncompatibleCollectionOperationsFailAtCompilation(string formula)
        {
            var context = new ExpressionContext();
            context.Options.ParseCulture = CultureInfo.InvariantCulture;
            context.Variables["items"] = new[] { 1, 2 };
            context.Variables["number"] = 1;

            var error = Assert.Throws<ExpressionCompileException>(() => context.CompileDynamic(formula));
            Assert.That(error!.Reason, Is.EqualTo(CompileExceptionReason.TypeMismatch));
        }

        [TestCase("matrix[0]")]
        [TestCase("matrix[0, 1]")]
        [TestCase("cube[0]")]
        [TestCase("nonZero[1]")]
        public void MultidimensionalAndNonZeroBoundArrayIndexersFailAtCompilation(string formula)
        {
            var context = new ExpressionContext();
            context.Options.ParseCulture = CultureInfo.InvariantCulture;
            context.Variables["matrix"] = new int[,] { { 77, 88 }, { 99, 100 } };
            context.Variables["cube"] = new int[2, 2, 2];
            context.Variables["nonZero"] = Array.CreateInstance(typeof(int), new[] { 3 }, new[] { 1 });

            var error = Assert.Throws<ExpressionCompileException>(() => context.CompileDynamic(formula));
            Assert.That(error!.Reason, Is.EqualTo(CompileExceptionReason.TypeMismatch));
        }

        [Test]
        public void JaggedArraysSupportChainedSingleDimensionalIndexing()
        {
            var context = new ExpressionContext();
            context.Variables["jagged"] = new[] { new[] { 10, 20 }, new[] { 30, 40 } };

            Assert.That(context.CompileGeneric<int>("jagged[1][0]").Evaluate(), Is.EqualTo(30));
        }

        [Test]
        public void ArrayBoundsAreCheckedAtEvaluation()
        {
            var context = new ExpressionContext();
            context.Variables["values"] = new[] { 10 };
            context.Variables["index"] = 1;
            var expression = context.CompileDynamic("values[index]");

            Assert.Throws<IndexOutOfRangeException>(() => expression.Evaluate());
            context.Variables["index"] = 0;
            Assert.That(expression.Evaluate(), Is.EqualTo(10));
        }

        [Test]
        public void InUsesDictionaryKeysForAnInterfaceVariable()
        {
            var context = new ExpressionContext();
            context.Variables.DefineVariable("map", typeof(IDictionary<int, int>));
            context.Variables["map"] = new Dictionary<int, int> { [2] = 3 };
            var expression = context.CompileGeneric<bool>("2 in map");

            Assert.That(expression.Evaluate(), Is.True);
            context.Variables["map"] = new Dictionary<int, int> { [3] = 2 };
            Assert.That(expression.Evaluate(), Is.False);
        }

        // A dictionary can expose its collection of pairs before IDictionary in reflection.
        public interface IMap : ICollection<KeyValuePair<string, int>>, IDictionary<string, int> { }

        private sealed class Map : Dictionary<string, int>, IMap { }

        [Test]
        public void InPrefersDictionaryKeysOverTheInheritedCollectionOfPairs()
        {
            var context = new ExpressionContext();
            context.Variables.DefineVariable("map", typeof(IMap));
            context.Variables["map"] = new Map { ["key"] = 42 };

            Assert.That(context.CompileGeneric<bool>("\"key\" in map").Evaluate(), Is.True);
            var error = Assert.Throws<ExpressionCompileException>(() => context.CompileDynamic("42 in map"));
            Assert.That(error!.Reason, Is.EqualTo(CompileExceptionReason.TypeMismatch));
        }

        [Test]
        public void InUsesTheDeclaredCollectionElementType()
        {
            var context = new ExpressionContext();
            context.Variables.DefineVariable("numbers", typeof(ICollection<long>));
            context.Variables["numbers"] = new List<long> { 2L };

            Assert.That(context.CompileGeneric<bool>("2 in numbers").Evaluate(), Is.True);
            var error = Assert.Throws<ExpressionCompileException>(() => context.CompileDynamic("\"2\" in numbers"));
            Assert.That(error!.Reason, Is.EqualTo(CompileExceptionReason.TypeMismatch));
        }

        [Test]
        public void InSearchesOnlyTheSelectedArraySegment()
        {
            var context = new ExpressionContext();
            context.Variables["segment"] = new ArraySegment<int>(new[] { 1, 2, 3 }, 1, 2);

            Assert.That(context.CompileGeneric<bool>("2 in segment").Evaluate(), Is.True);
            Assert.That(context.CompileGeneric<bool>("1 in segment").Evaluate(), Is.False);
        }

        [Test]
        public void InSearchesNonGenericListElementsAndDictionaryKeys()
        {
            var context = new ExpressionContext();
            context.Variables["items"] = new ArrayList { 2, "text" };
            context.Variables["map"] = new Hashtable { [2] = 3 };

            Assert.That(context.CompileGeneric<bool>("2 in items").Evaluate(), Is.True);
            Assert.That(context.CompileGeneric<bool>("\"text\" in items").Evaluate(), Is.True);
            Assert.That(context.CompileGeneric<bool>("2 in map").Evaluate(), Is.True);
            Assert.That(context.CompileGeneric<bool>("3 in map").Evaluate(), Is.False);
        }

        [Test]
        public void InSearchesListElementsAndDictionaryKeys()
        {
            var context = new ExpressionContext();
            context.Variables["numbers"] = new List<int> { 2, 3 };
            context.Variables["map"] = new Dictionary<int, int> { [2] = 3 };
            context.Variables["key"] = 2;
            var inList = context.CompileGeneric<bool>("key in numbers");
            var inMap = context.CompileGeneric<bool>("key in map");

            Assert.That(inList.Evaluate(), Is.True);
            Assert.That(inMap.Evaluate(), Is.True);
            context.Variables["key"] = 3;
            Assert.That(inList.Evaluate(), Is.True);
            Assert.That(inMap.Evaluate(), Is.False);
        }

        [Test]
        public void CustomStructArraysLoadAndStoreInParamArraysCorrectly()
        {
            var context = new ExpressionContext();
            context.Options.ParseCulture = CultureInfo.InvariantCulture;
            context.Imports.AddType(typeof(StructArrayHelpers));
            var guid = Guid.NewGuid();
            context.Variables["pairs"] = new[] { new ValuePair(3, 4), new ValuePair(10, 20) };
            context.Variables["guids"] = new[] { guid };
            context.Variables["nullables"] = new int?[] { 7, null };
            context.Variables["chars"] = new[] { '\u9000', 'A' };
            context.Variables["p1"] = new ValuePair(1, 2);
            context.Variables["p2"] = new ValuePair(5, 6);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(context.CompileGeneric<ValuePair>("pairs[0]").Evaluate(), Is.EqualTo(new ValuePair(3, 4)));
                Assert.That(context.CompileGeneric<int>("pairs[1].SumPair()").Evaluate(), Is.EqualTo(30));
                Assert.That(context.CompileGeneric<Guid>("guids[0]").Evaluate(), Is.EqualTo(guid));
                Assert.That(context.CompileGeneric<int?>("nullables[0]").Evaluate(), Is.EqualTo(7));
                Assert.That(context.CompileGeneric<int?>("nullables[1]").Evaluate(), Is.Null);
                // Guard against accidental sign extension when loading chars above U+7FFF (ldelem.u2 vs ldelem.i2)
                Assert.That(context.CompileGeneric<char>("chars[0]").Evaluate(), Is.EqualTo('\u9000'));
                Assert.That(context.CompileGeneric<int>("cast(chars[0], int)").Evaluate(), Is.EqualTo(0x9000));
                Assert.That(context.CompileGeneric<int>("SumPairs(p1, p2)").Evaluate(), Is.EqualTo(14));
            }
        }

        [Test]
        public void InListSearchRejectsNonBooleanOverloadedEquality()
        {
            var context = new ExpressionContext();
            context.Options.ParseCulture = CultureInfo.InvariantCulture;
            context.Variables["a"] = new TriStateValue(1);
            context.Variables["b"] = new TriStateValue(2);
            context.Variables["sql1"] = new System.Data.SqlTypes.SqlInt32(1);
            context.Variables["sql2"] = new System.Data.SqlTypes.SqlInt32(2);
            context.Variables["b1"] = new BoolEquatableValue(1);
            context.Variables["b2"] = new BoolEquatableValue(2);

            using (Assert.EnterMultipleScope())
            {
                var triErr = Assert.Throws<ExpressionCompileException>(() => context.CompileDynamic("a in (b)"));
                Assert.That(triErr?.Reason, Is.EqualTo(CompileExceptionReason.TypeMismatch));

                var sqlErr = Assert.Throws<ExpressionCompileException>(() => context.CompileDynamic("sql1 in (sql2)"));
                Assert.That(sqlErr?.Reason, Is.EqualTo(CompileExceptionReason.TypeMismatch));

                // Direct comparison still works and returns the overloaded operator's type.
                Assert.That(context.CompileDynamic("a = b").Evaluate(), Is.TypeOf<TriStateResult>());

                // Overloaded equality returning bool continues to work with list IN.
                Assert.That(context.CompileGeneric<bool>("b1 in (b2, b1)").Evaluate(), Is.True);
                Assert.That(context.CompileGeneric<bool>("b1 in (b2)").Evaluate(), Is.False);
            }
        }

        [Test]
        public void InListModeSupportsImplicitNumericConversionsAndEnums()
        {
            var context = new ExpressionContext();
            context.Options.ParseCulture = CultureInfo.InvariantCulture;
            context.Imports.AddType(typeof(DayOfWeek), "DayOfWeek");
            context.Variables["b"] = (byte)50;
            context.Variables["sb"] = (sbyte)-10;

            using (Assert.EnterMultipleScope())
            {
                Assert.That(context.CompileGeneric<bool>("100 in (100.0, 200.0, 300.0)").Evaluate(), Is.True);
                Assert.That(context.CompileGeneric<bool>("100 in (110.0, 200.0, 300.0)").Evaluate(), Is.False);
                Assert.That(context.CompileGeneric<bool>("100.0 in (100)").Evaluate(), Is.True);
                Assert.That(context.CompileGeneric<bool>("b in (50, 100)").Evaluate(), Is.True);
                Assert.That(context.CompileGeneric<bool>("sb in (1, 2, -10)").Evaluate(), Is.True);
                Assert.That(context.CompileGeneric<bool>("DayOfWeek.Friday in (DayOfWeek.Sunday, DayOfWeek.Wednesday, DayOfWeek.Friday)").Evaluate(), Is.True);
                Assert.That(context.CompileGeneric<bool>("DayOfWeek.Monday in (DayOfWeek.Sunday, DayOfWeek.Friday)").Evaluate(), Is.False);
            }
        }

        [Test]
        public void MultiArgumentAndParamsIndexersWorkOnClassesAndStructs()
        {
            var context = new ExpressionContext();
            context.Options.ParseCulture = CultureInfo.InvariantCulture;
            context.Variables["cls"] = new MultiArgIndexerClass();
            context.Variables["str"] = new MultiArgIndexerStruct();

            using (Assert.EnterMultipleScope())
            {
                Assert.That(context.CompileGeneric<int>("cls[0, \"s\"].Year").Evaluate(), Is.EqualTo(2007));
                Assert.That(context.CompileGeneric<int>("str[0, \"s\"].Year").Evaluate(), Is.EqualTo(2007));
                Assert.That(context.CompileGeneric<int>("str[\"s\", 100]").Evaluate(), Is.EqualTo(200));
                Assert.That(context.CompileGeneric<int>("cls[\"s\", 100, 200, 300]").Evaluate(), Is.EqualTo(600));
            }
        }

        [Test]
        public void InSupportsMemberAccessIndexersCallsAndSpecialFunctions()
        {
            var primary = new InTargetOrder(
                1,
                new List<string> { "Tea", "Milk" },
                new Dictionary<string, decimal> { ["usd"] = 10m },
                new InTargetCustomer(new[] { "VIP", "Retail" }));
            var secondary = new InTargetOrder(
                2,
                new List<string> { "Cake" },
                new Dictionary<string, decimal> { ["eur"] = 20m },
                new InTargetCustomer(new[] { "Wholesale" }));

            var context = new ExpressionContext(new InTargetOwner(primary, secondary));
            context.Options.ParseCulture = CultureInfo.InvariantCulture;
            context.Imports.AddType(typeof(IList));
            context.Imports.AddType(typeof(InTargetOrder));
            context.Imports.AddType(typeof(InTargetOrder), "OrderType");
            context.Variables["order"] = primary;
            context.Variables["backup"] = secondary;
            context.Variables["orders"] = new[] { primary, secondary };
            context.Variables["jagged"] = new[] { new[] { 1, 2 }, new[] { 3, 4 } };
            context.Variables["usePrimary"] = true;
            context.Variables.DefineVariable("boxedItems", typeof(object));
            context.Variables["boxedItems"] = primary.Items;
            context.Variables.DefineVariable("boxedOrder", typeof(object));
            context.Variables["boxedOrder"] = primary;

            var conditionalItems = context.CompileGeneric<bool>("\"Tea\" in if(usePrimary, order.Items, backup.Items)");
            var conditionalMember = context.CompileGeneric<bool>("\"Tea\" in if(usePrimary, order, backup).Items");

            using (Assert.EnterMultipleScope())
            {
                // Property and nested property chains
                Assert.That(context.CompileGeneric<bool>("\"Tea\" in order.Items").Evaluate(), Is.True);
                Assert.That(context.CompileGeneric<bool>("\"Coffee\" in order.Items").Evaluate(), Is.False);
                Assert.That(context.CompileGeneric<bool>("\"VIP\" in order.Customer.Tags").Evaluate(), Is.True);
                Assert.That(context.CompileGeneric<bool>("\"usd\" in order.Prices").Evaluate(), Is.True);
                Assert.That(context.CompileGeneric<bool>("\"eur\" in order.Prices").Evaluate(), Is.False);

                // Indexers and indexed member chains
                Assert.That(context.CompileGeneric<bool>("\"Tea\" in orders[0].Items").Evaluate(), Is.True);
                Assert.That(context.CompileGeneric<bool>("\"Cake\" in orders[1].Items").Evaluate(), Is.True);
                Assert.That(context.CompileGeneric<bool>("\"Tea\" in orders[1].Items").Evaluate(), Is.False);
                Assert.That(context.CompileGeneric<bool>("3 in jagged[1]").Evaluate(), Is.True);
                Assert.That(context.CompileGeneric<bool>("3 in jagged[0]").Evaluate(), Is.False);

                // Root and member function calls
                Assert.That(context.CompileGeneric<bool>("\"Tea\" in GetItems()").Evaluate(), Is.True);
                Assert.That(context.CompileGeneric<bool>("\"Tea\" in order.GetItems()").Evaluate(), Is.True);
                Assert.That(context.CompileGeneric<bool>("\"Cake\" in GetOrder(1).Items").Evaluate(), Is.True);

                // Static member access
                Assert.That(context.CompileGeneric<bool>("\"Water\" in OrderType.DefaultItems").Evaluate(), Is.True);

                // Special functions (if, cast) with and without trailing member access
                Assert.That(conditionalItems.Evaluate(), Is.True);
                Assert.That(conditionalMember.Evaluate(), Is.True);
                context.Variables["usePrimary"] = false;
                Assert.That(conditionalItems.Evaluate(), Is.False);
                Assert.That(conditionalMember.Evaluate(), Is.False);
                Assert.That(context.CompileGeneric<bool>("\"Tea\" in cast(boxedItems, IList)").Evaluate(), Is.True);
                Assert.That(context.CompileGeneric<bool>("\"Tea\" in cast(boxedOrder, InTargetOrder).Items").Evaluate(), Is.True);

                // Logical operator combination
                Assert.That(context.CompileGeneric<bool>("not \"Coffee\" in order.Items and \"Tea\" in order.Items").Evaluate(), Is.True);
            }
        }

        [Test]
        public void InMemberTargetReportsTypeMismatchOnResolvedMemberAndPreservesListParentheses()
        {
            var order = new InTargetOrder(
                1,
                new List<string> { "Tea" },
                new Dictionary<string, decimal>(),
                new InTargetCustomer(Array.Empty<string>()));

            var context = new ExpressionContext();
            context.Options.ParseCulture = CultureInfo.InvariantCulture;
            context.Variables["order"] = order;

            using (Assert.EnterMultipleScope())
            {
                var nonCollection = Assert.Throws<ExpressionCompileException>(() => context.CompileDynamic("\"Tea\" in order.Id"));
                Assert.That(nonCollection!.Reason, Is.EqualTo(CompileExceptionReason.TypeMismatch));
                Assert.That(nonCollection.Message, Does.Contain("Int32"));

                var wrongOperand = Assert.Throws<ExpressionCompileException>(() => context.CompileDynamic("42 in order.Items"));
                Assert.That(wrongOperand!.Reason, Is.EqualTo(CompileExceptionReason.TypeMismatch));

                // Parentheses remain a list target, not a grouped collection target:
                // "Tea" in (order.Items) compares the string to the List<string> reference (false),
                // rather than searching order.Items (which would be true).
                Assert.That(context.CompileGeneric<bool>("1 in (1)").Evaluate(), Is.True);
                Assert.That(context.CompileGeneric<bool>("\"Tea\" in (order.Items)").Evaluate(), Is.False);
                var listTypeMismatch = Assert.Throws<ExpressionCompileException>(() => context.CompileDynamic("1 in (order.Items)"));
                Assert.That(listTypeMismatch!.Reason, Is.EqualTo(CompileExceptionReason.TypeMismatch));
            }
        }
    }

    public sealed class InTargetCustomer
    {
        public string[] Tags { get; }
        public InTargetCustomer(string[] tags) => Tags = tags;
    }

    public sealed class InTargetOrder
    {
        public static string[] DefaultItems { get; } = new[] { "Water" };
        public int Id { get; }
        public List<string> Items { get; }
        public Dictionary<string, decimal> Prices { get; }
        public InTargetCustomer Customer { get; }

        public InTargetOrder(int id, List<string> items, Dictionary<string, decimal> prices, InTargetCustomer customer)
        {
            Id = id;
            Items = items;
            Prices = prices;
            Customer = customer;
        }

        public IList<string> GetItems() => Items;
    }

    public sealed class InTargetOwner
    {
        private readonly InTargetOrder[] _orders;

        public InTargetOwner(params InTargetOrder[] orders) => _orders = orders;

        public IList<string> GetItems() => _orders[0].Items;
        public InTargetOrder GetOrder(int index) => _orders[index];
    }

    public sealed class MultiArgIndexerClass
    {
        public DateTime this[int index, string key] => new DateTime(2007 + index, 1, key.Length);

        public int this[string key, params int[] values]
        {
            get
            {
                int sum = 0;
                foreach (var value in values)
                {
                    sum += value;
                }
                return sum;
            }
        }
    }

    public readonly struct MultiArgIndexerStruct
    {
        public DateTime this[int index, string key] => new DateTime(2007 + index, 1, key.Length);
        public int this[string key, int value] => value * 2;
    }

    public readonly struct TriStateResult
    {
        public bool Value { get; }
        public TriStateResult(bool value) => Value = value;
    }

    public readonly struct TriStateValue
    {
        public int Value { get; }
        public TriStateValue(int value) => Value = value;
        public static TriStateResult operator ==(TriStateValue left, TriStateValue right) => new TriStateResult(left.Value == right.Value);
        public static TriStateResult operator !=(TriStateValue left, TriStateValue right) => new TriStateResult(left.Value != right.Value);
        public override bool Equals(object? obj) => obj is TriStateValue other && Value == other.Value;
        public override int GetHashCode() => Value;
    }

    public readonly struct BoolEquatableValue
    {
        public int Value { get; }
        public BoolEquatableValue(int value) => Value = value;
        public static bool operator ==(BoolEquatableValue left, BoolEquatableValue right) => left.Value == right.Value;
        public static bool operator !=(BoolEquatableValue left, BoolEquatableValue right) => left.Value != right.Value;
        public override bool Equals(object? obj) => obj is BoolEquatableValue other && Value == other.Value;
        public override int GetHashCode() => Value;
    }

    public readonly struct ValuePair
    {
        public int A { get; }
        public int B { get; }

        public ValuePair(int a, int b)
        {
            A = a;
            B = b;
        }
    }

    public static class StructArrayHelpers
    {
        public static int SumPair(this ValuePair pair) => pair.A + pair.B;

        public static int SumPairs(params ValuePair[] pairs)
        {
            int sum = 0;
            foreach (var pair in pairs)
            {
                sum += pair.A + pair.B;
            }
            return sum;
        }
    }
}
