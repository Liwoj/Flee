using System;
using System.Globalization;
using System.Runtime.ExceptionServices;
using System.Threading;
using Flee.CalcEngine.PublicTypes;
using Flee.PublicTypes;
using NUnit.Framework;

namespace Flee.Test.ExpressionTests
{
    // All binding and configuration happens before the workers start. Meeting inside the
    // callbacks verifies that evaluations can overlap, without relying on scheduling or speed.
    [TestFixture]
    public class ConcurrentEvaluationTests
    {
        [Test]
        public void SharedExpressionSupportsConcurrentEvaluation([Values] bool dynamicResult)
        {
            using var pair = new EvaluationPair();
            var context = new ExpressionContext();
            context.Variables["x"] = 7;
            RegisterSync(context, pair, 1, 2);
            const string formula = "x * 10 + sync() + x";

            if (dynamicResult)
            {
                var expression = context.CompileDynamic(formula);
                pair.Check(expression.Evaluate, expression.Evaluate, 78, 79);
            }
            else
            {
                var expression = context.CompileGeneric<int>(formula);
                pair.Check(() => expression.Evaluate(), () => expression.Evaluate(), 78, 79);
            }
        }

        [Test]
        public void ClonesIsolateVariableValuesDuringEvaluation()
        {
            using var pair = new EvaluationPair();
            var context = new ExpressionContext();
            context.Variables["x"] = 5;
            RegisterSync(context, pair, 1, 1);
            var template = context.CompileGeneric<int>("x * 10 + sync() + x");
            var first = (IGenericExpression<int>)template.Clone();
            var second = (IGenericExpression<int>)template.Clone();
            first.Context.Variables["x"] = 2;
            second.Context.Variables["x"] = 9;

            pair.Check(() => first.Evaluate(), () => second.Evaluate(), 23, 100);
            Assert.That(template.Context.Variables["x"], Is.EqualTo(5));
            Assert.That(template.Evaluate(), Is.EqualTo(56));
        }

        [Test]
        public void ClonesIsolateOwnersDuringEvaluation()
        {
            using var pair = new EvaluationPair();
            var owner = new Owner(5);
            var template = new ExpressionContext(owner).CompileGeneric<int>("Value * 10 + Sync() + Value");
            var first = (IGenericExpression<int>)template.Clone();
            var second = (IGenericExpression<int>)template.Clone();
            first.Owner = new Owner(3, pair.Meet);
            second.Owner = new Owner(8, pair.Meet);

            pair.Check(() => first.Evaluate(), () => second.Evaluate(), 34, 89);
            Assert.That(template.Owner, Is.SameAs(owner));
            Assert.That(template.Evaluate(), Is.EqualTo(56));
        }

        [Test]
        public void ConcurrentFunctionCallsIsolateArgumentsAndResults()
        {
            using var pair = new EvaluationPair();
            var context = new ExpressionContext();
            context.Options.ParseCulture = CultureInfo.InvariantCulture;
            context.Variables.ResolveVariableType += (_, e) => e.VariableType = typeof(int);
            context.Variables.ResolveVariableValue += (_, e) =>
            {
                e.VariableValue = e.VariableName switch
                {
                    "input" => pair.IsFirst ? 2 : 9,
                    "scale" => pair.IsFirst ? 3 : 5,
                    _ => throw new InvalidOperationException(e.VariableName)
                };
            };
            context.Variables.ResolveFunction += (_, e) => e.ReturnType = typeof(int);
            context.Variables.InvokeFunction += (_, e) =>
            {
                pair.Meet();
                e.Result = (int)e.Arguments[0] * 10 + (int)e.Arguments[1];
                pair.Meet();
            };
            var expression = context.CompileDynamic("adjust(input, scale) + input");

            pair.Check(expression.Evaluate, expression.Evaluate, 25, 104, expectedMeetings: 2);
        }

