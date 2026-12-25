namespace Axl.Base.Historian.WW.Enums
{
    /// <summary>
    /// Storage location types defined in Wonderware Historian.
    /// </summary>
    public enum StorageType
    {
        Circular = 1,
        Alternate = 2,
        Buffer = 3,
        Permanent = 4
    }

    /// <summary>
    /// Criteria for classifying bad quality live tags in Wonderware Historian.
    /// </summary>
    public enum BadTagFilterMode
    {
        /// <summary>
        /// Legacy filter: Quality = 1 AND QualityDetail = 10.
        /// </summary>
        Legacy,

        /// <summary>
        /// Every sample where QualityDetail <> 192.
        /// </summary>
        AnyNotGood
    }
}
