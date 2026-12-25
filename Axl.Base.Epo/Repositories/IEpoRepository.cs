using System;
using System.Collections.Generic;
using Axl.Base.Epo.Enums;
using Axl.Base.Epo.Models;
using Axl.Base.Models;

namespace Axl.Base.Epo.Repositories
{
    /// <summary>
    /// Contract for retrieving ePO metrics and compliance data.
    /// </summary>
    public interface IEpoRepository
    {
        /// <summary>Tests database connectivity.</summary>
        Result<bool> TestConnection(int timeoutSeconds = 10);

        /// <summary>Query 1: Antivirus product version and content (DAT) date per computer.</summary>
        Result<List<EpoAntivirusProduct>> GetAntivirusProducts();

        /// <summary>Query 1b: Computers with no antivirus product installed.</summary>
        Result<List<EpoNodeWithoutAv>> GetNodesWithoutAntivirus();

        /// <summary>Query 2: Compliance pies by feature.</summary>
        Result<List<EpoComplianceChartItem>> GetCompliancePie(EpoComplianceFeature feature, int staleDays = 30);

        /// <summary>Query 3: Overall policy compliance summary by branch group.</summary>
        Result<List<EpoPolicyComplianceSummary>> GetPolicyComplianceSummary();

        /// <summary>Query 4: Policy compliance breakdown by computer name.</summary>
        Result<List<EpoNodePolicyCompliance>> GetPolicyComplianceByComputer();

        /// <summary>Query 5: Duration distribution of completed scans.</summary>
        Result<List<EpoScanDurationItem>> GetScanDurations(EpoScanType scanType, DateTime? start = null, DateTime? end = null);

        /// <summary>Query 6: Equipment counts by System Tree branch.</summary>
        Result<List<EpoEquipmentCount>> GetEquipmentCounts();

        /// <summary>Query 7: Multi-feature compliance detail and reasons per computer.</summary>
        Result<List<EpoNodeComplianceDetail>> GetComplianceDetails();

        /// <summary>Query 8: Detail of unenforced assigned policies per computer.</summary>
        Result<List<EpoUnenforcedPolicyDetail>> GetUnenforcedPolicies();

        /// <summary>Query 8b: Summary of unenforced policies and affected computers count.</summary>
        Result<List<EpoUnenforcedPolicySummary>> GetUnenforcedPoliciesSummary();
    }
}
