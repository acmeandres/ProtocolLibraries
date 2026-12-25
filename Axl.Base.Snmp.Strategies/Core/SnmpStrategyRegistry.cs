using System;
using System.Collections.Generic;
using System.Linq;

namespace Axl.Base.Snmp.Strategies.Core
{
    /// <summary>
    /// Thread-safe registry and resolver for SNMP strategies of type TResult.
    /// </summary>
    public class SnmpStrategyRegistry<TResult>
    {
        private readonly List<ISnmpStrategy<TResult>> _strategies = new List<ISnmpStrategy<TResult>>();
        private readonly object _lock = new object();
        private ISnmpStrategy<TResult> _defaultFallback;

        public SnmpStrategyRegistry(ISnmpStrategy<TResult> defaultFallback = null)
        {
            _defaultFallback = defaultFallback;
        }

        public SnmpStrategyRegistry<TResult> Register(ISnmpStrategy<TResult> strategy)
        {
            if (strategy == null) throw new ArgumentNullException(nameof(strategy));

            lock (_lock)
            {
                _strategies.RemoveAll(s => string.Equals(s.Name, strategy.Name, StringComparison.OrdinalIgnoreCase));
                _strategies.Add(strategy);
                _strategies.Sort((a, b) => b.Priority.CompareTo(a.Priority)); // Highest priority first
            }
            return this;
        }

        public SnmpStrategyRegistry<TResult> RegisterRange(IEnumerable<ISnmpStrategy<TResult>> strategies)
        {
            if (strategies == null) throw new ArgumentNullException(nameof(strategies));

            lock (_lock)
            {
                foreach (var strategy in strategies)
                {
                    if (strategy == null) continue;
                    _strategies.RemoveAll(s => string.Equals(s.Name, strategy.Name, StringComparison.OrdinalIgnoreCase));
                    _strategies.Add(strategy);
                }
                _strategies.Sort((a, b) => b.Priority.CompareTo(a.Priority));
            }
            return this;
        }

        public SnmpStrategyRegistry<TResult> SetDefaultFallback(ISnmpStrategy<TResult> fallback)
        {
            _defaultFallback = fallback;
            return this;
        }

        public ISnmpStrategy<TResult> Resolve(string sysObjectId, string sysDescr)
        {
            lock (_lock)
            {
                foreach (var strategy in _strategies)
                {
                    if (strategy.CanHandle(sysObjectId, sysDescr))
                    {
                        return strategy;
                    }
                }
            }

            return _defaultFallback;
        }

        public IList<ISnmpStrategy<TResult>> GetAll()
        {
            lock (_lock)
            {
                return _strategies.ToList();
            }
        }
    }
}
