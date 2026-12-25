namespace Axl.Base.Epo.Models
{
    /// <summary>
    /// Represents an assigned policy not currently enforced on an endpoint (Query 8).
    /// </summary>
    public class EpoUnenforcedPolicyDetail
    {
        public string Equipo { get; set; }
        public string GroupPath { get; set; }
        public string FeatureTextID { get; set; }
        public string CategoryTextID { get; set; }
        public string PolicyName { get; set; }
        public int Enforced { get; set; }
    }
}
