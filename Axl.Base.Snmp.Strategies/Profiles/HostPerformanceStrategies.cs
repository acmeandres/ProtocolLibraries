using System;
using System.Collections.Generic;
using Axl.Base.Models;
using Axl.Base.Snmp.Strategies.Core;

namespace Axl.Base.Snmp.Strategies.Profiles
{
    /// <summary>
    /// Catálogo de estrategias SNMP listas para usar para recolección de rendimiento (Performance) de Hosts/Servidores.
    /// Soporta Windows (HOST-RESOURCES-MIB) y Linux (UCD-SNMP-MIB + HOST-RESOURCES-MIB).
    /// </summary>
    public static class HostPerformanceStrategies
    {
        private class StorageItem
        {
            public string Type { get; set; }
            public string Descr { get; set; }
            public double AllocUnits { get; set; }
            public double Size { get; set; }
            public double Used { get; set; }
        }

        /// <summary>
        /// Estrategia para Windows Server y Workstations usando HOST-RESOURCES-MIB.
        /// Mapea CPU Cores (hrProcessorLoad), RAM física y Discos fijos (hrStorageTable).
        /// </summary>
        public static DynamicSnmpStrategy<Performance> Windows()
        {
            return new DynamicSnmpStrategy<Performance>("Windows_Host_Performance")
                .WithPriority(100)
                .When((sysObjectId, sysDescr) =>
                    (sysDescr != null && sysDescr.IndexOf("Windows", StringComparison.OrdinalIgnoreCase) >= 0) ||
                    (sysObjectId != null && sysObjectId.StartsWith("1.3.6.1.4.1.311.1.1.3")))
                .AddTable("cpuTable", "1.3.6.1.2.1.25.3.3.1.2")      // hrProcessorLoad
                .AddTable("storageTable", "1.3.6.1.2.1.25.2.3.1")    // hrStorageEntry (RAM y Discos)
                .Map(ctx =>
                {
                    var perf = new Performance();

                    // 1. CPU Cores
                    if (ctx.Tables.TryGetValue("cpuTable", out var cpuWalk) && cpuWalk != null)
                    {
                        var prcList = new List<Dictionary<string, string>>(cpuWalk.Count);
                        foreach (var kvp in cpuWalk)
                        {
                            int dotIndex = kvp.Key.LastIndexOf('.');
                            string coreId = dotIndex >= 0 ? kvp.Key.Substring(dotIndex + 1) : kvp.Key;
                            prcList.Add(new Dictionary<string, string>(2)
                            {
                                { "id", "CPU Core " + coreId },
                                { "carga", kvp.Value }
                            });
                        }
                        perf.AddPRC(prcList);
                    }

                    // 2. RAM y Discos
                    if (ctx.Tables.TryGetValue("storageTable", out var storageWalk) && storageWalk != null)
                    {
                        const string colType = "1.3.6.1.2.1.25.2.3.1.2.";
                        const string colDesc = "1.3.6.1.2.1.25.2.3.1.3.";
                        const string colAlloc = "1.3.6.1.2.1.25.2.3.1.4.";
                        const string colSize = "1.3.6.1.2.1.25.2.3.1.5.";
                        const string colUsed = "1.3.6.1.2.1.25.2.3.1.6.";

                        var storageRows = new Dictionary<int, StorageItem>();

                        foreach (var kvp in storageWalk)
                        {
                            string oid = kvp.Key;
                            int dot = oid.LastIndexOf('.');
                            if (dot < 0 || !int.TryParse(oid.Substring(dot + 1), out int rowIdx))
                                continue;

                            StorageItem item;
                            if (!storageRows.TryGetValue(rowIdx, out item))
                            {
                                item = new StorageItem();
                                storageRows[rowIdx] = item;
                            }

                            if (oid.StartsWith(colType))
                                item.Type = kvp.Value;
                            else if (oid.StartsWith(colDesc))
                                item.Descr = kvp.Value;
                            else if (oid.StartsWith(colAlloc) && double.TryParse(kvp.Value, out double aVal))
                                item.AllocUnits = aVal;
                            else if (oid.StartsWith(colSize) && double.TryParse(kvp.Value, out double sVal))
                                item.Size = sVal;
                            else if (oid.StartsWith(colUsed) && double.TryParse(kvp.Value, out double uVal))
                                item.Used = uVal;
                        }

                        var ramList = new List<Dictionary<string, string>>();
                        var hddList = new List<Dictionary<string, string>>();

                        foreach (var row in storageRows.Values)
                        {
                            if (string.IsNullOrEmpty(row.Type) || row.AllocUnits <= 0)
                                continue;

                            double totalBytes = row.Size * row.AllocUnits;
                            double usedBytes = row.Used * row.AllocUnits;
                            double freeBytes = Math.Max(0, totalBytes - usedBytes);

                            // RAM Física: hrStorageRam (1.3.6.1.2.1.25.2.1.2)
                            if (row.Type.IndexOf("1.3.6.1.2.1.25.2.1.2", StringComparison.Ordinal) >= 0)
                            {
                                ramList.Add(new Dictionary<string, string>(2)
                                {
                                    { "instalada", totalBytes.ToString() },
                                    { "libre", freeBytes.ToString() }
                                });
                            }
                            // Disco Fijo: hrStorageFixedDisk (1.3.6.1.2.1.25.2.1.4)
                            else if (row.Type.IndexOf("1.3.6.1.2.1.25.2.1.4", StringComparison.Ordinal) >= 0)
                            {
                                hddList.Add(new Dictionary<string, string>(3)
                                {
                                    { "nombre", !string.IsNullOrEmpty(row.Descr) ? row.Descr : "Storage" },
                                    { "capacidad", totalBytes.ToString() },
                                    { "libre", freeBytes.ToString() }
                                });
                            }
                        }

                        perf.AddRAM(ramList);
                        perf.AddHDD(hddList);
                    }

                    return perf;
                });
        }

