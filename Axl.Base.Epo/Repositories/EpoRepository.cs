using System;
using System.Collections.Generic;
using System.Data;
using System.Data.SqlClient;
using Axl.Base.Epo.Data;
using Axl.Base.Epo.Enums;
using Axl.Base.Epo.Models;
using Axl.Base.Models;

namespace Axl.Base.Epo.Repositories
{
    /// <summary>
    /// Implementation of <see cref="IEpoRepository"/> using <see cref="MsSqlEngine"/>.
    /// Implements verified ePO queries with GroupPath system tree mapping and stable AgentGUID / LeafNodeID joins.
    /// </summary>
    public class EpoRepository : IEpoRepository
    {
        private readonly MsSqlEngine _engine;

        public EpoRepository(MsSqlEngine engine)
        {
            _engine = engine ?? throw new ArgumentNullException(nameof(engine));
        }

        public Result<bool> TestConnection(int timeoutSeconds = 10)
        {
            return _engine.TestConnection(timeoutSeconds);
        }

        public Result<List<EpoAntivirusProduct>> GetAntivirusProducts()
        {
            const string sql = @"
WITH Av AS (
    SELECT
        L.AutoID, L.NodeName AS Equipo, B.NodeTextPath AS GroupPath,
        P.ProductCode, P.ProductVersion, P.DATVer, P.EngineVer,
        NULLIF(CAST(P.DATDate AS datetime), '1900-01-01') AS DATDate,
        ROW_NUMBER() OVER (PARTITION BY L.AutoID
                           ORDER BY CASE P.ProductCode WHEN 'ENDP_AM_1050' THEN 1 WHEN 'ENDP_AM_1000' THEN 2 WHEN 'VIRUSCAN8800' THEN 3 ELSE 9 END) AS Rn
    FROM EPOLeafNode L
    INNER JOIN EPOBranchNode B ON B.AutoID = L.ParentID
    INNER JOIN EPOProductProperties P ON P.ParentID = L.AutoID
    WHERE P.ProductCode IN ('ENDP_AM_1050', 'ENDP_AM_1000', 'VIRUSCAN8800')
)
SELECT Equipo, GroupPath, ProductCode, ProductVersion, DATVer AS ContentVersion, EngineVer, DATDate
FROM Av WHERE Rn = 1;";

            return _engine.ExecuteQuery(sql, r => new EpoAntivirusProduct
            {
                Equipo = ReadString(r, "Equipo"),
                GroupPath = ReadString(r, "GroupPath"),
                ProductCode = ReadString(r, "ProductCode"),
                ProductVersion = ReadString(r, "ProductVersion"),
                ContentVersion = ReadString(r, "ContentVersion"),
                EngineVer = ReadString(r, "EngineVer"),
                DATDate = ReadNullableDateTime(r, "DATDate")
            });
        }

        public Result<List<EpoNodeWithoutAv>> GetNodesWithoutAntivirus()
        {
            const string sql = @"
SELECT L.NodeName AS Equipo, B.NodeTextPath AS GroupPath, C.OSType
FROM EPOLeafNode L
INNER JOIN EPOBranchNode B ON B.AutoID = L.ParentID
LEFT JOIN EPOComputerProperties C ON C.ParentID = L.AutoID
WHERE NOT EXISTS (SELECT 1 FROM EPOProductProperties P WHERE P.ParentID = L.AutoID AND P.ProductCode IN ('ENDP_AM_1050', 'ENDP_AM_1000', 'VIRUSCAN8800'));";

            return _engine.ExecuteQuery(sql, r => new EpoNodeWithoutAv
            {
                Equipo = ReadString(r, "Equipo"),
                GroupPath = ReadString(r, "GroupPath"),
                OSType = ReadString(r, "OSType")
            });
        }

