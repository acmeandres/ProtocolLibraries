using System;
using System.Collections.Generic;
using System.Globalization;
using Axl.Base.Snmp.Strategies.Core;
using Axl.Base.Snmp.Strategies.Models;

namespace Axl.Base.Snmp.Strategies.Profiles
{
    /// <summary>
    /// Catálogo de estrategias SNMP especializadas en Firewalls y Appliances de Ciberseguridad.
    /// Soporta Fortinet FortiGate, Palo Alto Networks (PAN-OS), Check Point Gaia, Cisco ASA y Firewalls genéricos.
    /// </summary>
    public static class FirewallStrategies
    {
        public static readonly string FortinetEnterpriseRoot = "1.3.6.1.4.1.12356";
        public static readonly string PaloAltoEnterpriseRoot = "1.3.6.1.4.1.25461";
        public static readonly string CheckPointEnterpriseRoot = "1.3.6.1.4.1.2620";
        public static readonly string CiscoAsaEnterpriseRoot = "1.3.6.1.4.1.9.1.669";
        public static readonly string CiscoFirepowerEnterpriseRoot = "1.3.6.1.4.1.9.1.2030";

        /// <summary>
        /// Crea una estrategia para Firewalls Fortinet FortiGate (FORTINET-FORTIGATE-MIB).
        /// Captura CPU, RAM, Uso de disco, Sesiones concurrentes activas, CPS (tasa de sesiones) y modo HA.
        /// </summary>
        public static DynamicSnmpStrategy<FirewallMetrics> Fortinet()
        {
            return new DynamicSnmpStrategy<FirewallMetrics>("Fortinet_FortiGate_Firewall")
                .WithPriority(100)
                .When((sysObjectId, sysDescr) =>
                    (sysObjectId != null && sysObjectId.StartsWith(FortinetEnterpriseRoot)) ||
                    (sysDescr != null && sysDescr.IndexOf("FortiGate", StringComparison.OrdinalIgnoreCase) >= 0))
                .AddScalar("1.3.6.1.4.1.12356.101.4.1.3.0")  // fgSysCpuUsage
                .AddScalar("1.3.6.1.4.1.12356.101.4.1.4.0")  // fgSysMemUsage
                .AddScalar("1.3.6.1.4.1.12356.101.4.1.6.0")  // fgSysDiskUsage
                .AddScalar("1.3.6.1.4.1.12356.101.4.1.8.0")  // fgSysSesCount
                .AddScalar("1.3.6.1.4.1.12356.101.4.1.11.0") // fgSysSesRate
                .AddScalar("1.3.6.1.4.1.12356.101.13.2.1.1.2.1") // fgHaSystemMode
                .AddTable("ifTable", "1.3.6.1.2.1.2.2.1")
                .AddTable("ifXTable", "1.3.6.1.2.1.31.1.1.1")
                .AddTable("vpnTable", "1.3.6.1.4.1.12356.101.12.2.1.1.1") // fgVpnTunEntPhase2Name
                .Map(ctx =>
                {
                    var metrics = CreateBaseFirewallMetrics(ctx);

                    // fgSysCpuUsage
                    var cpuRaw = ctx.GetScalar("1.3.6.1.4.1.12356.101.4.1.3.0");
                    if (double.TryParse(cpuRaw, NumberStyles.Any, CultureInfo.InvariantCulture, out var cpuVal))
                        metrics.CpuPercent = cpuVal;

                    // fgSysMemUsage
                    var memRaw = ctx.GetScalar("1.3.6.1.4.1.12356.101.4.1.4.0");
                    if (double.TryParse(memRaw, NumberStyles.Any, CultureInfo.InvariantCulture, out var memVal))
                        metrics.MemoryPercent = memVal;

                    // fgSysDiskUsage
                    var diskRaw = ctx.GetScalar("1.3.6.1.4.1.12356.101.4.1.6.0");
                    if (double.TryParse(diskRaw, NumberStyles.Any, CultureInfo.InvariantCulture, out var diskVal))
                        metrics.DiskUsagePercent = diskVal;

                    // fgSysSesCount
                    var sesRaw = ctx.GetScalar("1.3.6.1.4.1.12356.101.4.1.8.0");
                    if (long.TryParse(sesRaw, NumberStyles.Any, CultureInfo.InvariantCulture, out var sesCount))
                        metrics.ActiveSessions = sesCount;

                    // fgSysSesRate
                    var sesRateRaw = ctx.GetScalar("1.3.6.1.4.1.12356.101.4.1.11.0");
                    if (long.TryParse(sesRateRaw, NumberStyles.Any, CultureInfo.InvariantCulture, out var sesRate))
                        metrics.SessionRatePerSec = sesRate;

                    // fgHaSystemMode (1=standalone, 2=activePassive, 3=activeActive)
                    var haRaw = ctx.GetScalar("1.3.6.1.4.1.12356.101.13.2.1.1.2.1");
                    if (haRaw == "1") metrics.HaStatus = "Standalone";
                    else if (haRaw == "2") metrics.HaStatus = "Active-Passive";
                    else if (haRaw == "3") metrics.HaStatus = "Active-Active";
                    else if (!string.IsNullOrEmpty(haRaw)) metrics.HaStatus = "HA (" + haRaw + ")";

                    // VPN Tunnels
                    if (ctx.Tables.TryGetValue("vpnTable", out var vpnRows) && vpnRows != null)
                    {
                        metrics.VpnTunnelsUp = vpnRows.Count;
                    }

                    PopulateInterfaces(ctx, metrics);
                    return metrics;
                });
        }

