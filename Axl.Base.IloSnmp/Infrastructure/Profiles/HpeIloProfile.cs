using System;
using System.Collections.Generic;
using System.Globalization;
using Axl.Base.Models;

namespace Axl.Base.IloSnmp.Infrastructure.Profiles
{
    /// <summary>
    /// Perfil de recolección para HPE ProLiant / Apollo / Synergy con iLO (CPQHLTH-MIB, CPQSINFO-MIB, CPQIDA-MIB).
    /// Enterprise PEN: 232 (Compaq / HP)
    /// </summary>
    public class HpeIloProfile : IBmcVendorProfile
    {
        public string VendorName => "HPE";

        public const string OidSysStatus = "1.3.6.1.4.1.232.6.1.3.0";
        public const string OidPowerWatts = "1.3.6.1.4.1.232.9.2.2.1.0";
        public const string OidPowerWattsAlt = "1.3.6.1.4.1.232.9.2.5.1.0";
        public const string OidPowerState = "1.3.6.1.4.1.232.9.2.2.3.0";
        public const string OidDimmHealth = "1.3.6.1.4.1.232.6.2.14.4.0";
        public const string OidDriveHealth = "1.3.6.1.4.1.232.3.1.3.0";
        public const string OidRomFirmware = "1.3.6.1.4.1.232.1.2.2.4.0";
        public const string OidIloFirmwareVersion = "1.3.6.1.4.1.232.9.2.2.2.0"; // iLO Firmware e.g. "2.41"
        public const string OidSystemRomVersion = "1.3.6.1.4.1.232.1.2.6.1.0";   // System ROM BIOS e.g. "U30 v2.42"
        public const string OidServerModel = "1.3.6.1.4.1.232.2.2.4.2.0";        // Server Model e.g. "ProLiant DL380 Gen10"

        public string ThermalTableOid => "1.3.6.1.4.1.232.6.2.6.8.1";
        public string PsuTableOid => "1.3.6.1.4.1.232.6.2.9.3.1";
        public string FanTableOid => "1.3.6.1.4.1.232.6.2.6.7.1";
        public string CpuTableOid => "1.3.6.1.4.1.232.1.2.2.1.1";
        public string StorageTableOid => "1.3.6.1.4.1.232.3.2.5.1.1"; // cpqDaPhyDrvTable (.2=Model, .6=Status, .37=Capacity)

        public bool Matches(string sysObjectId, string sysDescr)
        {
            if (!string.IsNullOrEmpty(sysObjectId) && sysObjectId.Contains("1.3.6.1.4.1.232."))
                return true;

            if (!string.IsNullOrEmpty(sysDescr))
            {
                var desc = sysDescr.ToUpperInvariant();
                if (desc.Contains("ILO") || desc.Contains("PROLIANT") || desc.Contains("HEWLETT-PACKARD") || desc.Contains("HPE"))
                    return true;
            }

            return false;
        }

        public IEnumerable<string> GetScalarOids()
        {
            return new[]
            {
                OidSysStatus,
                OidPowerWatts,
                OidPowerWattsAlt,
                OidPowerState,
                OidDimmHealth,
                OidDriveHealth,
                OidRomFirmware,
                OidIloFirmwareVersion,
                OidSystemRomVersion,
                OidServerModel
            };
        }

        public void ParseScalars(Dictionary<string, string> scalarData, IloMetrics metrics)
        {
            if (scalarData == null || metrics == null) return;

            // System Health Rollup (1=other, 2=ok, 3=degraded, 4=failed)
            if (scalarData.TryGetValue(OidSysStatus, out string statusVal))
            {
                metrics.SystemHealthRollup = MapHpeCondition(statusVal);
            }

            // Power Watts
            if (scalarData.TryGetValue(OidPowerWatts, out string pwr) || scalarData.TryGetValue(OidPowerWattsAlt, out pwr))
            {
                if (double.TryParse(pwr, NumberStyles.Any, CultureInfo.InvariantCulture, out double watts))
                    metrics.PowerWatts = watts;
            }

            // Power State (1=other, 2=on, 3=off, 4=bouncing)
            if (scalarData.TryGetValue(OidPowerState, out string pState))
            {
                if (pState == "2" || pState.Equals("on", StringComparison.OrdinalIgnoreCase)) metrics.PowerState = "On";
                else if (pState == "3" || pState.Equals("off", StringComparison.OrdinalIgnoreCase)) metrics.PowerState = "Off";
                else if (pState == "1") metrics.PowerState = "On"; // cpqHeSysPowerState 1=ok/on en Gen10
                else metrics.PowerState = "Unknown";
            }

            // Server Model
            if (scalarData.TryGetValue(OidServerModel, out string model) && !string.IsNullOrWhiteSpace(model))
            {
                metrics.RawDetails["ServerModel"] = model.Trim();
            }

            // DIMM Health
            if (scalarData.TryGetValue(OidDimmHealth, out string dimm))
            {
                metrics.DimmHealth = MapHpeCondition(dimm);
                metrics.DimmHealthValue = metrics.DimmHealth == "OK" ? 1.0 : (metrics.DimmHealth == "Warning" ? 0.5 : 0.0);
            }

            // Drive Health
            if (scalarData.TryGetValue(OidDriveHealth, out string drv))
            {
                metrics.StorageHealth = MapHpeCondition(drv);
                metrics.DriveHealth = metrics.StorageHealth == "OK" ? 1.0 : (metrics.StorageHealth == "Warning" ? 0.5 : 0.0);
            }

            // Firmware Version (Fallback en cadena: iLO Firmware -> System ROM BIOS -> RomFirmware)
            if (scalarData.TryGetValue(OidIloFirmwareVersion, out string iloVer) && !string.IsNullOrWhiteSpace(iloVer))
            {
                metrics.FirmwareVersion = iloVer.Trim();
            }
            else if (scalarData.TryGetValue(OidSystemRomVersion, out string romVer) && !string.IsNullOrWhiteSpace(romVer))
            {
                metrics.FirmwareVersion = romVer.Trim();
            }
            else if (scalarData.TryGetValue(OidRomFirmware, out string rom) && rom.Trim().Length > 2)
            {
                metrics.FirmwareVersion = rom.Trim();
            }
        }