        public Result<List<EpoComplianceChartItem>> GetCompliancePie(EpoComplianceFeature feature, int staleDays = 30)
        {
            string sourceTable;
            string field;
            string reasonField;

            switch (feature)
            {
                case EpoComplianceFeature.SelfProtection:
                    sourceTable = "GS_CustomProps";
                    field = "SPbComplianceStatus";
                    reasonField = "SPComplianceStatus";
                    break;
                case EpoComplianceFeature.WebControl:
                    sourceTable = "WP_CustomProps";
                    field = "WPbComplianceStatus";
                    reasonField = "WPComplianceStatus";
                    break;
                case EpoComplianceFeature.AccessProtection:
                    sourceTable = "AM_CustomProps";
                    field = "APbComplianceStatus";
                    reasonField = "APComplianceStatus";
                    break;
                case EpoComplianceFeature.AmcoreContent:
                    sourceTable = "AM_CustomProps";
                    field = "AVCMGRbComplianceStatus";
                    reasonField = "AVCMGRComplianceStatus";
                    break;
                case EpoComplianceFeature.ExploitPrevention:
                    sourceTable = "AM_CustomProps";
                    field = "BObComplianceStatus";
                    reasonField = "BOComplianceStatus";
                    break;
                case EpoComplianceFeature.OnAccessScan:
                    sourceTable = "AM_CustomProps";
                    field = "OASbComplianceStatus";
                    reasonField = "OASComplianceStatus";
                    break;
                default:
                    throw new ArgumentOutOfRangeException(nameof(feature), feature, null);
            }

            string sql = $@"
WITH Nodes AS (
    SELECT L.AutoID, L.LastUpdate, C.ComputerName, B.NodeTextPath AS GroupPath,
           ROW_NUMBER() OVER (PARTITION BY C.ComputerName ORDER BY L.LastUpdate DESC) AS Rn
    FROM EPOLeafNode L
    INNER JOIN EPOBranchNode B ON B.AutoID = L.ParentID
    INNER JOIN EPOComputerProperties C ON C.ParentID = L.AutoID
    WHERE C.OSType LIKE N'Windows%'
)
SELECT N.GroupPath,
       CASE WHEN N.LastUpdate < DATEADD(day, -@staleDays, GETDATE()) THEN 2
            WHEN X.[{field}] = 1 THEN 1
            WHEN X.[{field}] = 0 THEN 0
            ELSE -1 END AS ChartColor,
       X.[{reasonField}] AS Reason,
       COUNT(*) AS Conteo
FROM [{sourceTable}] X
INNER JOIN Nodes N ON N.AutoID = X.LeafNodeID AND N.Rn = 1
GROUP BY N.GroupPath,
       CASE WHEN N.LastUpdate < DATEADD(day, -@staleDays, GETDATE()) THEN 2
            WHEN X.[{field}] = 1 THEN 1
            WHEN X.[{field}] = 0 THEN 0
            ELSE -1 END,
       X.[{reasonField}];";

            var parameters = new Dictionary<string, object>
            {
                { "@staleDays", staleDays }
            };

            return _engine.ExecuteQuery(sql, r => new EpoComplianceChartItem
            {
                GroupPath = ReadString(r, "GroupPath"),
                ChartColor = ReadInt(r, "ChartColor"),
                Reason = ReadString(r, "Reason"),
                Conteo = ReadInt(r, "Conteo")
            }, parameters);
        }

        public Result<List<EpoPolicyComplianceSummary>> GetPolicyComplianceSummary()
        {
            const string sql = @"
SELECT N.GroupPath, N.ChartColor, COUNT(*) AS Conteo
FROM (
    SELECT L.AutoID, B.NodeTextPath AS GroupPath,
           CASE WHEN SUM(CASE WHEN AP.upToDate = 1 THEN 0 ELSE 1 END) = 0 THEN 1 ELSE 0 END AS ChartColor
    FROM EPOAssignedPolicy AP
    INNER JOIN EPOLeafNode L ON L.AgentGUID = AP.AgentGUID
    INNER JOIN EPOBranchNode B ON B.AutoID = L.ParentID
    WHERE AP.FeatureTextID IN (N'ENDP_GS_1000', N'ENDP_AM_1000', N'ENDP_FW_META_FW', N'ENDP_WP_1000', N'ENDP_AM_1050')
    GROUP BY L.AutoID, B.NodeTextPath
) N
GROUP BY N.GroupPath, N.ChartColor;";

            return _engine.ExecuteQuery(sql, r => new EpoPolicyComplianceSummary
            {
                GroupPath = ReadString(r, "GroupPath"),
                ChartColor = ReadInt(r, "ChartColor"),
                Conteo = ReadInt(r, "Conteo")
            });
        }

