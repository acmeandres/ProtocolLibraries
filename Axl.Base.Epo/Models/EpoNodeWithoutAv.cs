namespace Axl.Base.Epo.Models
{
    /// <summary>
    /// Represents managed nodes without any supported antivirus product installed (Query 1b).
    /// </summary>
    public class EpoNodeWithoutAv
    {
        public string Equipo { get; set; }
        public string GroupPath { get; set; }
        public string OSType { get; set; }
    }
}