        /// <summary>
        /// Crea una estrategia para Firewalls Palo Alto Networks PAN-OS (PAN-COMMON-MIB).
        /// Captura sesiones activas, modelo de chasis, estado de HA (panHAState) y túneles VPN.
        /// </summary>
        public static DynamicSnmpStrategy<FirewallMetrics> PaloAlto()
        {
            return new DynamicSnmpStrategy<FirewallMetrics>("PaloAlto_PanOS_Firewall")
                .WithPriority(100)
                .When((sysObjectId, sysDescr) =>
                    (sysObjectId != null && sysObjectId.StartsWith(PaloAltoEnterpriseRoot)) ||
                    (sysDescr != null && (sysDescr.IndexOf("Palo Alto", StringComparison.OrdinalIgnoreCase) >= 0 || sysDescr.IndexOf("PAN-OS", StringComparison.OrdinalIgnoreCase) >= 0)))
                .AddScalar("1.3.6.1.4.1.25461.2.1.2.2.1.0") // panChassisType
                .AddScalar("1.3.6.1.4.1.25461.2.1.2.3.1.0") // panSessionActive
                .AddScalar("1.3.6.1.4.1.25461.2.1.2.1.11.0") // panHAState
                .AddScalar("1.3.6.1.4.1.25461.2.1.2.5.1.0") // panVpnActiveTunnels
                .AddTable("ifTable", "1.3.6.1.2.1.2.2.1")
                .AddTable("ifXTable", "1.3.6.1.2.1.31.1.1.1")
                .AddTable("hrProcessorLoad", "1.3.6.1.2.1.25.3.3.1.2") // Host Resources CPU
                .Map(ctx =>
                {
                    var metrics = CreateBaseFirewallMetrics(ctx);

                    var model = ctx.GetScalar("1.3.6.1.4.1.25461.2.1.2.2.1.0");
                    if (!string.IsNullOrEmpty(model))
                        metrics.Model = model;

                    var sesRaw = ctx.GetScalar("1.3.6.1.4.1.25461.2.1.2.3.1.0");
                    if (long.TryParse(sesRaw, NumberStyles.Any, CultureInfo.InvariantCulture, out var sesCount))
                        metrics.ActiveSessions = sesCount;

                    var haRaw = ctx.GetScalar("1.3.6.1.4.1.25461.2.1.2.1.11.0");
                    if (!string.IsNullOrEmpty(haRaw))
                        metrics.HaStatus = haRaw;

                    var vpnRaw = ctx.GetScalar("1.3.6.1.4.1.25461.2.1.2.5.1.0");
                    if (int.TryParse(vpnRaw, NumberStyles.Any, CultureInfo.InvariantCulture, out var vpnCount))
                        metrics.VpnTunnelsUp = vpnCount;

                    // CPU desde HOST-RESOURCES-MIB hrProcessorLoad
                    if (ctx.Tables.TryGetValue("hrProcessorLoad", out var cpuRows) && cpuRows != null && cpuRows.Count > 0)
                    {
                        double sum = 0;
                        int count = 0;
                        foreach (var pair in cpuRows)
                        {
                            if (double.TryParse(pair.Value, NumberStyles.Any, CultureInfo.InvariantCulture, out var val))
                            {
                                sum += val;
                                count++;
                            }
                        }
                        if (count > 0)
                            metrics.CpuPercent = Math.Round(sum / count, 2);
                    }

                    PopulateInterfaces(ctx, metrics);
                    return metrics;
                });
        }