        public Result<List<EpoNodePolicyCompliance>> GetPolicyComplianceByComputer()
        {
            const string sql = @"
SELECT L.NodeName AS NodeName, B.NodeTextPath AS GroupPath, C.OSType,
       COUNT(*)                                            AS TT,
       SUM(CASE WHEN AP.upToDate = 1 THEN 1 ELSE 0 END)    AS Success,
       SUM(CASE WHEN AP.upToDate = 0 THEN 1 ELSE 0 END)    AS Fails,
       SUM(CASE WHEN AP.upToDate IS NULL THEN 1 ELSE 0 END) AS Unknown
FROM EPOAssignedPolicy AP
INNER JOIN EPOLeafNode L ON L.AgentGUID = AP.AgentGUID
INNER JOIN EPOBranchNode B ON B.AutoID = L.ParentID
LEFT JOIN EPOComputerProperties C ON C.ParentID = L.AutoID
WHERE AP.FeatureTextID IN (N'ENDP_GS_1000', N'ENDP_AM_1000', N'ENDP_FW_META_FW', N'ENDP_WP_1000', N'ENDP_AM_1050')
GROUP BY L.NodeName, B.NodeTextPath, C.OSType
ORDER BY TT DESC, L.NodeName;";

            return _engine.ExecuteQuery(sql, r => new EpoNodePolicyCompliance
            {
                NodeName = ReadString(r, "NodeName"),
                GroupPath = ReadString(r, "GroupPath"),
                OSType = ReadString(r, "OSType"),
                TT = ReadInt(r, "TT"),
                Success = ReadInt(r, "Success"),
                Fails = ReadInt(r, "Fails"),
                Unknown = ReadInt(r, "Unknown")
            });
        }

        public Result<List<EpoScanDurationItem>> GetScanDurations(EpoScanType scanType, DateTime? start = null, DateTime? end = null)
        {
            string durationField = scanType == EpoScanType.FullScan ? "ODSLastFullScanDuration" : "ODSLastQuickScanDuration";
            string dateField = scanType == EpoScanType.FullScan ? "ODSLastFullScanDate" : "ODSLastQuickScanDate";

            var effectiveStart = start ?? new DateTime(1900, 1, 1);
            var effectiveEnd = end ?? new DateTime(2099, 12, 31, 23, 59, 59);

            string sql = $@"
SELECT B.NodeTextPath AS GroupPath,
       CASE WHEN X.[{durationField}] IS NULL OR X.[{durationField}] < 0 THEN 'Never'
            WHEN X.[{durationField}] <   900 THEN '< 15 min'
            WHEN X.[{durationField}] <  3600 THEN '15-60 min'
            WHEN X.[{durationField}] < 14400 THEN '1-4 h'
            WHEN X.[{durationField}] < 86400 THEN '4-24 h'
            ELSE '> 24 h' END AS Item,
       COUNT(*) AS Conteo
FROM AM_CustomProps X
INNER JOIN EPOLeafNode L ON L.AutoID = X.LeafNodeID
INNER JOIN EPOBranchNode B ON B.AutoID = L.ParentID
WHERE X.[{dateField}] IS NULL OR (X.[{dateField}] >= @start AND X.[{dateField}] <= @end)
GROUP BY B.NodeTextPath,
       CASE WHEN X.[{durationField}] IS NULL OR X.[{durationField}] < 0 THEN 'Never'
            WHEN X.[{durationField}] <   900 THEN '< 15 min'
            WHEN X.[{durationField}] <  3600 THEN '15-60 min'
            WHEN X.[{durationField}] < 14400 THEN '1-4 h'
            WHEN X.[{durationField}] < 86400 THEN '4-24 h'
            ELSE '> 24 h' END;";

            var parameters = new Dictionary<string, object>
            {
                { "@start", effectiveStart },
                { "@end", effectiveEnd }
            };

            return _engine.ExecuteQuery(sql, r => new EpoScanDurationItem
            {
                GroupPath = ReadString(r, "GroupPath"),
                Item = ReadString(r, "Item"),
                Conteo = ReadInt(r, "Conteo")
            }, parameters);
        }

