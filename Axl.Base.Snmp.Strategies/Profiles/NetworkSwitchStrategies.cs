using System;
using System.Collections.Generic;
using Axl.Base.Snmp.Strategies.Core;

namespace Axl.Base.Snmp.Strategies.Profiles
{
    /// <summary>
    /// Catálogo de estrategias SNMP de infraestructura de red multi-fabricante:
    /// - Extreme Networks (Summit / EXOS / VSP)
    /// - Cisco Systems (Catalyst / Nexus / IOS / IOS-XE)
    /// - HPE / Aruba (ProCurve / ArubaOS-S / CX)
    /// - Huawei (CloudEngine / Quidway VRP)
    /// - Fortinet (FortiGate / FortiSwitch)
    /// - Asus (AsusWRT Linux routers)
    /// - Standard MIB-II (RFC 1213 / RFC 2863 IF-MIB / RFC 1493 Bridge-STP fallback)
    /// </summary>
    public static class NetworkSwitchStrategies
    {
        public static ISnmpStrategy<NetworkSwitchMetrics> StandardMib2()
        {
            return new StandardMib2SwitchStrategy();
        }

        /// <summary>
        /// Estrategia para Switches Extreme Networks (EXOS, Summit, VSP).
        /// Adquiere CPU (1.3.6.1.4.1.1916.1.1.1.8.0), RAM Total/Free, Temperatura y Cambios de Topología STP/MSTP.
        /// </summary>
        public static DynamicSnmpStrategy<NetworkSwitchMetrics> Extreme()
        {
            return new DynamicSnmpStrategy<NetworkSwitchMetrics>("Extreme_Switch_Strategy")
                .WithPriority(100)
                .When((sysObjectId, sysDescr) =>
                    (sysObjectId != null && (sysObjectId.StartsWith("1.3.6.1.4.1.1916.") || sysObjectId.StartsWith("1.3.6.1.4.1.2272."))) ||
                    (sysDescr != null && (sysDescr.IndexOf("Extreme", StringComparison.OrdinalIgnoreCase) >= 0 || sysDescr.IndexOf("EXOS", StringComparison.OrdinalIgnoreCase) >= 0)))
                // OIDs de Chasis Extreme
                .AddScalar("1.3.6.1.4.1.1916.1.1.1.8.0") // extCpuPct
                .AddScalar("1.3.6.1.4.1.1916.1.1.1.5.0") // extMemTotalKb
                .AddScalar("1.3.6.1.4.1.1916.1.1.1.6.0") // extMemFreeKb
                .AddScalar("1.3.6.1.4.1.1916.1.1.1.7.0") // extTempCelsius
                // STP Topology
                .AddScalar("1.3.6.1.2.1.17.2.3.0")       // dot1dStpTopChanges
                .AddScalar("1.3.6.1.2.1.17.2.4.0")       // dot1dStpTimeSinceTopologyChange
                .AddScalar("1.3.6.1.2.1.17.2.5.0")       // dot1dStpDesignatedRoot
                .AddScalar("1.3.6.1.2.1.17.2.3.1")       // Fallback V1
                .AddScalar("1.3.6.1.2.1.17.2.4.1")
                // Entity MIB Model
                .AddScalar("1.3.6.1.2.1.47.1.1.1.1.13.1") // entPhysicalModelName
                // Interfaces
                .AddTable("ifTable", "1.3.6.1.2.1.2.2.1")
                .AddTable("ifXTable", "1.3.6.1.2.1.31.1.1.1")
                .AddTable("rmonTable", "1.3.6.1.2.1.16.1.1.1")
                .Map(ctx =>
                {
                    var baseStrat = new StandardMib2SwitchStrategy();
                    var metrics = baseStrat.BuildResult(ctx);

                    // CPU
                    string cpuStr = ctx.GetScalar("1.3.6.1.4.1.1916.1.1.1.8.0");
                    if (double.TryParse(cpuStr, out double cpu)) metrics.CpuPercent = cpu;

                    // RAM
                    string memTotStr = ctx.GetScalar("1.3.6.1.4.1.1916.1.1.1.5.0");
                    string memFreeStr = ctx.GetScalar("1.3.6.1.4.1.1916.1.1.1.6.0");
                    if (long.TryParse(memTotStr, out long mt)) metrics.MemoryTotalKb = mt;
                    if (long.TryParse(memFreeStr, out long mf)) metrics.MemoryFreeKb = mf;

                    if (metrics.MemoryTotalKb > 0 && metrics.MemoryFreeKb.HasValue)
                    {
                        metrics.MemoryPercent = Math.Round(((double)(metrics.MemoryTotalKb.Value - metrics.MemoryFreeKb.Value) / metrics.MemoryTotalKb.Value) * 100.0, 2);
                    }

                    // Temperatura
                    string tempStr = ctx.GetScalar("1.3.6.1.4.1.1916.1.1.1.7.0");
                    if (double.TryParse(tempStr, out double temp)) metrics.TemperatureCelsius = temp;

                    // Modelo
                    metrics.Model = ctx.GetScalar("1.3.6.1.2.1.47.1.1.1.1.13.1") ?? "ExtremeXOS Switch";

                    return metrics;
                });
        }

