namespace Axl.Base.Epo.Models
{
    /// <summary>
    /// Represents an aggregated slice of a compliance pie chart (Query 2).
    /// </summary>
    public class EpoComplianceChartItem
    {
        public string GroupPath { get; set; }
        
        /// <summary>
        /// 1 = Compliant, 0 = Non-Compliant, 2 = Stale / Not reporting, -1 = Unknown.
        /// </summary>
        public int ChartColor { get; set; }
        
        public string Reason { get; set; }
        public int Conteo { get; set; }
    }
}
