using System;
using System.Collections.Generic;
using System.Globalization;
using Axl.Base.Interfaces;
using Axl.Base.IloSnmp.Infrastructure.Profiles;
using Axl.Base.Models;
using Axl.Base.Snmp.Services;

namespace Axl.Base.IloSnmp.Infrastructure.Adapters
{
    /// <summary>
    /// Adaptador de infraestructura para monitoreo de BMCs (HPE iLO, Dell iDRAC, Lenovo XCC, etc.) mediante SNMPv3 / v2c / v1.
    /// Implementa el puerto unificado IIloService con resolución dinámica de perfiles por fabricante.
    /// </summary>
    public class IloSnmpAdapter : IIloService
    {
        private readonly ISnmpService _snmpService;
        private readonly BmcProfileRegistry _profileRegistry;

        // OIDs MIB-II Universales para descubrimiento inicial (RFC 1213)
        public const string OidSysDescr = "1.3.6.1.2.1.1.1.0";
        public const string OidSysObjectId = "1.3.6.1.2.1.1.2.0";
        public const string OidSysUpTime = "1.3.6.1.2.1.1.3.0";
        public const string OidSysName = "1.3.6.1.2.1.1.5.0";

        // Tabla Universal de Interfaces de Red (ifEntry)
        public const string TableIf = "1.3.6.1.2.1.2.2.1";

        public IloSnmpAdapter(ISnmpService snmpService = null, BmcProfileRegistry profileRegistry = null)
        {
            _snmpService = snmpService ?? new SnmpService();
            _profileRegistry = profileRegistry ?? new BmcProfileRegistry();
        }

        public IloMetrics GetMetrics(string ip, string username, string password)
        {
            return GetMetrics(ip, ip, 161, 3, username, password, password, "", "SHA1", "DES", 1000);
        }

        public IloMetrics GetMetrics(
            string deviceId,
            string ip,
            int port = 161,
            int version = 3,
            string user = "",
            string password = "",
            string privacy = "",
            string comm = "",
            string authProto = "SHA1",
            string privProto = "DES",
            int timeoutMs = 1000)
        {
            var metrics = new IloMetrics
            {
                ServerIp = ip,
                Timestamp = DateTime.UtcNow
            };

            // 1. DESCUBRIMIENTO Y RECONOCIMIENTO DE VENDOR (SNMP GET Inicial)
            // Se consultan los escalares base universales y los escalares de los perfiles conocidos
            var scalarOids = new HashSet<string>
            {
                OidSysDescr,
                OidSysObjectId,
                OidSysName,
                OidSysUpTime
            };

            foreach (var profile in _profileRegistry.GetAllProfiles())
            {
                foreach (var oid in profile.GetScalarOids())
                {
                    scalarOids.Add(oid);
                }
            }

            string getErr;
            var scalarResults = _snmpService.Get(
                deviceId, ip, port, version, new List<string>(scalarOids),
                out getErr, comm, user, password, privacy,
                timeoutMs, false, authProto, privProto);

            string sysObjectId = string.Empty;
            string sysDescr = string.Empty;
            string sysName = string.Empty;

            if (scalarResults != null && scalarResults.Count > 0)
            {
                scalarResults.TryGetValue(OidSysObjectId, out sysObjectId);
                scalarResults.TryGetValue(OidSysDescr, out sysDescr);
                scalarResults.TryGetValue(OidSysName, out sysName);

                metrics.RawDetails["SysObjectId"] = sysObjectId ?? string.Empty;
                metrics.RawDetails["SysDescr"] = sysDescr ?? string.Empty;
                if (!string.IsNullOrEmpty(sysName)) metrics.RawDetails["SysName"] = sysName;
            }
            else if (!string.IsNullOrEmpty(getErr))
            {
                metrics.RawDetails["Error_GetScalars"] = getErr;
            }

            // 2. RESOLVER EL PERFIL ADECUADO PARA EL FABRICANTE
            var selectedProfile = _profileRegistry.ResolveProfile(sysObjectId, sysDescr);
            metrics.RawDetails["Vendor"] = selectedProfile.VendorName;

            // Parsear escalares con el perfil activo
            if (scalarResults != null && scalarResults.Count > 0)
            {
                selectedProfile.ParseScalars(scalarResults, metrics);

                // Fallback secundario: si el perfil primario no encontró ciertos escalares críticos,
                // intentar parsear con el resto de perfiles
                if (metrics.SystemHealthRollup == "OK" && metrics.PowerWatts == null)
                {
                    foreach (var fallbackProf in _profileRegistry.GetAllProfiles())
                    {
                        if (fallbackProf != selectedProfile)
                        {
                            fallbackProf.ParseScalars(scalarResults, metrics);
                        }
                    }
                }
            }

            // 3. WALK TEMPERATURAS (Según perfil seleccionado, con fallback automático si viene vacío)
            WalkThermal(deviceId, ip, port, version, comm, user, password, privacy, authProto, privProto, timeoutMs, selectedProfile, metrics);

            // 4. WALK FUENTES DE PODER (PSU)
            WalkPsu(deviceId, ip, port, version, comm, user, password, privacy, authProto, privProto, timeoutMs, selectedProfile, metrics);

            // 5. WALK VENTILADORES (Fans)
            WalkFans(deviceId, ip, port, version, comm, user, password, privacy, authProto, privProto, timeoutMs, selectedProfile, metrics);

            // 6. WALK PROCESADORES (CPU)
            WalkCpu(deviceId, ip, port, version, comm, user, password, privacy, authProto, privProto, timeoutMs, selectedProfile, metrics);

            // 7. WALK DISCOS / ALMACENAMIENTO (Storage)
            WalkStorage(deviceId, ip, port, version, comm, user, password, privacy, authProto, privProto, timeoutMs, selectedProfile, metrics);

            // 8. WALK INTERFACES DE RED (MIB-II Universal ifEntry)
            WalkNetworkInterfaces(deviceId, ip, port, version, comm, user, password, privacy, authProto, privProto, timeoutMs, metrics);

            return metrics;
        }

