using System;
using Axl.Base.Epo.Data;
using Axl.Base.Epo.Enums;
using Axl.Base.Epo.Repositories;
using NUnit.Framework;

namespace Axl.Base.Tests
{
    [TestFixture]
    public class EpoLiveIntegrationTests
    {
        private const string ConnectionString = "Server=10.147.17.136;Database=ePO_CCEPO1;User Id=sa;Password=Password1;Connect Timeout=15;";

        [Test]
        public void Test01_VerifyConnection_ShouldSucceed()
        {
            var engine = new MsSqlEngine(ConnectionString);
            var result = engine.TestConnection(15);

            Assert.IsTrue(result.IsSuccess, $"Failed to connect: {result.Error}");
            Assert.IsTrue(result.Value);
        }

        [Test]
        public void Test02_GetAntivirusProducts_ShouldReturnData()
        {
            var engine = new MsSqlEngine(ConnectionString);
            var repo = new EpoRepository(engine);

            var result = repo.GetAntivirusProducts();
            Assert.IsTrue(result.IsSuccess, $"Query 1 error: {result.Error}");
            Assert.IsNotNull(result.Value);
            TestContext.WriteLine($"Antivirus Products count: {result.Value.Count}");
            if (result.Value.Count > 0)
            {
                TestContext.WriteLine($"First node: {result.Value[0].Equipo} - Group: {result.Value[0].GroupPath} - DAT: {result.Value[0].DATDate}");
            }
        }

        [Test]
        public void Test03_GetNodesWithoutAntivirus_ShouldExecuteSuccessfully()
        {
            var engine = new MsSqlEngine(ConnectionString);
            var repo = new EpoRepository(engine);

            var result = repo.GetNodesWithoutAntivirus();
            Assert.IsTrue(result.IsSuccess, $"Query 1b error: {result.Error}");
            Assert.IsNotNull(result.Value);
            TestContext.WriteLine($"Nodes without AV count: {result.Value.Count}");
        }

        [Test]
        public void Test04_GetCompliancePie_ShouldReturnSlices()
        {
            var engine = new MsSqlEngine(ConnectionString);
            var repo = new EpoRepository(engine);

            var result = repo.GetCompliancePie(EpoComplianceFeature.AmcoreContent, staleDays: 30);
            Assert.IsTrue(result.IsSuccess, $"Query 2 error: {result.Error}");
            Assert.IsNotNull(result.Value);
            TestContext.WriteLine($"Compliance pie slices: {result.Value.Count}");
        }

        [Test]
        public void Test05_GetPolicyComplianceSummary_ShouldExecuteSuccessfully()
        {
            var engine = new MsSqlEngine(ConnectionString);
            var repo = new EpoRepository(engine);

            var result = repo.GetPolicyComplianceSummary();
            Assert.IsTrue(result.IsSuccess, $"Query 3 error: {result.Error}");
            Assert.IsNotNull(result.Value);
            TestContext.WriteLine($"Policy compliance summary rows: {result.Value.Count}");
        }

        [Test]
        public void Test06_GetEquipmentCounts_ShouldReturnCounts()
        {
            var engine = new MsSqlEngine(ConnectionString);
            var repo = new EpoRepository(engine);

            var result = repo.GetEquipmentCounts();
            Assert.IsTrue(result.IsSuccess, $"Query 6 error: {result.Error}");
            Assert.IsNotNull(result.Value);
            TestContext.WriteLine($"Equipment count branches: {result.Value.Count}");
        }

        [Test]
        public void Test07_GetComplianceDetails_ShouldExecuteSuccessfully()
        {
            var engine = new MsSqlEngine(ConnectionString);
            var repo = new EpoRepository(engine);

            var result = repo.GetComplianceDetails();
            Assert.IsTrue(result.IsSuccess, $"Query 7 error: {result.Error}");
            Assert.IsNotNull(result.Value);
            TestContext.WriteLine($"Compliance details rows: {result.Value.Count}");
        }

        [Test]
        public void Test08_GetUnenforcedPoliciesSummary_ShouldExecuteSuccessfully()
        {
            var engine = new MsSqlEngine(ConnectionString);
            var repo = new EpoRepository(engine);

            var result = repo.GetUnenforcedPoliciesSummary();
            Assert.IsTrue(result.IsSuccess, $"Query 8b error: {result.Error}");
            Assert.IsNotNull(result.Value);
            TestContext.WriteLine($"Unenforced policies summary rows: {result.Value.Count}");
        }
    }
}
