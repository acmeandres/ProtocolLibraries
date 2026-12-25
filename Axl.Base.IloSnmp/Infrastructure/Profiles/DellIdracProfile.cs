using System;
using System.Collections.Generic;
using System.Globalization;
using Axl.Base.Models;

namespace Axl.Base.IloSnmp.Infrastructure.Profiles
{
    /// <summary>
    /// Perfil de recolección para Dell PowerEdge con iDRAC 7/8/9 y Dell OpenManage Server Administrator (OMSA).
    /// Enterprise PEN: 674 (Dell Inc.)
    /// MIBs: DELL-RAC-MIB (10892.5) y standard Storage Management (10892.5.5).
    /// </summary>
    public class DellIdracProfile : IBmcVendorProfile
    {
        public string VendorName => "Dell";

        // --- Escalares iDRAC / OMSA ---
        // Global System Status: 1=other, 2=unknown, 3=ok, 4=nonCritical/warning, 5=critical, 6=nonRecoverable
        public const string OidGlobalSystemStatus = "1.3.6.1.4.1.674.10892.5.2.1.0";
        public const string OidOmsaSystemStatus = "1.3.6.1.4.1.674.10892.1.200.10.1.2.1";
        
        // System Power State: 1=other, 2=unknown, 3=off, 4=on
        public const string OidSystemPowerState = "1.3.6.1.4.1.674.10892.5.4.200.10.1.9.1";
        
        // Instantaneous Chassis Power (Watts o décimas de Watts)
        public const string OidInstantaneousPower = "1.3.6.1.4.1.674.10892.5.4.600.30.1.6.1";

        // Global Storage Status / Controller Rollup
        public const string OidGlobalStorageStatus = "1.3.6.1.4.1.674.10892.5.2.4.0";
        public const string OidVirtualDiskRollup = "1.3.6.1.4.1.674.10892.5.5.1.20.130.1.1.38.1";

        // Global Memory Status: 1=other, 2=unknown, 3=ok, 4=warning, 5=critical
        public const string OidGlobalMemoryStatus = "1.3.6.1.4.1.674.10892.5.2.3.0";
        public const string OidMemoryStatusAlt = "1.3.6.1.4.1.674.10892.5.4.1100.50.1.5.1";

        // System BIOS / Firmware Version
        public const string OidBiosVersion = "1.3.6.1.4.1.674.10892.5.1.1.8.0";

        // --- Tablas iDRAC ---
        // temperatureProbeTable: .6 = Reading (en décimas de °C, ej. 250 = 25.0 °C), .8 = LocationName, .5 = Status
        public string ThermalTableOid => "1.3.6.1.4.1.674.10892.5.4.700.20.1";

        // powerSupplyTable: .6 = Output Watts, .8 = LocationName, .5 = Status
        public string PsuTableOid => "1.3.6.1.4.1.674.10892.5.4.600.12.1";

        // coolingDeviceTable (Fans): .6 = Reading (RPM o %), .8 = LocationName, .5 = Status
        public string FanTableOid => "1.3.6.1.4.1.674.10892.5.4.700.12.1";

        // processorDeviceTable: .8 = DeviceName, .6 = Speed in MHz, .5 = Status
        public string CpuTableOid => "1.3.6.1.4.1.674.10892.5.4.1100.30.1";

        // physicalDiskTable: .4 = Name/Number, .24 = ComponentStatus, .27 = RollupStatus
        public string StorageTableOid => "1.3.6.1.4.1.674.10892.5.5.1.20.130.4.1";

        public bool Matches(string sysObjectId, string sysDescr)
        {
            if (!string.IsNullOrEmpty(sysObjectId) && sysObjectId.Contains("1.3.6.1.4.1.674."))
                return true;

            if (!string.IsNullOrEmpty(sysDescr))
            {
                var desc = sysDescr.ToUpperInvariant();
                if (desc.Contains("IDRAC") || desc.Contains("POWEREDGE") || desc.Contains("DELL"))
                    return true;
            }

            return false;
        }

        public IEnumerable<string> GetScalarOids()
        {
            return new[]
            {
                OidGlobalSystemStatus,
                OidOmsaSystemStatus,
                OidSystemPowerState,
                OidInstantaneousPower,
                OidGlobalStorageStatus,
                OidVirtualDiskRollup,
                OidGlobalMemoryStatus,
                OidMemoryStatusAlt,
                OidBiosVersion
            };
        }