        #region Rutinas de Walk por Perfil

        private void WalkThermal(
            string deviceId, string ip, int port, int version, string comm, string user, string password, string privacy,
            string authProto, string privProto, int timeoutMs, IBmcVendorProfile profile, IloMetrics metrics)
        {
            if (!string.IsNullOrEmpty(profile.ThermalTableOid))
            {
                string walkErr;
                var results = _snmpService.Walk(
                    deviceId, ip, port, version, profile.ThermalTableOid,
                    out walkErr, comm, user, password, privacy,
                    timeoutMs, false, authProto, privProto);

                if (results != null && results.Count > 0)
                {
                    profile.ParseThermalTable(results, metrics);
                    return;
                }
            }

            // Fallback: Si no trajo datos y no era genérico, intentar los otros perfiles disponibles
            foreach (var altProfile in _profileRegistry.GetAllProfiles())
            {
                if (altProfile != profile && !string.IsNullOrEmpty(altProfile.ThermalTableOid))
                {
                    string walkErr;
                    var results = _snmpService.Walk(
                        deviceId, ip, port, version, altProfile.ThermalTableOid,
                        out walkErr, comm, user, password, privacy,
                        timeoutMs, false, authProto, privProto);

                    if (results != null && results.Count > 0)
                    {
                        altProfile.ParseThermalTable(results, metrics);
                        break;
                    }
                }
            }
        }

        private void WalkPsu(
            string deviceId, string ip, int port, int version, string comm, string user, string password, string privacy,
            string authProto, string privProto, int timeoutMs, IBmcVendorProfile profile, IloMetrics metrics)
        {
            if (!string.IsNullOrEmpty(profile.PsuTableOid))
            {
                string walkErr;
                var results = _snmpService.Walk(
                    deviceId, ip, port, version, profile.PsuTableOid,
                    out walkErr, comm, user, password, privacy,
                    timeoutMs, false, authProto, privProto);

                if (results != null && results.Count > 0)
                {
                    profile.ParsePsuTable(results, metrics);
                    return;
                }
            }

            // Fallback secundario
            foreach (var altProfile in _profileRegistry.GetAllProfiles())
            {
                if (altProfile != profile && !string.IsNullOrEmpty(altProfile.PsuTableOid))
                {
                    string walkErr;
                    var results = _snmpService.Walk(
                        deviceId, ip, port, version, altProfile.PsuTableOid,
                        out walkErr, comm, user, password, privacy,
                        timeoutMs, false, authProto, privProto);

                    if (results != null && results.Count > 0)
                    {
                        altProfile.ParsePsuTable(results, metrics);
                        break;
                    }
                }
            }
        }

