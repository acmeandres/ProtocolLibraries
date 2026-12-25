using System;
using System.Collections.Generic;

namespace Axl.Base.Snmp.Strategies.Profiles
{
    /// <summary>
    /// Modelo unificado para métricas e información de impresoras industriales, térmicas o de oficina.
    /// Basado en RFC 3805 (Printer-MIB), RFC 1759 y HOST-RESOURCES-MIB.
    /// </summary>
    public class PrinterDeviceInfo
    {
        public string DeviceName { get; set; } = string.Empty;
        public string Model { get; set; } = string.Empty;
        public string SerialNumber { get; set; } = string.Empty;
        public string PrinterStatus { get; set; } = "Unknown";
        public int PrintedPagesTotal { get; set; }
        public Dictionary<string, string> Supplies { get; } = new Dictionary<string, string>();
    }
}
