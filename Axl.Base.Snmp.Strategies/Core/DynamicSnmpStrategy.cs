using System;
using System.Collections.Generic;
using Axl.Base.Snmp.Strategies.Models;

namespace Axl.Base.Snmp.Strategies.Core
{
    /// <summary>
    /// Versatile, fluent Strategy implementation allowing declarative creation of strategies
    /// without subclassing (ideal for runtime configuration, scripts, or IoC injection).
    /// </summary>
    /// <typeparam name="TResult">Domain result type.</typeparam>
    public class DynamicSnmpStrategy<TResult> : ISnmpStrategy<TResult>
    {
        private readonly List<string> _scalarOids = new List<string>();
        private readonly Dictionary<string, string> _tableRoots = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        private Func<string, string, bool> _matcher = (oid, descr) => true;
        private Func<SnmpExecutionContext, TResult> _factory;

        public string Name { get; set; } = "DynamicStrategy";
        public int Priority { get; set; } = 0;

        public DynamicSnmpStrategy(string name)
        {
            Name = name ?? throw new ArgumentNullException(nameof(name));
        }

        public DynamicSnmpStrategy<TResult> WithPriority(int priority)
        {
            Priority = priority;
            return this;
        }

        public DynamicSnmpStrategy<TResult> When(Func<string, string, bool> matcher)
        {
            _matcher = matcher ?? throw new ArgumentNullException(nameof(matcher));
            return this;
        }

        public DynamicSnmpStrategy<TResult> WhenSysObjectIdContains(string substring)
        {
            return When((oid, _) => oid != null && oid.IndexOf(substring, StringComparison.OrdinalIgnoreCase) >= 0);
        }

        public DynamicSnmpStrategy<TResult> WhenSysDescrContains(string substring)
        {
            return When((_, descr) => descr != null && descr.IndexOf(substring, StringComparison.OrdinalIgnoreCase) >= 0);
        }

        public DynamicSnmpStrategy<TResult> AddScalar(string oid)
        {
            if (!string.IsNullOrEmpty(oid) && !_scalarOids.Contains(oid))
            {
                _scalarOids.Add(oid);
            }
            return this;
        }

        public DynamicSnmpStrategy<TResult> AddScalars(IEnumerable<string> oids)
        {
            if (oids != null)
            {
                foreach (var oid in oids) AddScalar(oid);
            }
            return this;
        }

        public DynamicSnmpStrategy<TResult> AddTable(string tableKey, string rootOid)
        {
            if (!string.IsNullOrEmpty(tableKey) && !string.IsNullOrEmpty(rootOid))
            {
                _tableRoots[tableKey] = rootOid;
            }
            return this;
        }

        public DynamicSnmpStrategy<TResult> Map(Func<SnmpExecutionContext, TResult> factory)
        {
            _factory = factory ?? throw new ArgumentNullException(nameof(factory));
            return this;
        }

        public bool CanHandle(string sysObjectId, string sysDescr)
        {
            return _matcher(sysObjectId, sysDescr);
        }

        public IEnumerable<string> GetScalarOids() => _scalarOids;

        public IDictionary<string, string> GetTableRoots() => _tableRoots;

        public TResult BuildResult(SnmpExecutionContext context)
        {
            if (_factory == null)
            {
                throw new InvalidOperationException($"No mapping function configured for strategy '{Name}'.");
            }
            return _factory(context);
        }
    }
}
