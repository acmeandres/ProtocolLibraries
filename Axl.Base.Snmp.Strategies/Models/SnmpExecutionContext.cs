using System;
using System.Collections.Generic;

namespace Axl.Base.Snmp.Strategies.Models
{
    /// <summary>
    /// Execution context holding the raw retrieved SNMP data (both scalars and walked tables).
    /// </summary>
    public class SnmpExecutionContext
    {
        public SnmpTarget Target { get; set; }
        public string SysObjectId { get; set; } = string.Empty;
        public string SysDescr { get; set; } = string.Empty;
        public string SysName { get; set; } = string.Empty;
        public string SysUpTime { get; set; } = string.Empty;

        /// <summary>
        /// All scalar values indexed by exact OID.
        /// </summary>
        public Dictionary<string, string> Scalars { get; } = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        /// <summary>
        /// Walked tables indexed by TableName/Key and row sub-OIDs.
        /// </summary>
        public Dictionary<string, Dictionary<string, string>> Tables { get; } = new Dictionary<string, Dictionary<string, string>>(StringComparer.OrdinalIgnoreCase);

        /// <summary>
        /// Diagnostic or parsing notes.
        /// </summary>
        public Dictionary<string, string> Diagnostics { get; } = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        private static bool IsValidSnmpValue(string value)
        {
            if (string.IsNullOrWhiteSpace(value)) return false;
            if (value.IndexOf("No-Such-Object", StringComparison.OrdinalIgnoreCase) >= 0 ||
                value.IndexOf("No-Such-Instance", StringComparison.OrdinalIgnoreCase) >= 0 ||
                value.IndexOf("NoSuch", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return false;
            }
            return true;
        }

        /// <summary>
        /// Safely gets a scalar value with optional fallback OIDs, ignoring SNMP exceptions like No-Such-Object.
        /// </summary>
        public string GetScalar(string primaryOid, params string[] fallbackOids)
        {
            if (!string.IsNullOrEmpty(primaryOid) && Scalars.TryGetValue(primaryOid, out var val) && IsValidSnmpValue(val))
            {
                return val;
            }

            if (fallbackOids != null)
            {
                foreach (var fb in fallbackOids)
                {
                    if (!string.IsNullOrEmpty(fb) && Scalars.TryGetValue(fb, out var fbVal) && IsValidSnmpValue(fbVal))
                    {
                        return fbVal;
                    }
                }
            }

            return null;
        }
    }
}
