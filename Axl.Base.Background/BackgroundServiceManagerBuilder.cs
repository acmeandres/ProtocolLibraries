using System;
using System.Collections.Generic;
using Axl.Base.Interfaces;

namespace Axl.Base.Background
{
    /// <summary>
    /// Fluent builder to configure and instantiate a <see cref="BackgroundServiceManager"/>.
    /// Manages task pools, graceful shutdown timeouts, emergency kill-switches, and logging.
    /// </summary>
    public class BackgroundServiceManagerBuilder
    {
        private ILog _log;
        private int _shutdownTimeoutMs = 30000;
        private readonly List<BackgroundTask> _tasks = new List<BackgroundTask>();
        private Action _onEmergencyStop;

        public static BackgroundServiceManagerBuilder Create() => new BackgroundServiceManagerBuilder();

        public BackgroundServiceManagerBuilder WithLogger(ILog log)
        {
            _log = log;
            return this;
        }

        public BackgroundServiceManagerBuilder WithShutdownTimeoutMilliseconds(int timeoutMs)
        {
            _shutdownTimeoutMs = Math.Max(500, timeoutMs);
            return this;
        }

        public BackgroundServiceManagerBuilder WithShutdownTimeoutSeconds(int seconds)
        {
            return WithShutdownTimeoutMilliseconds(seconds * 1000);
        }

        public BackgroundServiceManagerBuilder RegisterTask(BackgroundTask task)
        {
            if (task != null)
            {
                _tasks.Add(task);
            }
            return this;
        }

        public BackgroundServiceManagerBuilder RegisterTasks(IEnumerable<BackgroundTask> tasks)
        {
            if (tasks != null)
            {
                foreach (var task in tasks)
                {
                    if (task != null) _tasks.Add(task);
                }
            }
            return this;
        }

        public BackgroundServiceManagerBuilder OnEmergencyStop(Action onEmergencyStop)
        {
            _onEmergencyStop = onEmergencyStop;
            return this;
        }

        public BackgroundServiceManager Build()
        {
            var manager = new BackgroundServiceManager(_log);

            if (_onEmergencyStop != null)
            {
                manager.RequestStop += _onEmergencyStop;
            }

            foreach (var task in _tasks)
            {
                manager.AddTask(task);
            }

            return manager;
        }
    }
}