        /// <summary>
        /// Estrategia para Switches y Routers Cisco Systems (Catalyst, Nexus, ISR).
        /// Adquiere CPU (CISCO-PROCESS-MIB), Memoria (CISCO-MEMORY-POOL-MIB), Temperatura y cambios de topología STP/PVST+.
        /// </summary>
        public static DynamicSnmpStrategy<NetworkSwitchMetrics> Cisco()
        {
            return new DynamicSnmpStrategy<NetworkSwitchMetrics>("Cisco_Switch_Strategy")
                .WithPriority(100)
                .When((sysObjectId, sysDescr) =>
                    (sysObjectId != null && sysObjectId.StartsWith("1.3.6.1.4.1.9.")) ||
                    (sysDescr != null && sysDescr.IndexOf("Cisco", StringComparison.OrdinalIgnoreCase) >= 0))
                // Chasis Cisco
                .AddScalar("1.3.6.1.4.1.9.9.109.1.1.1.1.6.1") // cpmCPUTotal5minRev
                .AddScalar("1.3.6.1.4.1.9.9.109.1.1.1.1.5.1") // cpmCPUTotal1minRev
                .AddScalar("1.3.6.1.4.1.9.9.48.1.1.1.5.1")    // ciscoMemoryPoolUsed (bytes)
                .AddScalar("1.3.6.1.4.1.9.9.48.1.1.1.6.1")    // ciscoMemoryPoolFree (bytes)
                .AddScalar("1.3.6.1.4.1.9.9.13.1.3.1.3.1")    // ciscoEnvMonTemperatureValue
                // STP Topology (dot1dStp o per-VLAN)
                .AddScalar("1.3.6.1.2.1.17.2.3.0")
                .AddScalar("1.3.6.1.2.1.17.2.4.0")
                .AddScalar("1.3.6.1.2.1.17.2.5.0")
                .AddScalar("1.3.6.1.2.1.17.2.3.1")
                .AddScalar("1.3.6.1.2.1.17.2.4.1")
                .AddScalar("1.3.6.1.4.1.9.9.23.1.3.4.0")      // cdpGlobalDeviceId / RootMac fallback
                .AddScalar("1.3.6.1.2.1.47.1.1.1.1.13.1")     // entPhysicalModelName
                // Interfaces
                .AddTable("ifTable", "1.3.6.1.2.1.2.2.1")
                .AddTable("ifXTable", "1.3.6.1.2.1.31.1.1.1")
                .AddTable("rmonTable", "1.3.6.1.2.1.16.1.1.1")
                .Map(ctx =>
                {
                    var baseStrat = new StandardMib2SwitchStrategy();
                    var metrics = baseStrat.BuildResult(ctx);

                    // CPU (5 min o 1 min)
                    string cpuStr = ctx.GetScalar("1.3.6.1.4.1.9.9.109.1.1.1.1.6.1", "1.3.6.1.4.1.9.9.109.1.1.1.1.5.1");
                    if (double.TryParse(cpuStr, out double cpu)) metrics.CpuPercent = cpu;

                    // Memoria
                    string memUsedStr = ctx.GetScalar("1.3.6.1.4.1.9.9.48.1.1.1.5.1");
                    string memFreeStr = ctx.GetScalar("1.3.6.1.4.1.9.9.48.1.1.1.6.1");
                    long mu = long.TryParse(memUsedStr, out long uBytes) ? uBytes : 0;
                    long mf = long.TryParse(memFreeStr, out long fBytes) ? fBytes : 0;
                    if (mu > 0 || mf > 0)
                    {
                        long totalBytes = mu + mf;
                        metrics.MemoryTotalKb = totalBytes / 1024;
                        metrics.MemoryFreeKb = mf / 1024;
                        metrics.MemoryPercent = Math.Round(((double)mu / totalBytes) * 100.0, 2);
                    }

                    // Temperatura
                    string tempStr = ctx.GetScalar("1.3.6.1.4.1.9.9.13.1.3.1.3.1");
                    if (double.TryParse(tempStr, out double temp)) metrics.TemperatureCelsius = temp;

                    // Root MAC
                    if (string.IsNullOrEmpty(metrics.DesignatedRootMac))
                    {
                        metrics.DesignatedRootMac = ctx.GetScalar("1.3.6.1.4.1.9.9.23.1.3.4.0") ?? string.Empty;
                    }

                    metrics.Model = ctx.GetScalar("1.3.6.1.2.1.47.1.1.1.1.13.1") ?? "Cisco IOS Switch";

                    return metrics;
                });
        }