        /// <summary>
        /// Crea una estrategia para Firewalls Check Point Gaia OS (CHECKPOINT-MIB).
        /// Captura conexiones activas (fwNumConn), uso de multi-core CPU y estado de ClusterXL / HA.
        /// </summary>
        public static DynamicSnmpStrategy<FirewallMetrics> CheckPoint()
        {
            return new DynamicSnmpStrategy<FirewallMetrics>("CheckPoint_Gaia_Firewall")
                .WithPriority(100)
                .When((sysObjectId, sysDescr) =>
                    (sysObjectId != null && sysObjectId.StartsWith(CheckPointEnterpriseRoot)) ||
                    (sysDescr != null && sysDescr.IndexOf("Check Point", StringComparison.OrdinalIgnoreCase) >= 0))
                .AddScalar("1.3.6.1.4.1.2620.1.1.25.3.0") // fwNumConn
                .AddScalar("1.3.6.1.4.1.2620.1.6.7.2.4.0") // multiProcUsage
                .AddScalar("1.3.6.1.4.1.2620.1.5.6.0")     // haState
                .AddTable("ifTable", "1.3.6.1.2.1.2.2.1")
                .AddTable("ifXTable", "1.3.6.1.2.1.31.1.1.1")
                .Map(ctx =>
                {
                    var metrics = CreateBaseFirewallMetrics(ctx);

                    var connRaw = ctx.GetScalar("1.3.6.1.4.1.2620.1.1.25.3.0");
                    if (long.TryParse(connRaw, NumberStyles.Any, CultureInfo.InvariantCulture, out var conns))
                        metrics.ActiveSessions = conns;

                    var cpuRaw = ctx.GetScalar("1.3.6.1.4.1.2620.1.6.7.2.4.0");
                    if (double.TryParse(cpuRaw, NumberStyles.Any, CultureInfo.InvariantCulture, out var cpuVal))
                        metrics.CpuPercent = cpuVal;

                    var haRaw = ctx.GetScalar("1.3.6.1.4.1.2620.1.5.6.0");
                    if (!string.IsNullOrEmpty(haRaw))
                        metrics.HaStatus = haRaw;

                    PopulateInterfaces(ctx, metrics);
                    return metrics;
                });
        }

