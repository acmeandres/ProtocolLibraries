using System;
using System.Collections.Generic;
using Axl.Base.Historian.WW.Enums;
using Axl.Base.Historian.WW.Models;
using Axl.Base.Models;

namespace Axl.Base.Historian.WW.Interfaces
{
    /// <summary>
    /// Contract for comprehensive Wonderware / AVEVA Historian querying and diagnostics.
    /// </summary>
    public interface IWWHistorianRepository
    {
        /// <summary>Tests database connectivity.</summary>
        Result<bool> TestConnection(int timeoutSeconds = 10);

        /// <summary>Query 2: Tag capacity, license counts and utilization by tag type.</summary>
        Result<List<WWLicensedTagDetail>> GetLicensedTagDetails(int topRows = 64);

        /// <summary>Query 3a: Non-sensitive system parameters.</summary>
        Result<List<WWSystemParameter>> GetSystemParameters(int topRows = 500);

        /// <summary>Query 3b: Storage locations and thresholds.</summary>
        Result<List<WWStorageLocation>> GetStorageLocations(int topRows = 16);

        /// <summary>Query 3c: System tags live telemetry (Sys*).</summary>
        Result<List<WWSystemTagLive>> GetSystemTagsLive(int maxTags = 250);

        /// <summary>Query 4a: Bad-quality live tags according to the specified rule.</summary>
        Result<List<WWBadQualityTag>> GetBadQualityTags(BadTagFilterMode filterMode = BadTagFilterMode.Legacy, int maxRows = 500);

        /// <summary>Query 4b: Last good sample (Quality = 0) within a lookback period.</summary>
        Result<WWTagSample> GetLastGoodSample(string tagName, int lookbackDays = 7, bool useUtc = true);

        /// <summary>Query 4c: Last sample of any quality for a tag.</summary>
        Result<WWTagSample> GetLastSample(string tagName, int lookbackDays = 30);

        /// <summary>Query 5: Catalog tag counts by type (Total, Analog, Discrete, String).</summary>
        Result<WWTagTypeCounts> GetTagTypeCounts();

        /// <summary>Query 5b: Quality distribution across all live tags.</summary>
        Result<List<WWQualityDistributionItem>> GetQualityDistribution();
    }
}