        [Test]
        public void SharedDependenciesSupportConcurrentEvaluation([Values] bool dynamicChild)
        {
            using var pair = new EvaluationPair();
            var engine = new SimpleCalcEngine();
            engine.Context.Variables["x"] = 7;
            RegisterSync(engine.Context, pair, 1, 4);
            if (dynamicChild)
                engine.AddDynamic("child", "x + sync()");
            else
                engine.AddGeneric<int>("child", "x + sync()");
            engine.AddDynamic("total", "child * 2 + 1");
            var total = (IDynamicExpression)engine["total"];

            pair.Check(total.Evaluate, total.Evaluate, 17, 23);
        }

        private static void RegisterSync(ExpressionContext context, EvaluationPair pair, int first, int second)
        {
            context.Variables.ResolveFunction += (_, e) => e.ReturnType = typeof(int);
            context.Variables.InvokeFunction += (_, e) =>
            {
                pair.Meet();
                e.Result = pair.IsFirst ? first : second;
            };
        }

        public sealed class Owner
        {
            private readonly Action? _meet;

            public Owner(int value, Action? meet = null)
            {
                Value = value;
                _meet = meet;
            }

            public int Value { get; }

            public int Sync()
            {
                _meet?.Invoke();
                return 1;
            }
        }

        private sealed class EvaluationPair : IDisposable
        {
            private readonly Barrier _barrier = new Barrier(2);
            private readonly CancellationTokenSource _stop = new CancellationTokenSource();
            private readonly ThreadLocal<int> _worker = new ThreadLocal<int>(() => -1);
            private readonly Thread[] _threads = new Thread[2];
            private static readonly TimeSpan BarrierTimeout = TimeSpan.FromSeconds(10);
            // Give the barrier time to report the worker and phase before Join cancels it.
            private static readonly TimeSpan JoinTimeout = TimeSpan.FromSeconds(12);

            public bool IsFirst => _worker.Value == 0;

            public void Meet()
            {
                // A sequential evaluation of the template has no partner.
                if (_worker.Value < 0)
                    return;

                if (!_barrier.SignalAndWait(BarrierTimeout, _stop.Token))
                    throw new TimeoutException($"Worker {_worker.Value} timed out in phase {_barrier.CurrentPhaseNumber}.");
            }

            public void Check(Func<object> first, Func<object> second, int expectedFirst, int expectedSecond,
                int expectedMeetings = 1)
            {
                var results = new object[2];
                var failures = new ExceptionDispatchInfo?[2];

                void Run(int index, Func<object> evaluate)
                {
                    try
                    {
                        _worker.Value = index;
                        results[index] = evaluate();
                    }
                    catch (OperationCanceledException ex) when (_stop.IsCancellationRequested && ex.CancellationToken == _stop.Token)
                    {
                        // The other worker failed. Report its original exception below.
                    }
                    catch (Exception ex)
                    {
                        failures[index] = ExceptionDispatchInfo.Capture(ex);
                        _stop.Cancel();
                    }
                }

                _threads[0] = new Thread(() => Run(0, first)) { IsBackground = true };
                _threads[1] = new Thread(() => Run(1, second)) { IsBackground = true };
                foreach (var thread in _threads)
                    thread.Start();

                if (!_threads[0].Join(JoinTimeout) || !_threads[1].Join(JoinTimeout))
                {
                    _stop.Cancel();
                    for (int i = 0; i < _threads.Length; i++)
                    {
                        if (!_threads[i].Join(TimeSpan.FromSeconds(1)))
                            throw new TimeoutException($"Worker {i} did not stop after cancellation.");
                    }
                    if (failures[0] == null && failures[1] == null)
                        throw new TimeoutException("Concurrent evaluation timed out.");
                }

                if (failures[0] != null && failures[1] != null)
                    throw new AggregateException(failures[0]!.SourceException, failures[1]!.SourceException);
                failures[0]?.Throw();
                failures[1]?.Throw();

                Assert.That(_barrier.CurrentPhaseNumber, Is.EqualTo(expectedMeetings));
                Assert.That(results[0], Is.TypeOf<int>().And.EqualTo(expectedFirst));
                Assert.That(results[1], Is.TypeOf<int>().And.EqualTo(expectedSecond));
            }

            public void Dispose()
            {
                if (_threads[0]?.IsAlive == true || _threads[1]?.IsAlive == true)
                    return;

                _worker.Dispose();
                _barrier.Dispose();
                _stop.Dispose();
            }
        }
    }
}