        public Result<List<EpoEquipmentCount>> GetEquipmentCounts()
        {
            const string sql = @"
SELECT B.NodeTextPath AS GroupPath,
       COUNT(*)                                                     AS Managed,
       SUM(CASE WHEN C.OSType LIKE N'Windows%' THEN 1 ELSE 0 END)   AS Windows,
       SUM(CASE WHEN A.LeafNodeID IS NOT NULL THEN 1 ELSE 0 END)    AS WithAntivirus
FROM EPOLeafNode L
INNER JOIN EPOBranchNode B ON B.AutoID = L.ParentID
LEFT JOIN EPOComputerProperties C ON C.ParentID = L.AutoID
LEFT JOIN (SELECT DISTINCT LeafNodeID FROM AM_CustomProps) A ON A.LeafNodeID = L.AutoID
GROUP BY B.NodeTextPath;";

            return _engine.ExecuteQuery(sql, r => new EpoEquipmentCount
            {
                GroupPath = ReadString(r, "GroupPath"),
                Managed = ReadInt(r, "Managed"),
                Windows = ReadInt(r, "Windows"),
                WithAntivirus = ReadInt(r, "WithAntivirus")
            });
        }

        public Result<List<EpoNodeComplianceDetail>> GetComplianceDetails()
        {
            const string sql = @"
WITH Nodes AS (
    SELECT L.AutoID, L.NodeName, L.LastUpdate, C.ComputerName, C.OSType, B.NodeTextPath AS GroupPath,
           ROW_NUMBER() OVER (PARTITION BY C.ComputerName ORDER BY L.LastUpdate DESC) AS Rn
    FROM EPOLeafNode L
    INNER JOIN EPOBranchNode B ON B.AutoID = L.ParentID
    INNER JOIN EPOComputerProperties C ON C.ParentID = L.AutoID
)
SELECT N.NodeName AS Equipo, N.GroupPath, N.OSType, N.LastUpdate AS LastCommunication,
       A.AVCMGRbComplianceStatus AS AmcoreContent, A.AVCMGRComplianceStatus AS AmcoreReason,
       A.OASbComplianceStatus   AS OnAccessScan,   A.OASComplianceStatus   AS OnAccessScanReason,
       A.APbComplianceStatus    AS AccessProtection, A.APComplianceStatus  AS AccessProtectionReason,
       A.BObComplianceStatus    AS ExploitPrevention, A.BOComplianceStatus AS ExploitPreventionReason,
       A.SSbComplianceStatus    AS ScriptScan,     A.SSComplianceStatus    AS ScriptScanReason,
       A.ODSbComplianceStatus   AS OnDemandScan,   A.ODSComplianceStatus   AS OnDemandScanReason,
       G.SPbComplianceStatus    AS SelfProtection, G.SPComplianceStatus    AS SelfProtectionReason,
       W.WPbComplianceStatus    AS WebControl,     W.WPComplianceStatus    AS WebControlReason
FROM Nodes N
LEFT JOIN AM_CustomProps A ON A.LeafNodeID = N.AutoID
LEFT JOIN GS_CustomProps G ON G.LeafNodeID = N.AutoID
LEFT JOIN WP_CustomProps W ON W.LeafNodeID = N.AutoID
WHERE N.Rn = 1
ORDER BY N.GroupPath, N.NodeName;";

            return _engine.ExecuteQuery(sql, r => new EpoNodeComplianceDetail
            {
                Equipo = ReadString(r, "Equipo"),
                GroupPath = ReadString(r, "GroupPath"),
                OSType = ReadString(r, "OSType"),
                LastCommunication = ReadNullableDateTime(r, "LastCommunication"),
                AmcoreContent = ReadNullableInt(r, "AmcoreContent"),
                AmcoreReason = ReadString(r, "AmcoreReason"),
                OnAccessScan = ReadNullableInt(r, "OnAccessScan"),
                OnAccessScanReason = ReadString(r, "OnAccessScanReason"),
                AccessProtection = ReadNullableInt(r, "AccessProtection"),
                AccessProtectionReason = ReadString(r, "AccessProtectionReason"),
                ExploitPrevention = ReadNullableInt(r, "ExploitPrevention"),
                ExploitPreventionReason = ReadString(r, "ExploitPreventionReason"),
                ScriptScan = ReadNullableInt(r, "ScriptScan"),
                ScriptScanReason = ReadString(r, "ScriptScanReason"),
                OnDemandScan = ReadNullableInt(r, "OnDemandScan"),
                OnDemandScanReason = ReadString(r, "OnDemandScanReason"),
                SelfProtection = ReadNullableInt(r, "SelfProtection"),
                SelfProtectionReason = ReadString(r, "SelfProtectionReason"),
                WebControl = ReadNullableInt(r, "WebControl"),
                WebControlReason = ReadString(r, "WebControlReason")
            });
        }

