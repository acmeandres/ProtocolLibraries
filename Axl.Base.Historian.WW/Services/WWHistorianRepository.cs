using System;
using System.Collections.Generic;
using System.Data.SqlClient;
using System.Linq;
using Axl.Base.Historian.WW.Data;
using Axl.Base.Historian.WW.Enums;
using Axl.Base.Historian.WW.Interfaces;
using Axl.Base.Historian.WW.Models;
using Axl.Base.Models;

namespace Axl.Base.Historian.WW.Services
{
    /// <summary>
    /// Implementation of <see cref="IWWHistorianRepository"/> providing verified read queries
    /// against Wonderware / AVEVA Historian (Runtime database).
    /// </summary>
    public class WWHistorianRepository : IWWHistorianRepository
    {
        private readonly MsSqlEngine _engine;

        public WWHistorianRepository(MsSqlEngine engine)
        {
            _engine = engine ?? throw new ArgumentNullException(nameof(engine));
        }

        public Result<bool> TestConnection(int timeoutSeconds = 10)
        {
            return _engine.TestConnection(timeoutSeconds);
        }

        public Result<List<WWLicensedTagDetail>> GetLicensedTagDetails(int topRows = 64)
        {
            string sql = $@"
SELECT TOP ({topRows}) [Tag Type], [Tag Count], [Licensed Tags]
FROM faaLicensedTagDetails()
ORDER BY [Tag Type];";

            return _engine.ExecuteQuery(sql, r => new WWLicensedTagDetail
            {
                TagType = ReadString(r, "Tag Type"),
                TagCount = ReadInt(r, "Tag Count"),
                LicensedTags = ReadInt(r, "Licensed Tags")
            });
        }

        public Result<List<WWSystemParameter>> GetSystemParameters(int topRows = 500)
        {
            // Collector policy: skip any parameter Name containing Password, Secret or Key
            string sql = $@"
SELECT TOP ({topRows}) Name, Value
FROM SystemParameter
WHERE Name NOT LIKE '%Password%'
  AND Name NOT LIKE '%Secret%'
  AND Name NOT LIKE '%Key%'
ORDER BY Name;";

            return _engine.ExecuteQuery(sql, r => new WWSystemParameter
            {
                Name = ReadString(r, "Name"),
                Value = ReadString(r, "Value")
            });
        }

        public Result<List<WWStorageLocation>> GetStorageLocations(int topRows = 16)
        {
            string sql = $@"
SELECT TOP ({topRows}) StorageType, Path, MaxMBSize, MinMBThreshold
FROM StorageLocation
ORDER BY StorageType;";

            return _engine.ExecuteQuery(sql, r => new WWStorageLocation
            {
                StorageType = ReadInt(r, "StorageType"),
                Path = ReadString(r, "Path"),
                MaxMBSize = ReadInt(r, "MaxMBSize"),
                MinMBThreshold = ReadInt(r, "MinMBThreshold")
            });
        }

        public Result<List<WWSystemTagLive>> GetSystemTagsLive(int maxTags = 250)
        {
            string sql = $@"
SELECT TOP ({maxTags}) TagName, Value, Quality, QualityDetail, DateTime
FROM v_Live
WHERE TagName LIKE 'Sys%'
ORDER BY TagName;";

            return _engine.ExecuteQuery(sql, r => new WWSystemTagLive
            {
                TagName = ReadString(r, "TagName"),
                Value = ReadObject(r, "Value"),
                Quality = ReadInt(r, "Quality"),
                QualityDetail = ReadInt(r, "QualityDetail"),
                DateTime = ReadNullableDateTime(r, "DateTime")
            });
        }