        public void ParseThermalTable(Dictionary<string, string> data, IloMetrics metrics)
        {
            if (data == null || metrics == null) return;

            // OID .3 = cpqHeThermalTempLocation (String o INTEGER Enum)
            // En iLO 5 / Gen10: 11 = System/Ambient/Inlet, 6 = CPU, 7 = Memory, 3 = Storage, 5 = I/O
            // OID .4 = cpqHeThermalTempCelsius (Integer)
            var names = new Dictionary<string, string>();
            var values = new Dictionary<string, double>();

            string descPrefix = "1.3.6.1.4.1.232.6.2.6.8.1.3.";
            string valPrefix = "1.3.6.1.4.1.232.6.2.6.8.1.4.";

            foreach (var kvp in data)
            {
                if (kvp.Key.StartsWith(descPrefix))
                {
                    string index = kvp.Key.Substring(descPrefix.Length);
                    names[index] = kvp.Value;
                }
                else if (kvp.Key.StartsWith(valPrefix))
                {
                    string index = kvp.Key.Substring(valPrefix.Length);
                    if (double.TryParse(kvp.Value, NumberStyles.Any, CultureInfo.InvariantCulture, out double tVal))
                    {
                        values[index] = tVal;
                    }
                }
            }

            double maxHdTemp = 0;
            int cpuCounter = 0;

            foreach (var idx in values.Keys)
            {
                string rawLoc = names.ContainsKey(idx) ? names[idx] : ("Sensor_" + idx);
                double temp = values[idx];
                if (temp <= 0 || temp > 150) continue; // Descartar lecturas no inicializadas

                bool isInlet = rawLoc.IndexOf("Inlet", StringComparison.OrdinalIgnoreCase) >= 0 ||
                               rawLoc.IndexOf("Ambient", StringComparison.OrdinalIgnoreCase) >= 0 ||
                               rawLoc == "11";

                bool isCpu = rawLoc.IndexOf("CPU", StringComparison.OrdinalIgnoreCase) >= 0 ||
                             rawLoc.IndexOf("Proc", StringComparison.OrdinalIgnoreCase) >= 0 ||
                             rawLoc == "6";

                bool isExhaust = rawLoc.IndexOf("Exhaust", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                rawLoc.IndexOf("Outlet", StringComparison.OrdinalIgnoreCase) >= 0;

                bool isDrive = rawLoc.IndexOf("HD Max", StringComparison.OrdinalIgnoreCase) >= 0 ||
                              rawLoc.IndexOf("Drive", StringComparison.OrdinalIgnoreCase) >= 0 ||
                              rawLoc == "3";

                if (isInlet)
                {
                    if (!metrics.InletTempC.HasValue || metrics.InletTempC == 0)
                        metrics.InletTempC = temp;
                }
                else if (isCpu)
                {
                    cpuCounter++;
                    if (cpuCounter == 1 && (!metrics.Cpu1TempC.HasValue || metrics.Cpu1TempC == 0))
                    {
                        metrics.Cpu1TempC = temp;
                    }
                    else if (cpuCounter == 2 && (!metrics.Cpu2TempC.HasValue || metrics.Cpu2TempC == 0))
                    {
                        metrics.Cpu2TempC = temp;
                    }
                }
                else if (isExhaust)
                {
                    metrics.ExhaustTempC = temp;
                }
                else if (isDrive)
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

            // En HPE iLO:
            // OID .6 = cpqHeFltTolPwrSupplyCurPwr (Watts reales de la PSU)
            // OID .8 = cpqHeFltTolPwrSupplyMaxPwr (Watts máximos nominales)
            // OID .5 = cpqHeFltTolPwrSupplyStatus (Estado de la PSU)
            string pwrCurPrefix = "1.3.6.1.4.1.232.6.2.9.3.1.6.";
            string pwrAltPrefix = "1.3.6.1.4.1.232.6.2.9.3.1.5.";
            int psuIndex = 0;
            double totalWatts = 0;

            var psuPowers = new Dictionary<string, double>();

            foreach (var kvp in data)
            {
                if (kvp.Key.StartsWith(pwrCurPrefix))
                {
                    string index = kvp.Key.Substring(pwrCurPrefix.Length);
                    if (double.TryParse(kvp.Value, NumberStyles.Any, CultureInfo.InvariantCulture, out double watts))
                    {
                        psuPowers[index] = watts;
                    }
                }
            }

            // Si .6 no devolvió valores, intentar fallback con .5
            if (psuPowers.Count == 0)
            {
                foreach (var kvp in data)
                {
                    if (kvp.Key.StartsWith(pwrAltPrefix))
                    {
                        string index = kvp.Key.Substring(pwrAltPrefix.Length);
                        if (double.TryParse(kvp.Value, NumberStyles.Any, CultureInfo.InvariantCulture, out double watts) && watts > 5)
                        {
                            psuPowers[index] = watts;
                        }
                    }
                }
            }

            foreach (var idx in psuPowers.Keys)
            {
                double watts = psuPowers[idx];
                totalWatts += watts;
                if (psuIndex == 0) metrics.Psu1Watts = watts;
                else if (psuIndex == 1) metrics.Psu2Watts = watts;
                psuIndex++;
            }

            if (totalWatts > 0 && (!metrics.PowerWatts.HasValue || metrics.PowerWatts == 0))
            {
                metrics.PowerWatts = totalWatts;
            }
        }

        public void ParseFanTable(Dictionary<string, string> data, IloMetrics metrics)
        {
            if (data == null || metrics == null) return;

            // OID .4 = cpqHeFltTolFanSpeed (Percentage)
            string speedPrefix = "1.3.6.1.4.1.232.6.2.6.7.1.4.";
            double totalSpeed = 0;
            int count = 0;

            foreach (var kvp in data)
            {
                if (kvp.Key.StartsWith(speedPrefix))
                {
                    if (double.TryParse(kvp.Value, NumberStyles.Any, CultureInfo.InvariantCulture, out double spd))
                    {
                        totalSpeed += spd;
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

            // En cpqSiCpuTable:
            // OID .3 = cpqSiCpuName (Texto del procesador: e.g. "Intel(R) Xeon(R) Silver 4110 CPU @ 2.10GHz")
            // OID .2 = cpqSiCpuSlot (Número de slot, entero)
            // OID .4 = cpqSiCpuSpeed (MHz, entero)
            var names = new Dictionary<string, string>();
            var speeds = new Dictionary<string, double>();

            // Detectar si la tabla tiene nombres en .3 (Gen10) o en .2 (Gen8/9 / MIB estándar)
            // En Gen10: .3 = "Intel Xeon...", .4 = 2100 (MHz)
            // En Gen8/9: .2 = "Intel Xeon...", .3 = 2800 (MHz)
            bool hasNamesInCol3 = false;
            foreach (var kvp in data)
            {
                if (kvp.Key.StartsWith("1.3.6.1.4.1.232.1.2.2.1.1.3.") &&
                    !double.TryParse(kvp.Value, NumberStyles.Any, CultureInfo.InvariantCulture, out _) &&
                    kvp.Value.Trim().Length > 3)
                {
                    hasNamesInCol3 = true;
                    break;
                }
            }

            string namePrefix = hasNamesInCol3 ? "1.3.6.1.4.1.232.1.2.2.1.1.3." : "1.3.6.1.4.1.232.1.2.2.1.1.2.";
            string speedPrefix = hasNamesInCol3 ? "1.3.6.1.4.1.232.1.2.2.1.1.4." : "1.3.6.1.4.1.232.1.2.2.1.1.3.";

            foreach (var kvp in data)
            {
                if (kvp.Key.StartsWith(namePrefix))
                {
                    string idx = kvp.Key.Substring(namePrefix.Length);
                    if (!string.IsNullOrWhiteSpace(kvp.Value) && kvp.Value.Length > 2)
                    {
                        names[idx] = kvp.Value.Trim();
                    }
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

            // cpqDaPhyDrvTable (.2 = Model/Serial, .6 = Status: 2=ok, 3=failed, 4=predictiveFailure)
            string statusPrefix = "1.3.6.1.4.1.232.3.2.5.1.1.6.";
            bool hasDegraded = false;
            int diskCount = 0;

            foreach (var kvp in data)
            {
                if (kvp.Key.StartsWith(statusPrefix))
                {
                    diskCount++;
                    string status = kvp.Value?.Trim();
                    if (status == "3" || status == "4")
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

        private static string MapHpeCondition(string conditionCode)
        {
            switch (conditionCode?.Trim())
            {
                case "2": return "OK";
                case "3": return "Warning";
                case "4": return "Critical";
                default: return "Unknown";
            }
        }
    }
}
