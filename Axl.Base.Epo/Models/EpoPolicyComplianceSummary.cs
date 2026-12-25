namespace Axl.Base.Epo.Models
{
    /// <summary>
    /// Represents overall policy compliance aggregated by branch group (Query 3).
    /// </summary>
    public class EpoPolicyComplianceSummary
    {
        public string GroupPath { get; set; }

        /// <summary>
        /// 1 = Compliant (all assigned policies enforced), 0 = Non-Compliant.
        /// </summary>
        public int ChartColor { get; set; }

        public int Conteo { get; set; }
    }
}
