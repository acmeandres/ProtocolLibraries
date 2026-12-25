using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Axl.Base.Interfaces;
using Axl.Base.Models;
using Axl.Base.Snmp.Services;
using Axl.Base.Snmp.Strategies.Core;
using Axl.Base.Snmp.Strategies.Models;

namespace Axl.Base.Snmp.Strategies.Services
{
    /// <summary>
    /// Generic SNMP execution engine that orchestrates discovery, dynamic strategy selection,
    /// bulk scalar retrieval, table walks, and result transformation.
    /// </summary>
    /// <typeparam name="TResult">Domain result type.</typeparam>
    public class SnmpStrategyEngine<TResult>
    {
        private readonly ISnmpService _snmpService;
        private readonly SnmpStrategyRegistry<TResult> _registry;

        // Standard Universal MIB-II OIDs (RFC 1213)
        public const string OidSysDescr = "1.3.6.1.2.1.1.1.0";
        public const string OidSysObjectId = "1.3.6.1.2.1.1.2.0";
        public const string OidSysUpTime = "1.3.6.1.2.1.1.3.0";
        public const string OidSysName = "1.3.6.1.2.1.1.5.0";

        public SnmpStrategyRegistry<TResult> Registry => _registry;

        public SnmpStrategyEngine(ISnmpService snmpService = null, SnmpStrategyRegistry<TResult> registry = null)
        {
            _snmpService = snmpService ?? new SnmpService();
            _registry = registry ?? new SnmpStrategyRegistry<TResult>();
        }

        public Result<TResult> Execute(SnmpTarget target)
        {
            if (target == null) throw new ArgumentNullException(nameof(target));

            var context = new SnmpExecutionContext { Target = target };

            // 1. DISCOVERY & INITIAL SCALARS GATHERING
            var requestedOids = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            {
                OidSysDescr,
                OidSysObjectId,
                OidSysUpTime,
                OidSysName
            };

            // Collect scalar OIDs from all registered strategies to minimize roundtrips
            foreach (var strategy in _registry.GetAll())
            {
                var oids = strategy.GetScalarOids();
                if (oids != null)
                {
                    foreach (var oid in oids) requestedOids.Add(oid);
                }
            }

            string effectiveContext = (target.Version == 3 && !string.IsNullOrEmpty(target.Context)) 
                ? target.Context 
                : target.Community;

            string getErr;
            var scalarResults = _snmpService.Get(
                target.DeviceId,
                target.Host,
                target.Port,
                target.Version,
                new List<string>(requestedOids),
                out getErr,
                effectiveContext,
                target.User,
                target.AuthPassword,
                target.PrivPassword,
                target.TimeoutMs,
                false,
                target.AuthProtocol,
                target.PrivProtocol
            );

            if (scalarResults != null)
            {
                foreach (var kvp in scalarResults)
                {
                    context.Scalars[kvp.Key] = kvp.Value;
                }
            }

            if (!string.IsNullOrEmpty(getErr))
            {
                context.Diagnostics["GetError"] = getErr;
            }

            // Extract base identities
            context.Scalars.TryGetValue(OidSysObjectId, out var sysObjId);
            context.Scalars.TryGetValue(OidSysDescr, out var sysDescr);
            context.Scalars.TryGetValue(OidSysName, out var sysName);
            context.Scalars.TryGetValue(OidSysUpTime, out var sysUpTime);

            context.SysObjectId = sysObjId ?? string.Empty;
            context.SysDescr = sysDescr ?? string.Empty;
            context.SysName = sysName ?? string.Empty;
            context.SysUpTime = sysUpTime ?? string.Empty;

            // 2. RESOLVE MATCHING STRATEGY
            var selectedStrategy = _registry.Resolve(context.SysObjectId, context.SysDescr);
            if (selectedStrategy == null)
            {
                string diagDetails = !string.IsNullOrEmpty(getErr) ? $" [SNMP Error: {getErr}]" : "";
                return Result<TResult>.Failure($"No compatible SNMP strategy found for device at {target.Host} (SysObjectId: '{context.SysObjectId}', SysDescr: '{context.SysDescr}').{diagDetails}");
            }

            context.Diagnostics["ResolvedStrategy"] = selectedStrategy.Name;

            // 3. WALK REQUIRED TABLES FOR THE SELECTED STRATEGY
            var tables = selectedStrategy.GetTableRoots();
            if (tables != null)
            {
                foreach (var tableEntry in tables)
                {
                    var tableKey = tableEntry.Key;
                    var rootOid = tableEntry.Value;

                    if (string.IsNullOrEmpty(rootOid)) continue;

                    string walkErr;
                    var walkedData = _snmpService.Walk(
                        target.DeviceId,
                        target.Host,
                        target.Port,
                        target.Version,
                        rootOid,
                        out walkErr,
                        effectiveContext,
                        target.User,
                        target.AuthPassword,
                        target.PrivPassword,
                        target.TimeoutMs,
                        false,
                        target.AuthProtocol,
                        target.PrivProtocol
                    );

                    context.Tables[tableKey] = walkedData ?? new Dictionary<string, string>();
                    if (!string.IsNullOrEmpty(walkErr))
                    {
                        context.Diagnostics[$"WalkError_{tableKey}"] = walkErr;
                    }
                }
            }

            // 4. MAP RAW CONTEXT TO STRONGLY TYPED RESULT
            try
            {
                var result = selectedStrategy.BuildResult(context);
                return Result<TResult>.Success(result);
            }
            catch (Exception ex)
            {
                return Result<TResult>.Failure($"Strategy '{selectedStrategy.Name}' failed to parse SNMP context: {ex.Message}");
            }
        }

        public Task<Result<TResult>> ExecuteAsync(SnmpTarget target, System.Threading.CancellationToken cancellationToken = default)
        {
            return Task.Factory.StartNew(() =>
            {
                cancellationToken.ThrowIfCancellationRequested();
                return Execute(target);
            }, cancellationToken);
        }
    }
}