        public Result<List<WWBadQualityTag>> GetBadQualityTags(BadTagFilterMode filterMode = BadTagFilterMode.Legacy, int maxRows = 500)
        {
            string condition = filterMode == BadTagFilterMode.Legacy
                ? "Quality = 1 AND QualityDetail = 10"
                : "QualityDetail <> 192";

            string sql = $@"
SELECT TOP ({maxRows})
    TagName, DateTime AS LastSampleDateTime, wwTagKey, wwRetrievalMode, wwTimeDeadband, wwValueDeadband,
    wwTimeZone, wwParameters, wwValueSelector, Quality, QualityDetail
FROM v_Live
WHERE {condition}
ORDER BY TagName;";

            return _engine.ExecuteQuery(sql, r => new WWBadQualityTag
            {
                TagName = ReadString(r, "TagName"),
                LastSampleDateTime = ReadNullableDateTime(r, "LastSampleDateTime"),
                Quality = ReadInt(r, "Quality"),
                QualityDetail = ReadInt(r, "QualityDetail"),
                WwTagKey = ReadString(r, "wwTagKey"),
                WwRetrievalMode = ReadString(r, "wwRetrievalMode"),
                WwTimeDeadband = ReadNullableInt(r, "wwTimeDeadband"),
                WwValueDeadband = ReadNullableDouble(r, "wwValueDeadband"),
                WwTimeZone = ReadString(r, "wwTimeZone"),
                WwParameters = ReadString(r, "wwParameters"),
                WwValueSelector = ReadString(r, "wwValueSelector")
            });
        }

        public Result<WWTagSample> GetLastGoodSample(string tagName, int lookbackDays = 7, bool useUtc = true)
        {
            if (string.IsNullOrWhiteSpace(tagName))
            {
                return Result<WWTagSample>.Failure("TagName cannot be null or empty.");
            }

            if (useUtc)
            {
                var now = DateTime.UtcNow;
                var from = now.AddDays(-lookbackDays);

                string sqlUtc = @"
SELECT TOP 1 DateTime, Value, Quality, QualityDetail
FROM History
WHERE TagName = @tag AND DateTime >= @from AND DateTime <= @to
  AND wwRetrievalMode = 'Full' AND wwTimeZone = 'UTC' AND Quality = 0
ORDER BY DateTime DESC;";

                var parameters = new Dictionary<string, object>
                {
                    { "@tag", tagName },
                    { "@from", from },
                    { "@to", now }
                };

                var utcResult = _engine.ExecuteQuery(sqlUtc, MapSample, parameters);
                if (utcResult.IsSuccess && utcResult.Value.Count > 0)
                {
                    return Result<WWTagSample>.Success(utcResult.Value[0]);
                }
            }

            // Fallback without wwTimeZone (server local time)
            string sqlLocal = @"
SELECT TOP 1 DateTime, Value, Quality, QualityDetail
FROM History
WHERE TagName = @tag AND DateTime >= DATEADD(day, -@days, GETDATE()) AND DateTime <= GETDATE()
  AND wwRetrievalMode = 'Full' AND Quality = 0
ORDER BY DateTime DESC;";

            var localParams = new Dictionary<string, object>
            {
                { "@tag", tagName },
                { "@days", lookbackDays }
            };

            var localResult = _engine.ExecuteQuery(sqlLocal, MapSample, localParams);
            if (!localResult.IsSuccess)
            {
                return Result<WWTagSample>.Failure(localResult.Error);
            }

            return Result<WWTagSample>.Success(localResult.Value.FirstOrDefault());
        }

        public Result<WWTagSample> GetLastSample(string tagName, int lookbackDays = 30)
        {
            if (string.IsNullOrWhiteSpace(tagName))
            {
                return Result<WWTagSample>.Failure("TagName cannot be null or empty.");
            }

            string sql = @"
SELECT TOP 1 DateTime, Value, Quality, QualityDetail
FROM History
WHERE TagName = @tag AND DateTime >= DATEADD(day, -@days, GETDATE()) AND DateTime <= GETDATE()
  AND wwRetrievalMode = 'Full'
ORDER BY DateTime DESC;";

            var parameters = new Dictionary<string, object>
            {
                { "@tag", tagName },
                { "@days", lookbackDays }
            };

            var result = _engine.ExecuteQuery(sql, MapSample, parameters);
            if (!result.IsSuccess)
            {
                return Result<WWTagSample>.Failure(result.Error);
            }

            return Result<WWTagSample>.Success(result.Value.FirstOrDefault());
        }

