namespace Axl.Base.Epo.Enums
{
    /// <summary>
    /// Supported compliance modules for ePO compliance pie charts (Query 2).
    /// </summary>
    public enum EpoComplianceFeature
    {
        SelfProtection,
        WebControl,
        AccessProtection,
        AmcoreContent,
        ExploitPrevention,
        OnAccessScan
    }

    /// <summary>
    /// Type of scan for scan duration queries (Query 5).
    /// </summary>
    public enum EpoScanType
    {
        FullScan,
        QuickScan
    }
}
