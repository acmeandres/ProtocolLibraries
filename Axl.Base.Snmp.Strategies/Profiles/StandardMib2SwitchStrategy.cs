using System;
using System.Collections.Generic;
using Axl.Base.Models;
using Axl.Base.Snmp.Strategies.Core;
using Axl.Base.Snmp.Strategies.Models;

namespace Axl.Base.Snmp.Strategies.Profiles
{
    /// <summary>
    /// Universal network switch/router interface metrics strategy based on RFC 1213 / RFC 2863 (IF-MIB).
    /// </summary>
    public class NetworkSwitchMetrics
    {
        public string DeviceName { get; set; } = string.Empty;
        public string Model { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
        public string SysObjectId { get; set; } = string.Empty;
        public TimeSpan UpTime { get; set; }

        // Telemetría de Chasis y Recursos
        public double? CpuPercent { get; set; }
        public double? MemoryPercent { get; set; }
        public long? MemoryTotalKb { get; set; }
        public long? MemoryFreeKb { get; set; }
        public double? TemperatureCelsius { get; set; }

        // Telemetría de Topología STP (Spanning Tree Protocol)
        public int TopologyChanges { get; set; }
        public long TimeSinceLastTopologyChangeSec { get; set; }
        public string DesignatedRootMac { get; set; } = string.Empty;

        // Interfaces estándar (IF-MIB RFC 1213 / RFC 2863)
        public List<NetworkInterfaceItem> Interfaces { get; } = new List<NetworkInterfaceItem>();

        // Estadísticas avanzadas RMON (RFC 2819 etherStatsTable)
        public List<RmonPortStats> RmonStats { get; } = new List<RmonPortStats>();
    }

    /// <summary>
    /// Estadísticas avanzadas de capa de enlace por puerto según RFC 2819 RMON-1 (etherStatsTable 1.3.6.1.2.1.16.1.1.1).
    /// Disponible principalmente en switches industriales y gestionables (Extreme, Cisco, etc.).
    /// </summary>
    public class RmonPortStats
    {
        public int PortIndex { get; set; }
        public long DropEvents { get; set; }
        public long Octets { get; set; }
        public long Pkts { get; set; }
        public long BroadcastPkts { get; set; }
        public long MulticastPkts { get; set; }
        public long CrcAlignErrors { get; set; }
        public long UndersizePkts { get; set; }
        public long OversizePkts { get; set; }
        public long Fragments { get; set; }
        public long Jabbers { get; set; }
        public long Collisions { get; set; }
    }

    public class NetworkInterfaceItem
    {
        public int Index { get; set; }
        public string Name { get; set; } = string.Empty;
        public string Type { get; set; } = string.Empty;
        public long SpeedBits { get; set; }
        public string MacAddress { get; set; } = string.Empty;
        public string AdminStatus { get; set; } = string.Empty;
        public string OperStatus { get; set; } = string.Empty;
        
        // IF-MIB Octetos y Paquetes (RFC 1213 / RFC 2863)
        public long InOctets { get; set; }
        public long OutOctets { get; set; }
        public long InErrors { get; set; }
        public long OutErrors { get; set; }
        public long InDiscards { get; set; }
        public long OutDiscards { get; set; }
    }

    /// <summary>
    /// Default standard MIB-II strategy applicable to virtually any managed network switch or router (Cisco, Huawei, HP, Dell, etc.).
    /// </summary>
    public class StandardMib2SwitchStrategy : ISnmpStrategy<NetworkSwitchMetrics>
    {
        public string Name => "Standard MIB-II (RFC 1213 / IF-MIB)";
        public int Priority => 10;

        public const string TableIfEntry = "1.3.6.1.2.1.2.2.1"; // ifTable
        public const string TableIfXEntry = "1.3.6.1.2.1.31.1.1.1"; // ifXTable (64-bit HC counters)

        public bool CanHandle(string sysObjectId, string sysDescr)
        {
            // Catch-all default for network infrastructure
            return true;
        }

        public IEnumerable<string> GetScalarOids()
        {
            return new[]
            {
                "1.3.6.1.2.1.17.2.3.0", // dot1dStpTopChanges
                "1.3.6.1.2.1.17.2.4.0", // dot1dStpTimeSinceTopologyChange
                "1.3.6.1.2.1.17.2.5.0", // dot1dStpDesignatedRoot
                "1.3.6.1.2.1.17.2.3.1", // dot1dStpTopChanges (V1 fallback)
                "1.3.6.1.2.1.17.2.4.1"  // dot1dStpTimeSinceTopologyChange (V1 fallback)
            };
        }

        public const string TableRmonEntry = "1.3.6.1.2.1.16.1.1.1"; // etherStatsTable (RMON)

        public IDictionary<string, string> GetTableRoots()
        {
            return new Dictionary<string, string>
            {
                { "ifTable", TableIfEntry },
                { "ifXTable", TableIfXEntry }
            };
        }