        public void ParseScalars(Dictionary<string, string> scalarData, IloMetrics metrics)
        {
            if (scalarData == null || metrics == null) return;

            // Global System Status (Dell: 3=ok, 4=warning, 5/6=critical)
            if (scalarData.TryGetValue(OidGlobalSystemStatus, out string status) ||
                scalarData.TryGetValue(OidOmsaSystemStatus, out status))
            {
                metrics.SystemHealthRollup = MapDellCondition(status);
            }

            // Power State (Dell: 3=off, 4=on, o 2=on/ok en OMSA)
            if (scalarData.TryGetValue(OidSystemPowerState, out string pwrState))
            {
                if (pwrState == "4" || pwrState == "2" || pwrState.Equals("on", StringComparison.OrdinalIgnoreCase)) metrics.PowerState = "On";
                else if (pwrState == "3" || pwrState.Equals("off", StringComparison.OrdinalIgnoreCase)) metrics.PowerState = "Off";
                else metrics.PowerState = "Unknown";
            }

            // Power Watts
            if (scalarData.TryGetValue(OidInstantaneousPower, out string pwrWatts))
            {
                if (double.TryParse(pwrWatts, NumberStyles.Any, CultureInfo.InvariantCulture, out double watts))
                    metrics.PowerWatts = watts;
            }

            // Memory Health
            if (scalarData.TryGetValue(OidGlobalMemoryStatus, out string memStatus) ||
                scalarData.TryGetValue(OidMemoryStatusAlt, out memStatus))
            {
                metrics.DimmHealth = MapDellCondition(memStatus);
                metrics.DimmHealthValue = metrics.DimmHealth == "OK" ? 1.0 : (metrics.DimmHealth == "Warning" ? 0.5 : 0.0);
            }

            // Storage Health
            if (scalarData.TryGetValue(OidGlobalStorageStatus, out string storStatus) ||
                scalarData.TryGetValue(OidVirtualDiskRollup, out storStatus))
            {
                metrics.StorageHealth = MapDellCondition(storStatus);
                metrics.DriveHealth = metrics.StorageHealth == "OK" ? 1.0 : (metrics.StorageHealth == "Warning" ? 0.5 : 0.0);
            }

            // Firmware / BIOS Version
            if (scalarData.TryGetValue(OidBiosVersion, out string bios))
            {
                metrics.FirmwareVersion = bios.Trim();
            }
        }