        /// <summary>
        /// Crea una estrategia para Firewalls Cisco ASA / Firepower (CISCO-ASA / CISCO-FIREPOWER).
        /// Captura sesiones en uso (cfwConnectionStatValue), CPU 5 min y túneles IPsec VPN globales.
        /// </summary>
        public static DynamicSnmpStrategy<FirewallMetrics> CiscoAsa()
        {
            return new DynamicSnmpStrategy<FirewallMetrics>("Cisco_ASA_Firepower_Firewall")
                .WithPriority(100)
                .When((sysObjectId, sysDescr) =>
                    (sysObjectId != null && (sysObjectId.StartsWith(CiscoAsaEnterpriseRoot) || sysObjectId.StartsWith(CiscoFirepowerEnterpriseRoot))) ||
                    (sysDescr != null && (sysDescr.IndexOf("Cisco Adaptive Security Appliance", StringComparison.OrdinalIgnoreCase) >= 0 || sysDescr.IndexOf("Firepower", StringComparison.OrdinalIgnoreCase) >= 0)))
                .AddScalar("1.3.6.1.4.1.9.9.147.1.2.2.2.1.5.40.6") // cfwConnectionStatValue.currentInUse
                .AddScalar("1.3.6.1.4.1.9.9.109.1.1.1.1.6.1")       // cisco 5min CPU
                .AddScalar("1.3.6.1.4.1.9.9.48.1.1.1.5.1")         // mem used
                .AddScalar("1.3.6.1.4.1.9.9.48.1.1.1.6.1")         // mem free
                .AddScalar("1.3.6.1.4.1.9.9.171.1.2.1.1.0")        // cipSecGlobalActiveTunnels
                .AddTable("ifTable", "1.3.6.1.2.1.2.2.1")
                .AddTable("ifXTable", "1.3.6.1.2.1.31.1.1.1")
                .Map(ctx =>
                {
                    var metrics = CreateBaseFirewallMetrics(ctx);

                    var connRaw = ctx.GetScalar("1.3.6.1.4.1.9.9.147.1.2.2.2.1.5.40.6");
                    if (long.TryParse(connRaw, NumberStyles.Any, CultureInfo.InvariantCulture, out var conns))
                        metrics.ActiveSessions = conns;

                    var cpuRaw = ctx.GetScalar("1.3.6.1.4.1.9.9.109.1.1.1.1.6.1");
                    if (double.TryParse(cpuRaw, NumberStyles.Any, CultureInfo.InvariantCulture, out var cpuVal))
                        metrics.CpuPercent = cpuVal;

                    var memUsedRaw = ctx.GetScalar("1.3.6.1.4.1.9.9.48.1.1.1.5.1");
                    var memFreeRaw = ctx.GetScalar("1.3.6.1.4.1.9.9.48.1.1.1.6.1");
                    long mu = long.TryParse(memUsedRaw, NumberStyles.Any, CultureInfo.InvariantCulture, out var u) ? u : 0;
                    long mf = long.TryParse(memFreeRaw, NumberStyles.Any, CultureInfo.InvariantCulture, out var f) ? f : 0;
                    if (mu > 0 || mf > 0)
                    {
                        long total = mu + mf;
                        metrics.MemoryTotalKb = total / 1024;
                        metrics.MemoryFreeKb = mf / 1024;
                        metrics.MemoryPercent = Math.Round(((double)mu / total) * 100.0, 2);
                    }

                    var vpnRaw = ctx.GetScalar("1.3.6.1.4.1.9.9.171.1.2.1.1.0");
                    if (int.TryParse(vpnRaw, NumberStyles.Any, CultureInfo.InvariantCulture, out var vpnCount))
                        metrics.VpnTunnelsUp = vpnCount;

                    PopulateInterfaces(ctx, metrics);
                    return metrics;
                });
        }

        /// <summary>
        /// Estrategia genérica para cualquier Firewall basada en MIB-II estándar e interfaces.
        /// </summary>
        public static DynamicSnmpStrategy<FirewallMetrics> GenericFirewall()
        {
            return new DynamicSnmpStrategy<FirewallMetrics>("Generic_Firewall_Strategy")
                .WithPriority(10)
                .AddTable("ifTable", "1.3.6.1.2.1.2.2.1")
                .AddTable("ifXTable", "1.3.6.1.2.1.31.1.1.1")
                .Map(ctx =>
                {
                    var metrics = CreateBaseFirewallMetrics(ctx);
                    PopulateInterfaces(ctx, metrics);
                    return metrics;
                });
        }

        /// <summary>
        /// Construye un registro de detección automática para firewalls con todas las marcas soportadas.
        /// </summary>
        public static SnmpStrategyRegistry<FirewallMetrics> CreateDefaultRegistry()
        {
            var registry = new SnmpStrategyRegistry<FirewallMetrics>(GenericFirewall());
            registry.Register(Fortinet());
            registry.Register(PaloAlto());
            registry.Register(CheckPoint());
            registry.Register(CiscoAsa());
            return registry;
        }