        public NetworkSwitchMetrics BuildResult(SnmpExecutionContext context)
        {
            var result = new NetworkSwitchMetrics
            {
                DeviceName = context.SysName,
                Description = context.SysDescr,
                SysObjectId = context.SysObjectId
            };

            // Parse Uptime (TimeTicks in hundredths of a second)
            if (long.TryParse(context.SysUpTime, out var ticks))
            {
                result.UpTime = TimeSpan.FromMilliseconds(ticks * 10);
            }

            // Parse STP Topology Changes (RFC 1493 dot1dBridge MIB)
            string topChangesStr = context.GetScalar("1.3.6.1.2.1.17.2.3.0", "1.3.6.1.2.1.17.2.3.1");
            if (int.TryParse(topChangesStr, out int changes))
            {
                result.TopologyChanges = changes;
            }

            string timeSinceChangeStr = context.GetScalar("1.3.6.1.2.1.17.2.4.0", "1.3.6.1.2.1.17.2.4.1");
            if (long.TryParse(timeSinceChangeStr, out long changeTicks))
            {
                result.TimeSinceLastTopologyChangeSec = changeTicks / 100;
            }

            string rootMac = context.GetScalar("1.3.6.1.2.1.17.2.5.0");
            if (!string.IsNullOrEmpty(rootMac) && rootMac.IndexOf("NoSuch", StringComparison.OrdinalIgnoreCase) < 0)
            {
                result.DesignatedRootMac = rootMac;
            }

            // 1. Procesamiento de ifTable (RFC 1213 / RFC 2863)
            var ifMap = new Dictionary<int, NetworkInterfaceItem>();

            if (context.Tables.TryGetValue("ifTable", out var ifData) && ifData != null)
            {
                foreach (var kvp in ifData)
                {
                    var oid = kvp.Key;
                    var val = kvp.Value;

                    if (oid.StartsWith("1.3.6.1.2.1.2.2.1."))
                    {
                        var suffix = oid.Substring("1.3.6.1.2.1.2.2.1.".Length);
                        var parts = suffix.Split('.');
                        if (parts.Length >= 2 && int.TryParse(parts[0], out var col) && int.TryParse(parts[parts.Length - 1], out var idx))
                        {
                            NetworkInterfaceItem item;
                            if (!ifMap.TryGetValue(idx, out item))
                            {
                                item = new NetworkInterfaceItem { Index = idx, Name = "if" + idx };
                                ifMap[idx] = item;
                            }

                            switch (col)
                            {
                                case 2: item.Name = val; break;
                                case 3: item.Type = val; break;
                                case 5: if (long.TryParse(val, out var sp)) item.SpeedBits = sp; break;
                                case 6: item.MacAddress = val; break;
                                case 7: item.AdminStatus = val == "1" ? "Up" : "Down"; break;
                                case 8: item.OperStatus = val == "1" ? "Up" : "Down"; break;
                                case 10: if (long.TryParse(val, out var inOct)) item.InOctets = inOct; break;
                                case 13: if (long.TryParse(val, out var inDsc)) item.InDiscards = inDsc; break;
                                case 14: if (long.TryParse(val, out var inErr)) item.InErrors = inErr; break;
                                case 16: if (long.TryParse(val, out var outOct)) item.OutOctets = outOct; break;
                                case 19: if (long.TryParse(val, out var outDsc)) item.OutDiscards = outDsc; break;
                                case 20: if (long.TryParse(val, out var outErr)) item.OutErrors = outErr; break;
                            }
                        }
                    }
                }
            }

            // 2. Procesamiento de rmonTable (RFC 2819 etherStatsTable: 1.3.6.1.2.1.16.1.1.1.<col>.<port>)
            if (context.Tables.TryGetValue("rmonTable", out var rmonData) && rmonData != null)
            {
                var rmonMap = new Dictionary<int, RmonPortStats>();
                const string rmonPrefix = "1.3.6.1.2.1.16.1.1.1.";
                foreach (var kvp in rmonData)
                {
                    if (kvp.Key.StartsWith(rmonPrefix))
                    {
                        var suffix = kvp.Key.Substring(rmonPrefix.Length);
                        var parts = suffix.Split('.');
                        if (parts.Length >= 2 && int.TryParse(parts[0], out var col) && int.TryParse(parts[parts.Length - 1], out var portIdx))
                        {
                            RmonPortStats rmonItem;
                            if (!rmonMap.TryGetValue(portIdx, out rmonItem))
                            {
                                rmonItem = new RmonPortStats { PortIndex = portIdx };
                                rmonMap[portIdx] = rmonItem;
                            }

                            long.TryParse(kvp.Value, out long numVal);
                            switch (col)
                            {
                                case 3: rmonItem.DropEvents = numVal; break;
                                case 4: rmonItem.Octets = numVal; break;
                                case 5: rmonItem.Pkts = numVal; break;
                                case 6: rmonItem.BroadcastPkts = numVal; break;
                                case 7: rmonItem.MulticastPkts = numVal; break;
                                case 8: rmonItem.CrcAlignErrors = numVal; break;
                                case 9: rmonItem.UndersizePkts = numVal; break;
                                case 10: rmonItem.OversizePkts = numVal; break;
                                case 11: rmonItem.Fragments = numVal; break;
                                case 12: rmonItem.Jabbers = numVal; break;
                                case 13: rmonItem.Collisions = numVal; break;
                            }
                        }
                    }
                }
                result.RmonStats.AddRange(rmonMap.Values);
            }

            result.Interfaces.AddRange(ifMap.Values);

            return result;
        }
    }
}
