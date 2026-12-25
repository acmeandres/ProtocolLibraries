using System;
using System.Collections.Generic;
using System.Globalization;
using Axl.Base.Models;

namespace Axl.Base.IloSnmp.Infrastructure.Profiles
{
    /// <summary>
    /// Perfil de recolección para servidores Lenovo ThinkSystem / System x con XClarity Controller (XCC / IMM).
    /// Enterprise PEN: 19046 (Lenovo) / 2 (IBM - legado IMM).
    /// </summary>
    public class LenovoXccProfile : IBmcVendorProfile
    {
        public string VendorName => "Lenovo";

        // Lenovo / IBM MIBs
        // sysHealth: 1.3.6.1.4.1.19046.11.1.1.1.1.0 o 1.3.6.1.4.1.2.6.159.1.1.1.0 (IMM)
        public const string OidLenovoHealth = "1.3.6.1.4.1.19046.11.1.1.1.1.0";
        public const string OidImmHealth = "1.3.6.1.4.1.2.6.159.1.1.1.0";
        public const string OidImmPowerWatts = "1.3.6.1.4.1.2.6.159.1.1.80.0";
        public const string OidImmRomVersion = "1.3.6.1.4.1.2.6.159.1.1.30.0";

        // Tablas
        public string ThermalTableOid => "1.3.6.1.4.1.2.6.159.1.1.60.1";  // immTemperatureTable
        public string PsuTableOid => "1.3.6.1.4.1.2.6.159.1.1.80.1";      // immPowerSupplyTable
        public string FanTableOid => "1.3.6.1.4.1.2.6.159.1.1.50.1";      // immFanTable
        public string CpuTableOid => null;
        public string StorageTableOid => null;

        public bool Matches(string sysObjectId, string sysDescr)
        {
            if (!string.IsNullOrEmpty(sysObjectId))
            {
                if (sysObjectId.Contains("1.3.6.1.4.1.19046.") || sysObjectId.Contains("1.3.6.1.4.1.2.6.159."))
                    return true;
            }

            if (!string.IsNullOrEmpty(sysDescr))
            {
                var desc = sysDescr.ToUpperInvariant();
                if (desc.Contains("LENOVO") || desc.Contains("THINKSYSTEM") || desc.Contains("XCLARITY") || desc.Contains("IMM2"))
                    return true;
            }

            return false;
        }

        public IEnumerable<string> GetScalarOids()
        {
            return new[]
            {
                OidLenovoHealth,
                OidImmHealth,
                OidImmPowerWatts,
                OidImmRomVersion
            };
        }

        public void ParseScalars(Dictionary<string, string> scalarData, IloMetrics metrics)
        {
            if (scalarData == null || metrics == null) return;

            if (scalarData.TryGetValue(OidLenovoHealth, out string h) || scalarData.TryGetValue(OidImmHealth, out h))
            {
                // Lenovo/IBM: 0/1=normal, 2=warning, 3=critical
                switch (h.Trim())
                {
                    case "0":
                    case "1":
                    case "255":
                        metrics.SystemHealthRollup = "OK";
                        break;
                    case "2":
                        metrics.SystemHealthRollup = "Warning";
                        break;
                    case "3":
                        metrics.SystemHealthRollup = "Critical";
                        break;
                    default:
                        metrics.SystemHealthRollup = "Unknown";
                        break;
                }
            }

            if (scalarData.TryGetValue(OidImmPowerWatts, out string pwr))
            {
                if (double.TryParse(pwr, NumberStyles.Any, CultureInfo.InvariantCulture, out double watts))
                    metrics.PowerWatts = watts;
            }

            if (scalarData.TryGetValue(OidImmRomVersion, out string rom))
            {
                metrics.FirmwareVersion = rom.Trim();
            }
        }

        public void ParseThermalTable(Dictionary<string, string> data, IloMetrics metrics)
        {
            if (data == null || metrics == null) return;

            // immTemperatureTable: .2=immTemperatureDescr, .3=immTemperatureReading
            string descPrefix = "1.3.6.1.4.1.2.6.159.1.1.60.1.2.";
            string readingPrefix = "1.3.6.1.4.1.2.6.159.1.1.60.1.3.";

            var names = new Dictionary<string, string>();
            var values = new Dictionary<string, double>();

            foreach (var kvp in data)
            {
                if (kvp.Key.StartsWith(descPrefix))
                {
                    names[kvp.Key.Substring(descPrefix.Length)] = kvp.Value;
                }
                else if (kvp.Key.StartsWith(readingPrefix))
                {
                    if (double.TryParse(kvp.Value, NumberStyles.Any, CultureInfo.InvariantCulture, out double val))
                    {
                        values[kvp.Key.Substring(readingPrefix.Length)] = val;
                    }
                }
            }

            foreach (var idx in values.Keys)
            {
                string name = names.ContainsKey(idx) ? names[idx] : "";
                double temp = values[idx];

                if (name.IndexOf("Ambient", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    name.IndexOf("Inlet", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    metrics.InletTempC = temp;
                }
                else if (name.IndexOf("CPU 1", StringComparison.OrdinalIgnoreCase) >= 0 ||
                         name.IndexOf("CPU1", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    metrics.Cpu1TempC = temp;
                }
                else if (name.IndexOf("CPU 2", StringComparison.OrdinalIgnoreCase) >= 0 ||
                         name.IndexOf("CPU2", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    metrics.Cpu2TempC = temp;
                }
                else if (name.IndexOf("Exhaust", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    metrics.ExhaustTempC = temp;
                }
            }
        }

        public void ParsePsuTable(Dictionary<string, string> data, IloMetrics metrics)
        {
            // Lenovo IMM2/XCC power readings
        }

        public void ParseFanTable(Dictionary<string, string> data, IloMetrics metrics)
        {
            if (data == null || metrics == null) return;

            // immFanTable: .3=immFanSpeed (RPM o %)
            string speedPrefix = "1.3.6.1.4.1.2.6.159.1.1.50.1.3.";
            double total = 0;
            int count = 0;

            foreach (var kvp in data)
            {
                if (kvp.Key.StartsWith(speedPrefix))
                {
                    if (double.TryParse(kvp.Value, NumberStyles.Any, CultureInfo.InvariantCulture, out double spd))
                    {
                        double pct = spd <= 100 ? spd : Math.Min(100.0, Math.Round((spd / 12000.0) * 100.0, 1));
                        total += pct;
                        count++;
                    }
                }
            }

            if (count > 0)
            {
                metrics.FanAvgPct = Math.Round(total / count, 2);
            }
        }

        public void ParseCpuTable(Dictionary<string, string> data, IloMetrics metrics) { }

        public void ParseStorageTable(Dictionary<string, string> data, IloMetrics metrics) { }
    }
}