        private void WalkFans(
            string deviceId, string ip, int port, int version, string comm, string user, string password, string privacy,
            string authProto, string privProto, int timeoutMs, IBmcVendorProfile profile, IloMetrics metrics)
        {
            if (!string.IsNullOrEmpty(profile.FanTableOid))
            {
                string walkErr;
                var results = _snmpService.Walk(
                    deviceId, ip, port, version, profile.FanTableOid,
                    out walkErr, comm, user, password, privacy,
                    timeoutMs, false, authProto, privProto);

                if (results != null && results.Count > 0)
                {
                    profile.ParseFanTable(results, metrics);
                    return;
                }
            }

            // Fallback secundario
            foreach (var altProfile in _profileRegistry.GetAllProfiles())
            {
                if (altProfile != profile && !string.IsNullOrEmpty(altProfile.FanTableOid))
                {
                    string walkErr;
                    var results = _snmpService.Walk(
                        deviceId, ip, port, version, altProfile.FanTableOid,
                        out walkErr, comm, user, password, privacy,
                        timeoutMs, false, authProto, privProto);

                    if (results != null && results.Count > 0)
                    {
                        altProfile.ParseFanTable(results, metrics);
                        break;
                    }
                }
            }
        }

        private void WalkCpu(
            string deviceId, string ip, int port, int version, string comm, string user, string password, string privacy,
            string authProto, string privProto, int timeoutMs, IBmcVendorProfile profile, IloMetrics metrics)
        {
            if (!string.IsNullOrEmpty(profile.CpuTableOid))
            {
                string walkErr;
                var results = _snmpService.Walk(
                    deviceId, ip, port, version, profile.CpuTableOid,
                    out walkErr, comm, user, password, privacy,
                    timeoutMs, false, authProto, privProto);

                if (results != null && results.Count > 0)
                {
                    profile.ParseCpuTable(results, metrics);
                    return;
                }
            }

            foreach (var altProfile in _profileRegistry.GetAllProfiles())
            {
                if (altProfile != profile && !string.IsNullOrEmpty(altProfile.CpuTableOid))
                {
                    string walkErr;
                    var results = _snmpService.Walk(
                        deviceId, ip, port, version, altProfile.CpuTableOid,
                        out walkErr, comm, user, password, privacy,
                        timeoutMs, false, authProto, privProto);

                    if (results != null && results.Count > 0)
                    {
                        altProfile.ParseCpuTable(results, metrics);
                        break;
                    }
                }
            }
        }

        private void WalkStorage(
            string deviceId, string ip, int port, int version, string comm, string user, string password, string privacy,
            string authProto, string privProto, int timeoutMs, IBmcVendorProfile profile, IloMetrics metrics)
        {
            if (!string.IsNullOrEmpty(profile.StorageTableOid))
            {
                string walkErr;
                var results = _snmpService.Walk(
                    deviceId, ip, port, version, profile.StorageTableOid,
                    out walkErr, comm, user, password, privacy,
                    timeoutMs, false, authProto, privProto);

                if (results != null && results.Count > 0)
                {
                    profile.ParseStorageTable(results, metrics);
                    return;
                }
            }

            foreach (var altProfile in _profileRegistry.GetAllProfiles())
            {
                if (altProfile != profile && !string.IsNullOrEmpty(altProfile.StorageTableOid))
                {
                    string walkErr;
                    var results = _snmpService.Walk(
                        deviceId, ip, port, version, altProfile.StorageTableOid,
                        out walkErr, comm, user, password, privacy,
                        timeoutMs, false, authProto, privProto);

                    if (results != null && results.Count > 0)
                    {
                        altProfile.ParseStorageTable(results, metrics);
                        break;
                    }
                }
            }
        }

        private void WalkNetworkInterfaces(
            string deviceId, string ip, int port, int version, string comm, string user, string password, string privacy,
            string authProto, string privProto, int timeoutMs, IloMetrics metrics)
        {
            string walkErr;
            var ifResults = _snmpService.Walk(
                deviceId, ip, port, version, TableIf,
                out walkErr, comm, user, password, privacy,
                timeoutMs, false, authProto, privProto);

            if (ifResults != null && ifResults.Count > 0)
            {
                var names = new Dictionary<string, string>();
                var statuses = new Dictionary<string, string>();

                string descPrefix = "1.3.6.1.2.1.2.2.1.2.";
                string statusPrefix = "1.3.6.1.2.1.2.2.1.8.";

                foreach (var kvp in ifResults)
                {
                    if (kvp.Key.StartsWith(descPrefix))
                    {
                        string idx = kvp.Key.Substring(descPrefix.Length);
                        names[idx] = kvp.Value;
                    }
                    else if (kvp.Key.StartsWith(statusPrefix))
                    {
                        string idx = kvp.Key.Substring(statusPrefix.Length);
                        statuses[idx] = kvp.Value == "1" ? "Up" : "Down";
                    }
                }

                foreach (var idx in names.Keys)
                {
                    string nicName = names[idx];
                    string nicStatus = statuses.ContainsKey(idx) ? statuses[idx] : "Unknown";
                    metrics.NetworkInterfaces.Add($"{nicName}: Status {nicStatus}");
                }
            }
        }

        #endregion
    }
}
