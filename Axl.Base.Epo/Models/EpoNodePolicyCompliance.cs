namespace Axl.Base.Epo.Models
{
    /// <summary>
    /// Represents policy compliance counts per computer name (Query 4).
    /// </summary>
    public class EpoNodePolicyCompliance
    {
        public string NodeName { get; set; }
        public string GroupPath { get; set; }
        public string OSType { get; set; }
        public int TT { get; set; }
        public int Success { get; set; }
        public int Fails { get; set; }
        public int Unknown { get; set; }
    }
}