        /// <summary>
        /// Estrategia para Switches HPE / Aruba (ArubaOS-S, ProCurve, CX).
        /// OIDs: CPU (1.3.6.1.4.1.11.2.14.11.5.1.9.6.1.0), Memoria Total/Libre y Cambios STP.
        /// </summary>
        public static DynamicSnmpStrategy<NetworkSwitchMetrics> Aruba()
        {
            return new DynamicSnmpStrategy<NetworkSwitchMetrics>("Aruba_Switch_Strategy")
                .WithPriority(100)
                .When((sysObjectId, sysDescr) =>
                    (sysObjectId != null && (sysObjectId.StartsWith("1.3.6.1.4.1.11.2.14.") || sysObjectId.StartsWith("1.3.6.1.4.1.47196."))) ||
                    (sysDescr != null && (sysDescr.IndexOf("Aruba", StringComparison.OrdinalIgnoreCase) >= 0 || sysDescr.IndexOf("ProCurve", StringComparison.OrdinalIgnoreCase) >= 0 || sysDescr.IndexOf("HP J", StringComparison.OrdinalIgnoreCase) >= 0)))
                // Chasis HP / Aruba
                .AddScalar("1.3.6.1.4.1.11.2.14.11.5.1.9.6.1.0") // hpCpuPct
                .AddScalar("1.3.6.1.4.1.11.2.14.11.5.1.9.6.2.0") // hpMemTotalBytes
                .AddScalar("1.3.6.1.4.1.11.2.14.11.5.1.9.6.3.0") // hpMemFreeBytes
                // STP Topology
                .AddScalar("1.3.6.1.2.1.17.2.3.0")
                .AddScalar("1.3.6.1.2.1.17.2.4.0")
                .AddScalar("1.3.6.1.2.1.17.2.5.0")
                .AddScalar("1.3.6.1.2.1.47.1.1.1.1.13.1")
                // Interfaces
                .AddTable("ifTable", "1.3.6.1.2.1.2.2.1")
                .AddTable("ifXTable", "1.3.6.1.2.1.31.1.1.1")
                .AddTable("rmonTable", "1.3.6.1.2.1.16.1.1.1")
                .Map(ctx =>
                {
                    var baseStrat = new StandardMib2SwitchStrategy();
                    var metrics = baseStrat.BuildResult(ctx);

                    string cpuStr = ctx.GetScalar("1.3.6.1.4.1.11.2.14.11.5.1.9.6.1.0");
                    if (double.TryParse(cpuStr, out double cpu)) metrics.CpuPercent = cpu;

                    string memTotStr = ctx.GetScalar("1.3.6.1.4.1.11.2.14.11.5.1.9.6.2.0");
                    string memFreeStr = ctx.GetScalar("1.3.6.1.4.1.11.2.14.11.5.1.9.6.3.0");
                    if (long.TryParse(memTotStr, out long mtBytes)) metrics.MemoryTotalKb = mtBytes / 1024;
                    if (long.TryParse(memFreeStr, out long mfBytes)) metrics.MemoryFreeKb = mfBytes / 1024;

                    if (metrics.MemoryTotalKb > 0 && metrics.MemoryFreeKb.HasValue)
                    {
                        metrics.MemoryPercent = Math.Round(((double)(metrics.MemoryTotalKb.Value - metrics.MemoryFreeKb.Value) / metrics.MemoryTotalKb.Value) * 100.0, 2);
                    }

                    metrics.Model = ctx.GetScalar("1.3.6.1.2.1.47.1.1.1.1.13.1") ?? "Aruba/HPE Switch";

                    return metrics;
                });
        }