        public Result<List<EpoUnenforcedPolicyDetail>> GetUnenforcedPolicies()
        {
            const string sql = @"
SELECT L.NodeName AS Equipo, B.NodeTextPath AS GroupPath,
       AP.FeatureTextID, AP.CategoryTextID, AP.Name AS PolicyName, AP.upToDate AS Enforced
FROM EPOAssignedPolicy AP
INNER JOIN EPOLeafNode L ON L.AgentGUID = AP.AgentGUID
INNER JOIN EPOBranchNode B ON B.AutoID = L.ParentID
WHERE AP.FeatureTextID IN (N'ENDP_GS_1000', N'ENDP_AM_1000', N'ENDP_FW_META_FW', N'ENDP_WP_1000', N'ENDP_AM_1050')
  AND ISNULL(AP.upToDate, 0) = 0
ORDER BY L.NodeName, AP.FeatureTextID, AP.Name;";

            return _engine.ExecuteQuery(sql, r => new EpoUnenforcedPolicyDetail
            {
                Equipo = ReadString(r, "Equipo"),
                GroupPath = ReadString(r, "GroupPath"),
                FeatureTextID = ReadString(r, "FeatureTextID"),
                CategoryTextID = ReadString(r, "CategoryTextID"),
                PolicyName = ReadString(r, "PolicyName"),
                Enforced = ReadInt(r, "Enforced")
            });
        }

        public Result<List<EpoUnenforcedPolicySummary>> GetUnenforcedPoliciesSummary()
        {
            const string sql = @"
SELECT AP.FeatureTextID, AP.CategoryTextID, AP.Name AS PolicyName, COUNT(DISTINCT AP.AgentGUID) AS Computers
FROM EPOAssignedPolicy AP
WHERE AP.FeatureTextID IN (N'ENDP_GS_1000', N'ENDP_AM_1000', N'ENDP_FW_META_FW', N'ENDP_WP_1000', N'ENDP_AM_1050')
  AND ISNULL(AP.upToDate, 0) = 0
GROUP BY AP.FeatureTextID, AP.CategoryTextID, AP.Name
ORDER BY Computers DESC;";

            return _engine.ExecuteQuery(sql, r => new EpoUnenforcedPolicySummary
            {
                FeatureTextID = ReadString(r, "FeatureTextID"),
                CategoryTextID = ReadString(r, "CategoryTextID"),
                PolicyName = ReadString(r, "PolicyName"),
                Computers = ReadInt(r, "Computers")
            });
        }

        #region Helper Mapping Methods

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

        private static DateTime? ReadNullableDateTime(SqlDataReader reader, string columnName)
        {
            int ordinal = reader.GetOrdinal(columnName);
            if (reader.IsDBNull(ordinal)) return null;
            return Convert.ToDateTime(reader.GetValue(ordinal));
        }

        #endregion
    }
}
