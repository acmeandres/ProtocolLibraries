using System;
using System.Threading.Tasks;
using Axl.Base.Interfaces;

namespace Axl.Base.Background
{
    /// <summary>
    /// Factory for creating standard <see cref="BackgroundTask"/> execution patterns.
    /// Supports periodic, adaptive backoff, and daily/delayed scheduled tasks.
    /// </summary>
    public static class BackgroundTaskFactory
    {
        /// <summary>
        /// Creates a periodic task running synchronously at a fixed interval.
        /// </summary>
        public static BackgroundTask CreatePeriodic(string name, double intervalMs, Action action, ILog log = null)
        {
            return BackgroundTaskBuilder.Create(name)
                .WithIntervalMilliseconds(intervalMs)
                .WithAction(action)
                .WithLogger(log)
                .Build();
        }

        /// <summary>
        /// Creates a periodic task running asynchronously at a fixed interval.
        /// </summary>
        public static BackgroundTask CreatePeriodicAsync(string name, double intervalMs, Func<Task> asyncAction, ILog log = null)
        {
            return BackgroundTaskBuilder.Create(name)
                .WithIntervalMilliseconds(intervalMs)
                .WithAsyncAction(asyncAction)
                .WithLogger(log)
                .Build();
        }

        /// <summary>
        /// Creates an adaptive task whose next interval is computed dynamically (e.g. exponential backoff).
        /// </summary>
        public static BackgroundTask CreateAdaptive(string name, Func<double> intervalProvider, Action action, ILog log = null)
        {
            return BackgroundTaskBuilder.Create(name)
                .WithIntervalProvider(intervalProvider)
                .WithAction(action)
                .WithLogger(log)
                .Build();
        }

        /// <summary>
        /// Creates an adaptive async task with dynamic interval calculations.
        /// </summary>
        public static BackgroundTask CreateAdaptiveAsync(string name, Func<double> intervalProvider, Func<Task> asyncAction, ILog log = null)
        {
            return BackgroundTaskBuilder.Create(name)
                .WithIntervalProvider(intervalProvider)
                .WithAsyncAction(asyncAction)
                .WithLogger(log)
                .Build();
        }

        /// <summary>
        /// Creates a task scheduled to execute once daily at a specific target time (e.g. 02:00 AM).
        /// </summary>
        public static BackgroundTask CreateDaily(string name, TimeSpan targetTimeOfDay, Action action, ILog log = null)
        {
            Func<double> nextDailyDelay = () =>
            {
                var now = DateTime.Now;
                var nextRun = now.Date.Add(targetTimeOfDay);
                if (nextRun <= now)
                {
                    nextRun = nextRun.AddDays(1);
                }
                return Math.Max(1000, (nextRun - now).TotalMilliseconds);
            };

            return BackgroundTaskBuilder.Create(name)
                .WithIntervalProvider(nextDailyDelay)
                .WithAction(action)
                .WithLogger(log)
                .Build();
        }
    }
}