        public Result<WWTagTypeCounts> GetTagTypeCounts()
        {
            const string sql = @"
SELECT (SELECT COUNT(*) FROM Tag) AS TotalTags,
       (SELECT COUNT(*) FROM AnalogTag) AS AnalogTags,
       (SELECT COUNT(*) FROM DiscreteTag) AS DiscreteTags,
       (SELECT COUNT(*) FROM StringTag) AS StringTags;";

            var result = _engine.ExecuteQuery(sql, r => new WWTagTypeCounts
            {
                TotalTags = ReadInt(r, "TotalTags"),
                AnalogTags = ReadInt(r, "AnalogTags"),
                DiscreteTags = ReadInt(r, "DiscreteTags"),
                StringTags = ReadInt(r, "StringTags")
            });

            if (!result.IsSuccess)
            {
                return Result<WWTagTypeCounts>.Failure(result.Error);
            }

            return Result<WWTagTypeCounts>.Success(result.Value.FirstOrDefault() ?? new WWTagTypeCounts());
        }

        public Result<List<WWQualityDistributionItem>> GetQualityDistribution()
        {
            const string sql = @"
SELECT Quality, QualityDetail, COUNT(*) AS Tags
FROM v_Live
GROUP BY Quality, QualityDetail
ORDER BY Tags DESC;";

            return _engine.ExecuteQuery(sql, r => new WWQualityDistributionItem
            {
                Quality = ReadInt(r, "Quality"),
                QualityDetail = ReadInt(r, "QualityDetail"),
                Tags = ReadInt(r, "Tags")
            });
        }

        #region Helpers

        private static WWTagSample MapSample(SqlDataReader reader)
        {
            return new WWTagSample
            {
                DateTime = ReadNullableDateTime(reader, "DateTime"),
                Value = ReadObject(reader, "Value"),
                Quality = ReadInt(reader, "Quality"),
                QualityDetail = ReadInt(reader, "QualityDetail")
            };
        }

        private static string ReadString(SqlDataReader reader, string columnName)
        {
            int ordinal = reader.GetOrdinal(columnName);
            return reader.IsDBNull(ordinal) ? null : reader.GetValue(ordinal).ToString();
        }

        private static int ReadInt(SqlDataReader reader, string columnName)
        {
            int ordinal = reader.GetOrdinal(columnName);
            if (reader.IsDBNull(ordinal)) return 0;
            return Convert.ToInt32(reader.GetValue(ordinal));
        }

        private static int? ReadNullableInt(SqlDataReader reader, string columnName)
        {
            int ordinal = reader.GetOrdinal(columnName);
            if (reader.IsDBNull(ordinal)) return null;
            return Convert.ToInt32(reader.GetValue(ordinal));
        }

        private static double? ReadNullableDouble(SqlDataReader reader, string columnName)
        {
            int ordinal = reader.GetOrdinal(columnName);
            if (reader.IsDBNull(ordinal)) return null;
            return Convert.ToDouble(reader.GetValue(ordinal));
        }

        private static DateTime? ReadNullableDateTime(SqlDataReader reader, string columnName)
        {
            int ordinal = reader.GetOrdinal(columnName);
            if (reader.IsDBNull(ordinal)) return null;
            return Convert.ToDateTime(reader.GetValue(ordinal));
        }

        private static object ReadObject(SqlDataReader reader, string columnName)
        {
            int ordinal = reader.GetOrdinal(columnName);
            return reader.IsDBNull(ordinal) ? null : reader.GetValue(ordinal);
        }

        #endregion
    }
}
