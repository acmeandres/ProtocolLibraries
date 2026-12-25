namespace Axl.Base.Epo.Models
{
    /// <summary>
    /// Represents scan duration bucket distribution (Query 5).
    /// </summary>
    public class EpoScanDurationItem
    {
        public string GroupPath { get; set; }
        
        /// <summary>
        /// Duration bucket: 'Never', '< 15 min', '15-60 min', '1-4 h', '4-24 h', '> 24 h'.
        /// </summary>
        public string Item { get; set; }
        
        public int Conteo { get; set; }
    }
}
