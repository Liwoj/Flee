using System;
using System.Runtime.ExceptionServices;
using System.Threading;
using NUnit.Framework;

namespace Flee.Test.ExpressionTests
{
    internal sealed class ConcurrentTestPair : IDisposable
    {
        private readonly Barrier _barrier = new Barrier(2);
        private readonly CancellationTokenSource _stop = new CancellationTokenSource();
        private readonly ThreadLocal<int> _worker = new ThreadLocal<int>(() => -1);
        private Thread[]? _threads;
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

        public (TFirst First, TSecond Second) Run<TFirst, TSecond>(
            Func<TFirst> first, Func<TSecond> second, int expectedMeetings = 1)
        {
            if (_threads != null)
                throw new InvalidOperationException("Each pair can only run once.");

            TFirst firstResult = default!;
            TSecond secondResult = default!;
            var failures = new ExceptionDispatchInfo?[2];

            void RunWorker(int index, Action action)
            {
                try
                {
                    _worker.Value = index;
                    action();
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

            _threads = new[]
            {
                new Thread(() => RunWorker(0, () => firstResult = first())) { IsBackground = true },
                new Thread(() => RunWorker(1, () => secondResult = second())) { IsBackground = true }
            };
            foreach (var thread in _threads)
                thread.Start();

            if (!_threads[0].Join(JoinTimeout) || !_threads[1].Join(JoinTimeout))
            {
                _stop.Cancel();
                for (int i = 0; i < _threads.Length; i++)
                {
                    if (!_threads[i].Join(TimeSpan.FromSeconds(1)))
                    {
                        int other = 1 - i;
                        var cause = _threads[other].Join(0) ? failures[other]?.SourceException : null;
                        throw new TimeoutException($"Worker {i} did not stop after cancellation.", cause);
                    }
                }
                if (failures[0] == null && failures[1] == null)
                    throw new TimeoutException("Concurrent operation timed out.");
            }

            if (failures[0] != null && failures[1] != null)
                throw new AggregateException(failures[0]!.SourceException, failures[1]!.SourceException);
            failures[0]?.Throw();
            failures[1]?.Throw();

            Assert.That(_barrier.CurrentPhaseNumber, Is.EqualTo(expectedMeetings));
            return (firstResult, secondResult);
        }

        public void Dispose()
        {
            if (_threads != null && (_threads[0].IsAlive || _threads[1].IsAlive))
                return;

            _worker.Dispose();
            _barrier.Dispose();
            _stop.Dispose();
        }
    }
}
