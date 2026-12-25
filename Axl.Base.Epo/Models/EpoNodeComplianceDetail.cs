using System;

namespace Axl.Base.Epo.Models
{
    /// <summary>
    /// Detailed endpoint compliance status across all features with corresponding reported reasons (Query 7).
    /// </summary>
    public class EpoNodeComplianceDetail
    {
        public string Equipo { get; set; }
        public string GroupPath { get; set; }
        public string OSType { get; set; }
        public DateTime? LastCommunication { get; set; }

        public int? AmcoreContent { get; set; }
        public string AmcoreReason { get; set; }

        public int? OnAccessScan { get; set; }
        public string OnAccessScanReason { get; set; }

        public int? AccessProtection { get; set; }
        public string AccessProtectionReason { get; set; }

        public int? ExploitPrevention { get; set; }
        public string ExploitPreventionReason { get; set; }

        public int? ScriptScan { get; set; }
        public string ScriptScanReason { get; set; }

        public int? OnDemandScan { get; set; }
        public string OnDemandScanReason { get; set; }

        public int? SelfProtection { get; set; }
        public string SelfProtectionReason { get; set; }

        public int? WebControl { get; set; }
        public string WebControlReason { get; set; }
    }
}