        /// <summary>
        /// Estrategia para Hosts/Servidores Linux (Ubuntu, Debian, RHEL, CentOS, Alpine, etc.)
        /// Usa UCD-SNMP-MIB (memTotalReal, memAvailReal, laLoad) o HOST-RESOURCES-MIB según disponibilidad.
        /// </summary>
        public static DynamicSnmpStrategy<Performance> Linux()
        {
            return new DynamicSnmpStrategy<Performance>("Linux_Host_Performance")
                .WithPriority(100)
                .When((sysObjectId, sysDescr) =>
                    (sysDescr != null && sysDescr.IndexOf("Linux", StringComparison.OrdinalIgnoreCase) >= 0) ||
                    (sysObjectId != null && sysObjectId.StartsWith("1.3.6.1.4.1.8072.3.2."))) // Net-SNMP Linux
                // UCD-SNMP Escalares de CPU y Memoria
                .AddScalar("1.3.6.1.4.1.2021.10.1.3.1") // laLoad.1
                .AddScalar("1.3.6.1.4.1.2021.4.5.0")     // memTotalReal (kB)
                .AddScalar("1.3.6.1.4.1.2021.4.6.0")     // memAvailReal (kB)
                .AddScalar("1.3.6.1.4.1.2021.4.14.0")    // memBuffer (kB)
                .AddScalar("1.3.6.1.4.1.2021.4.15.0")    // memCached (kB)
                // hrProcessorLoad (para Cores individuales si Net-SNMP tiene host module habilitado)
                .AddTable("cpuTable", "1.3.6.1.2.1.25.3.3.1.2")
                // Discos (hrStorage)
                .AddTable("storageTable", "1.3.6.1.2.1.25.2.3.1")
                .Map(ctx =>
                {
                    var perf = new Performance();

                    // 1. CPU
                    if (ctx.Tables.TryGetValue("cpuTable", out var cpuWalk) && cpuWalk != null && cpuWalk.Count > 0)
                    {
                        var prcList = new List<Dictionary<string, string>>(cpuWalk.Count);
                        foreach (var kvp in cpuWalk)
                        {
                            int dot = kvp.Key.LastIndexOf('.');
                            string coreId = dot >= 0 ? kvp.Key.Substring(dot + 1) : kvp.Key;
                            prcList.Add(new Dictionary<string, string>(2)
                            {
                                { "id", "Core " + coreId },
                                { "carga", kvp.Value }
                            });
                        }
                        perf.AddPRC(prcList);
                    }
                    else if (ctx.Scalars.TryGetValue("1.3.6.1.4.1.2021.10.1.3.1", out var loadStr) && !string.IsNullOrEmpty(loadStr))
                    {
                        if (double.TryParse(loadStr, out double loadAvg))
                        {
                            var prcList = new List<Dictionary<string, string>>
                            {
                                new Dictionary<string, string> { { "id", "LoadAvg 1m" }, { "carga", (loadAvg * 10).ToString() } }
                            };
                            perf.AddPRC(prcList);
                        }
                    }

                    // 2. RAM (UCD-SNMP en kB -> bytes)
                    if (ctx.Scalars.TryGetValue("1.3.6.1.4.1.2021.4.5.0", out var totalKbStr) && double.TryParse(totalKbStr, out double totalKb))
                    {
                        double availKb = ctx.Scalars.TryGetValue("1.3.6.1.4.1.2021.4.6.0", out var aKbStr) && double.TryParse(aKbStr, out double aKb) ? aKb : 0;
                        double bufferKb = ctx.Scalars.TryGetValue("1.3.6.1.4.1.2021.4.14.0", out var bKbStr) && double.TryParse(bKbStr, out double bKb) ? bKb : 0;
                        double cachedKb = ctx.Scalars.TryGetValue("1.3.6.1.4.1.2021.4.15.0", out var cKbStr) && double.TryParse(cKbStr, out double cKb) ? cKb : 0;

                        double freeTotalKb = availKb + bufferKb + cachedKb;
                        double totalBytes = totalKb * 1024.0;
                        double freeBytes = freeTotalKb * 1024.0;

                        perf.AddRAM(new List<Dictionary<string, string>>
                        {
                            new Dictionary<string, string>
                            {
                                { "instalada", totalBytes.ToString() },
                                { "libre", freeBytes.ToString() }
                            }
                        });
                    }

                    // 3. Discos (hrStorageTable)
                    if (ctx.Tables.TryGetValue("storageTable", out var storageWalk) && storageWalk != null)
                    {
                        const string colType = "1.3.6.1.2.1.25.2.3.1.2.";
                        const string colDesc = "1.3.6.1.2.1.25.2.3.1.3.";
                        const string colAlloc = "1.3.6.1.2.1.25.2.3.1.4.";
                        const string colSize = "1.3.6.1.2.1.25.2.3.1.5.";
                        const string colUsed = "1.3.6.1.2.1.25.2.3.1.6.";

                        var storageRows = new Dictionary<int, StorageItem>();
                        foreach (var kvp in storageWalk)
                        {
                            string oid = kvp.Key;
                            int dot = oid.LastIndexOf('.');
                            if (dot < 0 || !int.TryParse(oid.Substring(dot + 1), out int rowIdx)) continue;

                            StorageItem item;
                            if (!storageRows.TryGetValue(rowIdx, out item))
                            {
                                item = new StorageItem();
                                storageRows[rowIdx] = item;
                            }

                            if (oid.StartsWith(colType)) item.Type = kvp.Value;
                            else if (oid.StartsWith(colDesc)) item.Descr = kvp.Value;
                            else if (oid.StartsWith(colAlloc) && double.TryParse(kvp.Value, out double aVal)) item.AllocUnits = aVal;
                            else if (oid.StartsWith(colSize) && double.TryParse(kvp.Value, out double sVal)) item.Size = sVal;
                            else if (oid.StartsWith(colUsed) && double.TryParse(kvp.Value, out double uVal)) item.Used = uVal;
                        }

                        var hddList = new List<Dictionary<string, string>>();
                        foreach (var row in storageRows.Values)
                        {
                            if (string.IsNullOrEmpty(row.Type) || row.AllocUnits <= 0) continue;
                            if (row.Type.IndexOf("1.3.6.1.2.1.25.2.1.4", StringComparison.Ordinal) >= 0)
                            {
                                double totalBytes = row.Size * row.AllocUnits;
                                double usedBytes = row.Used * row.AllocUnits;
                                double freeBytes = Math.Max(0, totalBytes - usedBytes);
                                hddList.Add(new Dictionary<string, string>(3)
                                {
                                    { "nombre", !string.IsNullOrEmpty(row.Descr) ? row.Descr : "/" },
                                    { "capacidad", totalBytes.ToString() },
                                    { "libre", freeBytes.ToString() }
                                });
                            }
                        }
                        perf.AddHDD(hddList);
                    }

                    return perf;
                });
        }

        /// <summary>
        /// Crea un registro configurado con soporte para Windows y Linux ordenados por prioridad.
        /// </summary>
        public static SnmpStrategyRegistry<Performance> CreateDefaultRegistry()
        {
            return new SnmpStrategyRegistry<Performance>()
                .Register(Windows())
                .Register(Linux());
        }
    }
}
