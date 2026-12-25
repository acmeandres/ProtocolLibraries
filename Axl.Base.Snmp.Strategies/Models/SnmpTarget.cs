using System;

namespace Axl.Base.Snmp.Strategies.Models
{
    /// <summary>
    /// Parameters required to connect and query a target SNMP endpoint.
    /// </summary>
    public class SnmpTarget
    {
        public string DeviceId { get; set; } = "device_01";
        public string Host { get; set; }
        public int Port { get; set; } = 161;
        public int Version { get; set; } = 3; // 1, 2, or 3
        public string Community { get; set; } = "public";
        public string User { get; set; } = "";
        public string AuthPassword { get; set; } = "";
        public string PrivPassword { get; set; } = "";
        public string AuthProtocol { get; set; } = "SHA1"; // MD5, SHA1, SHA256, etc.
        public string PrivProtocol { get; set; } = "DES";  // DES, AES128, etc.
        public string Context { get; set; } = "";
        public int TimeoutMs { get; set; } = 3000;
        public int Retries { get; set; } = 1;
    }
}
