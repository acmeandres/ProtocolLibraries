using System;

namespace Axl.Base.Historian.WW.Models
{
    /// <summary>
    /// Details returned by faaLicensedTagDetails() function (Query 2 & 3d).
    /// </summary>
    public class WWLicensedTagDetail
    {
        public string TagType { get; set; }
        public int TagCount { get; set; }
        public int LicensedTags { get; set; }

        /// <summary>
        /// Derived metric: TagCount * 100 / LicensedTags.
        /// </summary>
        public double UtilizationPercent => LicensedTags > 0 ? Math.Round((double)TagCount * 100.0 / LicensedTags, 2) : 0.0;

        /// <summary>
        /// Indicates if tag count exceeds licensed allocation.
        /// </summary>
        public bool IsViolation => LicensedTags > 0 && TagCount > LicensedTags;
    }

    /// <summary>
    /// Configuration parameter entry from SystemParameter table (Query 3a).
    /// </summary>
    public class WWSystemParameter
    {
        public string Name { get; set; }
        public string Value { get; set; }
    }

    /// <summary>
    /// Storage folder allocation entry from StorageLocation table (Query 3b).
    /// </summary>
    public class WWStorageLocation
    {
        public int StorageType { get; set; }
        public string Path { get; set; }
        public int MaxMBSize { get; set; }
        public int MinMBThreshold { get; set; }
    }

    /// <summary>
    /// Live system tag telemetry entry from v_Live (Sys*) (Query 3c).
    /// </summary>
    public class WWSystemTagLive
    {
        public string TagName { get; set; }
        public object Value { get; set; }
        public int Quality { get; set; }
        public int QualityDetail { get; set; }
        public DateTime? DateTime { get; set; }
    }

    /// <summary>
    /// Live bad-quality tag sample descriptor (Query 4a).
    /// </summary>
    public class WWBadQualityTag
    {
        public string TagName { get; set; }
        public DateTime? LastSampleDateTime { get; set; }
        public int Quality { get; set; }
        public int QualityDetail { get; set; }
        public string WwTagKey { get; set; }
        public string WwRetrievalMode { get; set; }
        public int? WwTimeDeadband { get; set; }
        public double? WwValueDeadband { get; set; }
        public string WwTimeZone { get; set; }
        public string WwParameters { get; set; }
        public string WwValueSelector { get; set; }
    }

    /// <summary>
    /// Historical point sample from History table (Query 4b / 4c).
    /// </summary>
    public class WWTagSample
    {
        public DateTime? DateTime { get; set; }
        public object Value { get; set; }
        public int Quality { get; set; }
        public int QualityDetail { get; set; }
    }

    /// <summary>
    /// Breakdown of configured tags by type in Tag catalog (Query 5).
    /// </summary>
    public class WWTagTypeCounts
    {
        public int TotalTags { get; set; }
        public int AnalogTags { get; set; }
        public int DiscreteTags { get; set; }
        public int StringTags { get; set; }
    }

    /// <summary>
    /// Aggregated quality count in live data.
    /// </summary>
    public class WWQualityDistributionItem
    {
        public int Quality { get; set; }
        public int QualityDetail { get; set; }
        public int Tags { get; set; }
    }
}