        /// <summary>
        /// Estrategia para Switches Huawei (CloudEngine, S-Series VRP).
        /// CPU (1.3.6.1.4.1.2011.5.25.31.1.1.1.1.5.0) y Memoria % (1.3.6.1.4.1.2011.5.25.31.1.1.1.1.7.0).
        /// </summary>
        public static DynamicSnmpStrategy<NetworkSwitchMetrics> Huawei()
        {
            return new DynamicSnmpStrategy<NetworkSwitchMetrics>("Huawei_Switch_Strategy")
                .WithPriority(100)
                .When((sysObjectId, sysDescr) =>
                    (sysObjectId != null && sysObjectId.StartsWith("1.3.6.1.4.1.2011.")) ||
                    (sysDescr != null && (sysDescr.IndexOf("Huawei", StringComparison.OrdinalIgnoreCase) >= 0 || sysDescr.IndexOf("VRP", StringComparison.OrdinalIgnoreCase) >= 0)))
                .AddScalar("1.3.6.1.4.1.2011.5.25.31.1.1.1.1.5.0") // hwCpuPct
                .AddScalar("1.3.6.1.4.1.2011.5.25.31.1.1.1.1.7.0") // hwMemPct
                .AddScalar("1.3.6.1.2.1.17.2.3.0")
                .AddScalar("1.3.6.1.2.1.17.2.4.0")
                .AddScalar("1.3.6.1.2.1.17.2.5.0")
                .AddTable("ifTable", "1.3.6.1.2.1.2.2.1")
                .AddTable("ifXTable", "1.3.6.1.2.1.31.1.1.1")
                .AddTable("rmonTable", "1.3.6.1.2.1.16.1.1.1")
                .Map(ctx =>
                {
                    var baseStrat = new StandardMib2SwitchStrategy();
                    var metrics = baseStrat.BuildResult(ctx);

                    string cpuStr = ctx.GetScalar("1.3.6.1.4.1.2011.5.25.31.1.1.1.1.5.0");
                    if (double.TryParse(cpuStr, out double cpu)) metrics.CpuPercent = cpu;

                    string memStr = ctx.GetScalar("1.3.6.1.4.1.2011.5.25.31.1.1.1.1.7.0");
                    if (double.TryParse(memStr, out double mem)) metrics.MemoryPercent = mem;

                    metrics.Model = "Huawei VRP Switch";
                    return metrics;
                });
        }

        /// <summary>
        /// Estrategia para Dispositivos Fortinet (FortiGate, FortiSwitch).
        /// CPU (1.3.6.1.4.1.12356.101.4.1.3.0) y Memoria % (1.3.6.1.4.1.12356.101.4.1.4.0).
        /// </summary>
        public static DynamicSnmpStrategy<NetworkSwitchMetrics> Fortinet()
        {
            return new DynamicSnmpStrategy<NetworkSwitchMetrics>("Fortinet_Switch_Strategy")
                .WithPriority(100)
                .When((sysObjectId, sysDescr) =>
                    (sysObjectId != null && sysObjectId.StartsWith("1.3.6.1.4.1.12356.")) ||
                    (sysDescr != null && sysDescr.IndexOf("Forti", StringComparison.OrdinalIgnoreCase) >= 0))
                .AddScalar("1.3.6.1.4.1.12356.101.4.1.3.0") // fgCpuPct
                .AddScalar("1.3.6.1.4.1.12356.101.4.1.4.0") // fgMemPct
                .AddScalar("1.3.6.1.2.1.17.2.3.0")
                .AddScalar("1.3.6.1.2.1.17.2.4.0")
                .AddTable("ifTable", "1.3.6.1.2.1.2.2.1")
                .AddTable("ifXTable", "1.3.6.1.2.1.31.1.1.1")
                .AddTable("rmonTable", "1.3.6.1.2.1.16.1.1.1")
                .Map(ctx =>
                {
                    var baseStrat = new StandardMib2SwitchStrategy();
                    var metrics = baseStrat.BuildResult(ctx);

                    string cpuStr = ctx.GetScalar("1.3.6.1.4.1.12356.101.4.1.3.0");
                    if (double.TryParse(cpuStr, out double cpu)) metrics.CpuPercent = cpu;

                    string memStr = ctx.GetScalar("1.3.6.1.4.1.12356.101.4.1.4.0");
                    if (double.TryParse(memStr, out double mem)) metrics.MemoryPercent = mem;

                    metrics.Model = "Fortinet Security Appliance";
                    return metrics;
                });
        }

