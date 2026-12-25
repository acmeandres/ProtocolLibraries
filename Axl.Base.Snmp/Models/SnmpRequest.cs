using System;
using System.Collections.Generic;

namespace Axl.Base.Models
{
    /// <summary>
    /// Immutable parameters object representing a validated SNMP operation request.
    /// </summary>
    public class SnmpRequest
    {
        public string DeviceId { get; internal set; } = "default_device";
        public string Host { get; internal set; } = "127.0.0.1";
        public int Port { get; internal set; } = 161;
        public SnmpVersionType Version { get; internal set; } = SnmpVersionType.V2c;
        public SnmpOperationType Operation { get; internal set; } = SnmpOperationType.Get;
        public List<string> Oids { get; internal set; } = new List<string>();
        public string Community { get; internal set; } = "public";
        public string Context { get; internal set; } = string.Empty;
        public string Username { get; internal set; } = string.Empty;
        public string AuthPassword { get; internal set; } = string.Empty;
        public string PrivPassword { get; internal set; } = string.Empty;
        public SnmpAuthProtocol AuthProtocol { get; internal set; } = SnmpAuthProtocol.SHA1;
        public SnmpPrivProtocol PrivProtocol { get; internal set; } = SnmpPrivProtocol.AES128;
        public int TimeoutMs { get; internal set; } = 1500;
        public int Retries { get; internal set; } = 3;
        public int NonRepeaters { get; internal set; } = 0;
        public int MaxRepetitions { get; internal set; } = 5;
        public bool Demo { get; internal set; } = false;

        internal SnmpRequest() { }
    }
}
