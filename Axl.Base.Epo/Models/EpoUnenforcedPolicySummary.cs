namespace Axl.Base.Epo.Models
{
    /// <summary>
    /// Aggregated count of computers failing to enforce specific assigned policies (Query 8b).
    /// </summary>
    public class EpoUnenforcedPolicySummary
    {
        public string FeatureTextID { get; set; }
        public string CategoryTextID { get; set; }
        public string PolicyName { get; set; }
        public int Computers { get; set; }
    }
}
