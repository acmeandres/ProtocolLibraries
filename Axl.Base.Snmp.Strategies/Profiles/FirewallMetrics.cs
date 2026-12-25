using System;
using System.Collections.Generic;

namespace Axl.Base.Snmp.Strategies.Profiles
{
    /// <summary>
    /// Modelo unificado para métricas de Firewalls y Appliances de Ciberseguridad industrial/IT.
    /// Soporta Fortinet FortiGate, Palo Alto Networks (PAN-OS), Check Point Gaia y Cisco ASA / Firepower.
    /// </summary>
    public class FirewallMetrics
    {
        public string DeviceName { get; set; } = string.Empty;
        public string Model { get; set; } = string.Empty;
        public string SerialNumber { get; set; } = string.Empty;
        public string FirmwareVersion { get; set; } = string.Empty;
        public string SysObjectId { get; set; } = string.Empty;
        public TimeSpan UpTime { get; set; }

        // Telemetría de Rendimiento y Recursos
        public double? CpuPercent { get; set; }
        public double? MemoryPercent { get; set; }
        public long? MemoryTotalKb { get; set; }
        public long? MemoryFreeKb { get; set; }
        public double? DiskUsagePercent { get; set; }

        // Telemetría Específica de Firewall y Seguridad
        public long ActiveSessions { get; set; }
        public long SessionRatePerSec { get; set; }
        public int VpnTunnelsUp { get; set; }
        public int VpnTunnelsDown { get; set; }
        public string HaStatus { get; set; } = "Standalone"; // e.g. "Primary/Master", "Secondary/Slave", "Standalone"

        // Interfaces de red asociadas
        public List<NetworkInterfaceItem> Interfaces { get; } = new List<NetworkInterfaceItem>();
    }
}
