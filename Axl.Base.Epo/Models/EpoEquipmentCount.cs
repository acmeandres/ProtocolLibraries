namespace Axl.Base.Epo.Models
{
    /// <summary>
    /// Represents equipment and agent counts grouped by System Tree branch (Query 6).
    /// </summary>
    public class EpoEquipmentCount
    {
        public string GroupPath { get; set; }
        public int Managed { get; set; }
        public int Windows { get; set; }
        public int WithAntivirus { get; set; }
    }
}
