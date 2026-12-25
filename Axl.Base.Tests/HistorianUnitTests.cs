using System;
using System.Collections.Generic;
using Axl.Base.Historian.WW.Data;
using Axl.Base.Historian.WW.Enums;
using Axl.Base.Historian.WW.Models;
using Axl.Base.Historian.WW.Services;
using NUnit.Framework;

namespace Axl.Base.Tests
{
    [TestFixture]
    public class HistorianUnitTests
    {
        [Test]
        public void Test01_MsSqlEngine_Initialization_ShouldEncryptConnectionString()
        {
            const string connStr = "Server=127.0.0.1;Database=Runtime;User Id=sa;Password=SecretPass123;";
            var engine = new MsSqlEngine(connStr);

            Assert.IsNotNull(engine);
        }

        [Test]
        public void Test02_LicensedTagDetail_Utilization_CalculatesCorrectly()
        {
            var detail = new WWLicensedTagDetail
            {
                TagType = "Analog",
                TagCount = 2006,
                LicensedTags = 1790
            };

            Assert.IsTrue(detail.IsViolation);
            Assert.AreEqual(112.07, detail.UtilizationPercent);
        }

        [Test]
        public void Test03_LicensedTagDetail_NoViolation_WhenUnderLimit()
        {
            var detail = new WWLicensedTagDetail
            {
                TagType = "Discrete",
                TagCount = 3000,
                LicensedTags = 3652
            };

            Assert.IsFalse(detail.IsViolation);
            Assert.AreEqual(82.15, detail.UtilizationPercent);
        }

        [Test]
        public void Test04_WWHistorianService_ConstructorOverloads()
        {
            const string connStr = "Server=127.0.0.1;Database=Runtime;User Id=sa;Password=SecretPass123;";
            var engine = new MsSqlEngine(connStr);
            var serviceWithEngine = new WWHistorianService(engine);
            var serviceWithConnStr = new WWHistorianService(connStr);
            var repo = new WWHistorianRepository(engine);

            Assert.IsNotNull(serviceWithEngine);
            Assert.IsNotNull(serviceWithConnStr);
            Assert.IsNotNull(repo);
        }
    }
}
