using System;
using System.Threading.Tasks;
using Axl.Base.Interfaces;

namespace Axl.Base.Background
{
    /// <summary>
    /// Fluent builder to configure and instantiate a <see cref="BackgroundTask"/>.
    /// Supports fixed intervals, dynamic backoff providers, retry policies, and callbacks.
    /// </summary>
    public class BackgroundTaskBuilder
    {
        private readonly string _name;
        private double _initialIntervalMs = 1000;
        private Func<double> _intervalProvider;
        private Action _workSync;
        private Func<Task> _workAsync;
        private ILog _log;
        private Action _onSuccess;
        private Action<Exception> _onError;
        private int _maxRetries = 0;
        private int _retryDelayMs = 1000;

        public BackgroundTaskBuilder(string name)
        {
            if (string.IsNullOrEmpty(name)) throw new ArgumentNullException(nameof(name));
            _name = name;
        }

        public static BackgroundTaskBuilder Create(string name) => new BackgroundTaskBuilder(name);

        public BackgroundTaskBuilder WithIntervalMilliseconds(double milliseconds)
        {
            _initialIntervalMs = Math.Max(10, milliseconds);
            _intervalProvider = () => _initialIntervalMs;
            return this;
        }

        public BackgroundTaskBuilder EverySeconds(double seconds)
        {
            return WithIntervalMilliseconds(seconds * 1000.0);
        }

        public BackgroundTaskBuilder EveryMinutes(double minutes)
        {
            return WithIntervalMilliseconds(minutes * 60.0 * 1000.0);
        }

        public BackgroundTaskBuilder EveryHours(double hours)
        {
            return WithIntervalMilliseconds(hours * 3600.0 * 1000.0);
        }

        public BackgroundTaskBuilder WithIntervalProvider(Func<double> intervalProvider)
        {
            _intervalProvider = intervalProvider;
            return this;
        }

        public BackgroundTaskBuilder WithAction(Action action)
        {
            _workSync = action;
            _workAsync = null;
            return this;
        }

        public BackgroundTaskBuilder WithAsyncAction(Func<Task> asyncAction)
        {
            _workAsync = asyncAction;
            _workSync = null;
            return this;
        }

        public BackgroundTaskBuilder WithLogger(ILog log)
        {
            _log = log;
            return this;
        }

        public BackgroundTaskBuilder OnSuccess(Action onSuccess)
        {
            _onSuccess = onSuccess;
            return this;
        }

        public BackgroundTaskBuilder OnFailure(Action<Exception> onError)
        {
            _onError = onError;
            return this;
        }

        /// <summary>
        /// Configures a transparent retry policy upon execution failures.
        /// </summary>
        public BackgroundTaskBuilder WithRetry(int maxRetries, int retryDelayMs = 1000)
        {
            _maxRetries = Math.Max(0, maxRetries);
            _retryDelayMs = Math.Max(50, retryDelayMs);
            return this;
        }

        public BackgroundTask Build()
        {
            var task = new BackgroundTask(_name, _initialIntervalMs)
            {
                Log = _log,
                IntervalProvider = _intervalProvider ?? (() => _initialIntervalMs),
                OnSuccess = _onSuccess,
                OnError = _onError
            };

            if (_workAsync != null)
            {
                if (_maxRetries > 0)
                {
                    task.WorkAsync = async () =>
                    {
                        int attempt = 0;
                        while (true)
                        {
                            try
                            {
                                await _workAsync().ConfigureAwait(false);
                                return;
                            }
                            catch (Exception ex)
                            {
                                attempt++;
                                if (attempt > _maxRetries) throw;
                                _log?.Warn($"[{_name}] Attempt {attempt}/{_maxRetries} failed: {ex.Message}. Retrying in {_retryDelayMs}ms...");
#if NET40
                                await TaskEx.Delay(_retryDelayMs).ConfigureAwait(false);
#else
                                await Task.Delay(_retryDelayMs).ConfigureAwait(false);
#endif
                            }
                        }
                    };
                }
                else
                {
                    task.WorkAsync = _workAsync;
                }
            }
            else if (_workSync != null)
            {
                if (_maxRetries > 0)
                {
                    task.WorkSync = () =>
                    {
                        int attempt = 0;
                        while (true)
                        {
                            try
                            {
                                _workSync();
                                return;
                            }
                            catch (Exception ex)
                            {
                                attempt++;
                                if (attempt > _maxRetries) throw;
                                _log?.Warn($"[{_name}] Attempt {attempt}/{_maxRetries} failed: {ex.Message}. Retrying in {_retryDelayMs}ms...");
                                System.Threading.Thread.Sleep(_retryDelayMs);
                            }
                        }
                    };
                }
                else
                {
                    task.WorkSync = _workSync;
                }
            }

            return task;
        }
    }
}
