using System;
using System.Collections.Generic;

namespace Axl.Base.Models
{
    /// <summary>
    /// Immutable parameters object representing a validated WMI query request.
    /// </summary>
    public class WmiRequest
    {
        public string DeviceId { get; internal set; } = "wmi_device";
        public string Host { get; internal set; } = "127.0.0.1";
        public int Port { get; internal set; } = 0;
        public string Namespace { get; internal set; } = @"root\cimv2";
        public string Username { get; internal set; } = string.Empty;
        public string Password { get; internal set; } = string.Empty;
        public string WqlQuery { get; internal set; } = string.Empty;
        public Dictionary<string, string> Properties { get; internal set; } = new Dictionary<string, string>();
        public int TimeoutSec { get; internal set; } = 15;

        internal WmiRequest() { }
    }
}