        public void ParseThermalTable(Dictionary<string, string> data, IloMetrics metrics)
        {
            if (data == null || metrics == null) return;

            // Dell temperatureProbeTable:
            // .6 = temperatureProbeReading (en décimas de °C, e.g. 250 = 25.0 °C)
            // .8 = temperatureProbeLocationName (e.g. "System Board Inlet Temp", "CPU1 Temp")
            var names = new Dictionary<string, string>();
            var values = new Dictionary<string, double>();

            string valPrefix = "1.3.6.1.4.1.674.10892.5.4.700.20.1.6.";
            string descPrefix = "1.3.6.1.4.1.674.10892.5.4.700.20.1.8.";

            foreach (var kvp in data)
            {
                if (kvp.Key.StartsWith(descPrefix))
                {
                    string idx = kvp.Key.Substring(descPrefix.Length);
                    names[idx] = kvp.Value;
                }
                else if (kvp.Key.StartsWith(valPrefix))
                {
                    string idx = kvp.Key.Substring(valPrefix.Length);
                    if (double.TryParse(kvp.Value, NumberStyles.Any, CultureInfo.InvariantCulture, out double val))
                    {
                        // Dell suele reportar en décimas de grado Celsius si el valor es > 100 y razonable
                        double tempInC = val > 120 ? (val / 10.0) : val;
                        values[idx] = tempInC;
                    }
                }
            }

            double maxHdTemp = 0;
            foreach (var idx in values.Keys)
            {
                string sensorName = names.ContainsKey(idx) ? names[idx] : ("Sensor_" + idx);
                double temp = values[idx];

                if (sensorName.IndexOf("Inlet", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    sensorName.IndexOf("Ambient", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    metrics.InletTempC = temp;
                }
                else if (sensorName.IndexOf("CPU 1", StringComparison.OrdinalIgnoreCase) >= 0 ||
                         sensorName.IndexOf("CPU1", StringComparison.OrdinalIgnoreCase) >= 0 ||
                         sensorName.IndexOf("Proc 1", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    metrics.Cpu1TempC = temp;
                }
                else if (sensorName.IndexOf("CPU 2", StringComparison.OrdinalIgnoreCase) >= 0 ||
                         sensorName.IndexOf("CPU2", StringComparison.OrdinalIgnoreCase) >= 0 ||
                         sensorName.IndexOf("Proc 2", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    metrics.Cpu2TempC = temp;
                }
                else if (sensorName.IndexOf("Exhaust", StringComparison.OrdinalIgnoreCase) >= 0 ||
                         sensorName.IndexOf("Outlet", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    metrics.ExhaustTempC = temp;
                }
                else if (sensorName.IndexOf("HD", StringComparison.OrdinalIgnoreCase) >= 0 ||
                         sensorName.IndexOf("Disk", StringComparison.OrdinalIgnoreCase) >= 0 ||
                         sensorName.IndexOf("Drive", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    if (temp > maxHdTemp) maxHdTemp = temp;
                }
            }

            if (maxHdTemp > 0)
            {
                metrics.HdMaxTempC = maxHdTemp;
            }
        }

        public void ParsePsuTable(Dictionary<string, string> data, IloMetrics metrics)
        {
            if (data == null || metrics == null) return;

            // Dell powerSupplyTable:
            // .6 = powerSupplyOutputWatts
            // .8 = powerSupplyLocationName
            string pwrPrefix = "1.3.6.1.4.1.674.10892.5.4.600.12.1.6.";
            int psuIndex = 0;

            foreach (var kvp in data)
            {
                if (kvp.Key.StartsWith(pwrPrefix))
                {
                    if (double.TryParse(kvp.Value, NumberStyles.Any, CultureInfo.InvariantCulture, out double watts))
                    {
                        // Dell a veces reporta en décimas de Watts
                        double w = watts > 10000 ? (watts / 10.0) : watts;
                        if (psuIndex == 0) metrics.Psu1Watts = w;
                        else if (psuIndex == 1) metrics.Psu2Watts = w;
                        psuIndex++;
                    }
                }
            }
        }

        public void ParseFanTable(Dictionary<string, string> data, IloMetrics metrics)
        {
            if (data == null || metrics == null) return;

            // Dell coolingDeviceTable:
            // .6 = coolingDeviceReading (RPM o %)
            // .8 = coolingDeviceLocationName
            string valPrefix = "1.3.6.1.4.1.674.10892.5.4.700.12.1.6.";
            double totalSpeed = 0;
            int count = 0;

            foreach (var kvp in data)
            {
                if (kvp.Key.StartsWith(valPrefix))
                {
                    if (double.TryParse(kvp.Value, NumberStyles.Any, CultureInfo.InvariantCulture, out double spd))
                    {
                        // Si reporta en RPM (e.g. 5000 RPM), estimar porcentaje base 10000 RPM max, o si es <= 100 tomar como %
                        double pct = spd <= 100 ? spd : Math.Min(100.0, Math.Round((spd / 12000.0) * 100.0, 1));
                        totalSpeed += pct;
                        count++;
                    }
                }
            }

            if (count > 0)
            {
                metrics.FanAvgPct = Math.Round(totalSpeed / count, 2);
            }
        }

        public void ParseCpuTable(Dictionary<string, string> data, IloMetrics metrics)
        {
            if (data == null || metrics == null) return;

            // Dell processorDeviceTable:
            // .8 = processorDeviceManufacturerName / DeviceName
            // .6 = processorDeviceCurrentSpeed (MHz)
            var names = new Dictionary<string, string>();
            var speeds = new Dictionary<string, double>();

            string namePrefix = "1.3.6.1.4.1.674.10892.5.4.1100.30.1.8.";
            string speedPrefix = "1.3.6.1.4.1.674.10892.5.4.1100.30.1.6.";

            foreach (var kvp in data)
            {
                if (kvp.Key.StartsWith(namePrefix))
                {
                    string idx = kvp.Key.Substring(namePrefix.Length);
                    names[idx] = kvp.Value;
                }
                else if (kvp.Key.StartsWith(speedPrefix))
                {
                    string idx = kvp.Key.Substring(speedPrefix.Length);
                    if (double.TryParse(kvp.Value, NumberStyles.Any, CultureInfo.InvariantCulture, out double spd))
                    {
                        speeds[idx] = spd;
                    }
                }
            }

            double totalSpeed = 0;
            int count = 0;

            foreach (var idx in names.Keys)
            {
                string cpuName = names[idx];
                double cpuSpeed = speeds.ContainsKey(idx) ? speeds[idx] : 0;
                metrics.Processors.Add(cpuName + (cpuSpeed > 0 ? $" @ {cpuSpeed} MHz" : ""));

                if (cpuSpeed > 0)
                {
                    totalSpeed += cpuSpeed;
                    count++;
                }
            }

            if (count > 0)
            {
                metrics.CpuAvgFreqMhz = totalSpeed / count;
            }
        }

        public void ParseStorageTable(Dictionary<string, string> data, IloMetrics metrics)
        {
            if (data == null || metrics == null) return;

            // Dell physicalDiskTable:
            // .24 = physicalDiskComponentStatus (3=ok, 4=nonCritical/warning, 5=critical)
            string statusPrefix = "1.3.6.1.4.1.674.10892.5.5.1.20.130.4.1.24.";
            bool hasDegraded = false;
            int diskCount = 0;

            foreach (var kvp in data)
            {
                if (kvp.Key.StartsWith(statusPrefix))
                {
                    diskCount++;
                    string status = kvp.Value?.Trim();
                    if (status == "4" || status == "5" || status == "6")
                    {
                        hasDegraded = true;
                    }
                }
            }

            if (diskCount > 0)
            {
                if (hasDegraded)
                {
                    metrics.StorageHealth = "Degraded";
                    metrics.DriveHealth = 0.5;
                }
                else if (metrics.StorageHealth == "Unknown" || string.IsNullOrEmpty(metrics.StorageHealth))
                {
                    metrics.StorageHealth = "OK";
                    metrics.DriveHealth = 1.0;
                }
            }
        }

        private static string MapDellCondition(string conditionCode)
        {
            switch (conditionCode?.Trim())
            {
                case "2": // Normal / OK en varias MIBs Dell OMSA
                case "3": return "OK";
                case "4": return "Warning";
                case "5":
                case "6": return "Critical";
                default: return "Unknown";
            }
        }
    }
}