        #region Helpers

        private static FirewallMetrics CreateBaseFirewallMetrics(SnmpExecutionContext ctx)
        {
            var metrics = new FirewallMetrics
            {
                DeviceName = ctx.SysName,
                FirmwareVersion = ctx.SysDescr,
                SysObjectId = ctx.SysObjectId
            };

            if (long.TryParse(ctx.SysUpTime, NumberStyles.Any, CultureInfo.InvariantCulture, out var ticks))
            {
                metrics.UpTime = TimeSpan.FromMilliseconds(ticks * 10);
            }

            return metrics;
        }

        private static void PopulateInterfaces(SnmpExecutionContext ctx, FirewallMetrics metrics)
        {
            if (!ctx.Tables.TryGetValue("ifTable", out var ifTable) || ifTable == null)
                return;

            ctx.Tables.TryGetValue("ifXTable", out var ifXTable);

            // ifDescr OID prefix: 1.3.6.1.2.1.2.2.1.2
            foreach (var kvp in ifTable)
            {
                if (kvp.Key.StartsWith("1.3.6.1.2.1.2.2.1.2."))
                {
                    int index = ExtractIndex(kvp.Key);
                    var item = new NetworkInterfaceItem
                    {
                        Index = index,
                        Name = kvp.Value
                    };

                    // OperStatus: 1.3.6.1.2.1.2.2.1.8.{index}
                    if (ifTable.TryGetValue("1.3.6.1.2.1.2.2.1.8." + index, out var oper))
                        item.OperStatus = oper == "1" ? "Up" : "Down";

                    // AdminStatus: 1.3.6.1.2.1.2.2.1.7.{index}
                    if (ifTable.TryGetValue("1.3.6.1.2.1.2.2.1.7." + index, out var admin))
                        item.AdminStatus = admin == "1" ? "Up" : "Down";

                    // Speed: 1.3.6.1.2.1.2.2.1.5.{index}
                    if (ifTable.TryGetValue("1.3.6.1.2.1.2.2.1.5." + index, out var speed) &&
                        long.TryParse(speed, NumberStyles.Any, CultureInfo.InvariantCulture, out var speedVal))
                    {
                        item.SpeedBits = speedVal;
                    }

                    // Octets (prefer 64-bit HC counters from ifXTable)
                    if (ifXTable != null && ifXTable.TryGetValue("1.3.6.1.2.1.31.1.1.1.6." + index, out var inHc) &&
                        long.TryParse(inHc, NumberStyles.Any, CultureInfo.InvariantCulture, out var inHcVal))
                    {
                        item.InOctets = inHcVal;
                    }
                    else if (ifTable.TryGetValue("1.3.6.1.2.1.2.2.1.10." + index, out var inOct) &&
                             long.TryParse(inOct, NumberStyles.Any, CultureInfo.InvariantCulture, out var inOctVal))
                    {
                        item.InOctets = inOctVal;
                    }

                    if (ifXTable != null && ifXTable.TryGetValue("1.3.6.1.2.1.31.1.1.1.10." + index, out var outHc) &&
                        long.TryParse(outHc, NumberStyles.Any, CultureInfo.InvariantCulture, out var outHcVal))
                    {
                        item.OutOctets = outHcVal;
                    }
                    else if (ifTable.TryGetValue("1.3.6.1.2.1.2.2.1.16." + index, out var outOct) &&
                             long.TryParse(outOct, NumberStyles.Any, CultureInfo.InvariantCulture, out var outOctVal))
                    {
                        item.OutOctets = outOctVal;
                    }

                    metrics.Interfaces.Add(item);
                }
            }
        }

        private static int ExtractIndex(string oid)
        {
            var lastDot = oid.LastIndexOf('.');
            if (lastDot >= 0 && int.TryParse(oid.Substring(lastDot + 1), out var idx))
                return idx;
            return 0;
        }

        #endregion
    }
}
