using System;

namespace Axl.Base.Epo.Models
{
    /// <summary>
    /// Represents antivirus product version and DAT details for an endpoint (Query 1).
    /// </summary>
    public class EpoAntivirusProduct
    {
        public string Equipo { get; set; }
        public string GroupPath { get; set; }
        public string ProductCode { get; set; }
        public string ProductVersion { get; set; }
        public string ContentVersion { get; set; }
        public string EngineVer { get; set; }
        public DateTime? DATDate { get; set; }
    }
}