        /// <summary>
        /// Estrategia para Routers / APs ASUS (RT-BE92U, RT-AX88U, AsusWRT Merlin) con Linux kernel embebido.
        /// </summary>
        public static DynamicSnmpStrategy<NetworkSwitchMetrics> AsusRouter()
        {
            return new DynamicSnmpStrategy<NetworkSwitchMetrics>("Asus_Router_Strategy")
                .WithPriority(100)
                .When((sysObjectId, sysDescr) =>
                    (sysDescr != null && (sysDescr.IndexOf("RT-BE92U", StringComparison.OrdinalIgnoreCase) >= 0 || sysDescr.IndexOf("ASUS", StringComparison.OrdinalIgnoreCase) >= 0)) ||
                    (sysObjectId != null && sysObjectId.StartsWith("1.3.6.1.4.1.2021.")))
                .AddScalar("1.3.6.1.4.1.2021.10.1.3.1") // CPU Load 1 min
                .AddScalar("1.3.6.1.4.1.2021.4.5.0")    // RAM Total (kB)
                .AddScalar("1.3.6.1.4.1.2021.4.6.0")    // RAM Free (kB)
                .AddScalar("1.3.6.1.2.1.17.2.3.0")      // STP Changes si está en modo switch/bridge
                .AddScalar("1.3.6.1.2.1.17.2.4.0")
                .AddTable("ifTable", "1.3.6.1.2.1.2.2.1")
                .AddTable("ifXTable", "1.3.6.1.2.1.31.1.1.1")
                .Map(ctx =>
                {
                    var baseStrat = new StandardMib2SwitchStrategy();
                    var metrics = baseStrat.BuildResult(ctx);

                    string cpuStr = ctx.GetScalar("1.3.6.1.4.1.2021.10.1.3.1");
                    if (double.TryParse(cpuStr, out double cpu)) metrics.CpuPercent = cpu * 100.0; // Normalizado

                    string memTotStr = ctx.GetScalar("1.3.6.1.4.1.2021.4.5.0");
                    string memFreeStr = ctx.GetScalar("1.3.6.1.4.1.2021.4.6.0");
                    if (long.TryParse(memTotStr, out long mt)) metrics.MemoryTotalKb = mt;
                    if (long.TryParse(memFreeStr, out long mf)) metrics.MemoryFreeKb = mf;

                    if (metrics.MemoryTotalKb > 0 && metrics.MemoryFreeKb.HasValue)
                    {
                        metrics.MemoryPercent = Math.Round(((double)(metrics.MemoryTotalKb.Value - metrics.MemoryFreeKb.Value) / metrics.MemoryTotalKb.Value) * 100.0, 2);
                    }

                    metrics.Model = "ASUS RT-BE92U / AsusWRT Router";
                    return metrics;
                });
        }

        /// <summary>
        /// Crea un registro configurado para infraestructura de red multi-marca
        /// (Extreme, Cisco, Aruba/HP, Huawei, Fortinet, Asus) con fallback a Standard MIB-II.
        /// </summary>
        public static SnmpStrategyRegistry<NetworkSwitchMetrics> CreateDefaultRegistry()
        {
            return new SnmpStrategyRegistry<NetworkSwitchMetrics>()
                .Register(Extreme())
                .Register(Cisco())
                .Register(Aruba())
                .Register(Huawei())
                .Register(Fortinet())
                .Register(AsusRouter())
                .SetDefaultFallback(StandardMib2());
        }
    }
}
