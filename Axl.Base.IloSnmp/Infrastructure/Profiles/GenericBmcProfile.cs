using System;
using System.Collections.Generic;
using System.Globalization;
using Axl.Base.Models;

namespace Axl.Base.IloSnmp.Infrastructure.Profiles
{
    /// <summary>
    /// Perfil genérico y universal de contingencia (MIB-II RFC 1213 y Host Resources MIB RFC 2790).
    /// Se activa cuando el dispositivo no es reconocido o es un fabricante alternativo (Supermicro, Huawei, Cisco UCS, etc.).
    /// </summary>
    public class GenericBmcProfile : IBmcVendorProfile
    {
        public string VendorName => "Generic/Other";

        // MIB-II y Host Resources MIB
        public const string OidSysDescr = "1.3.6.1.2.1.1.1.0";
        public const string OidSysObjectId = "1.3.6.1.2.1.1.2.0";
        public const string OidSysUpTime = "1.3.6.1.2.1.1.3.0";
        public const string OidSysName = "1.3.6.1.2.1.1.5.0";

        // Tablas
        public string ThermalTableOid => null;
        public string PsuTableOid => null;
        public string FanTableOid => null;
        public string CpuTableOid => "1.3.6.1.2.1.25.3.3.1"; // hrProcessorTable (.2 = hrProcessorLoad)
        public string StorageTableOid => "1.3.6.1.2.1.25.2.3.1"; // hrStorageTable

        public bool Matches(string sysObjectId, string sysDescr) => true; // Fallback universal

        public IEnumerable<string> GetScalarOids()
        {
            return new[]
            {
                OidSysDescr,
                OidSysObjectId,
                OidSysName
            };
        }

        public void ParseScalars(Dictionary<string, string> scalarData, IloMetrics metrics)
        {
            if (scalarData == null || metrics == null) return;

            if (scalarData.TryGetValue(OidSysDescr, out string desc))
            {
                metrics.FirmwareVersion = desc.Trim();
            }
        }

        public void ParseThermalTable(Dictionary<string, string> data, IloMetrics metrics) { }
        public void ParsePsuTable(Dictionary<string, string> data, IloMetrics metrics) { }
        public void ParseFanTable(Dictionary<string, string> data, IloMetrics metrics) { }

        public void ParseCpuTable(Dictionary<string, string> data, IloMetrics metrics)
        {
            if (data == null || metrics == null) return;

            // hrProcessorLoad: .2
            string loadPrefix = "1.3.6.1.2.1.25.3.3.1.2.";
            double totalLoad = 0;
            int count = 0;

            foreach (var kvp in data)
            {
                if (kvp.Key.StartsWith(loadPrefix))
                {
                    if (double.TryParse(kvp.Value, NumberStyles.Any, CultureInfo.InvariantCulture, out double load))
                    {
                        totalLoad += load;
                        count++;
                    }
                }
            }

            if (count > 0)
            {
                metrics.CpuUtilPct = Math.Round(totalLoad / count, 1);
            }
        }

        public void ParseStorageTable(Dictionary<string, string> data, IloMetrics metrics) { }
    }
}
