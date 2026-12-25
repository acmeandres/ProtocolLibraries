using System;
using System.Collections.Generic;
using Axl.Base.Interfaces;
using Axl.Base.Snmp.Strategies.Core;
using Axl.Base.Snmp.Strategies.Models;
using Axl.Base.Snmp.Strategies.Profiles;
using Axl.Base.Snmp.Strategies.Services;
using Moq;
using NUnit.Framework;

namespace Axl.Base.Tests
{
    [TestFixture]
    public class SnmpStrategyTests
    {
        private Mock<ISnmpService> _mockSnmp;

        [SetUp]
        public void Setup()
        {
            _mockSnmp = new Mock<ISnmpService>();
        }

        [Test]
        public void StandardMib2SwitchStrategy_ShouldParseInterfacesCorrectly()
        {
            // Arrange
            string getErr = "";
            string walkErr = "";

            var mockScalars = new Dictionary<string, string>
            {
                { SnmpStrategyEngine<NetworkSwitchMetrics>.OidSysDescr, "Cisco Catalyst 3850 24 Port PoE" },
                { SnmpStrategyEngine<NetworkSwitchMetrics>.OidSysObjectId, "1.3.6.1.4.1.9.1.1745" },
                { SnmpStrategyEngine<NetworkSwitchMetrics>.OidSysName, "SW-CORE-01" },
                { SnmpStrategyEngine<NetworkSwitchMetrics>.OidSysUpTime, "360000" } // 3600 seconds = 1 hour
            };

            var mockTable = new Dictionary<string, string>
            {
                { "1.3.6.1.2.1.2.2.1.2.1", "GigabitEthernet1/0/1" },
                { "1.3.6.1.2.1.2.2.1.5.1", "1000000000" }, // 1 Gbps
                { "1.3.6.1.2.1.2.2.1.7.1", "1" }, // Admin Up
                { "1.3.6.1.2.1.2.2.1.8.1", "1" }, // Oper Up
                { "1.3.6.1.2.1.2.2.1.2.2", "GigabitEthernet1/0/2" },
                { "1.3.6.1.2.1.2.2.1.5.2", "1000000000" },
                { "1.3.6.1.2.1.2.2.1.7.2", "1" }, // Admin Up
                { "1.3.6.1.2.1.2.2.1.8.2", "2" }  // Oper Down
            };

            _mockSnmp.Setup(s => s.Get(
                It.IsAny<string>(), It.IsAny<string>(), It.IsAny<int>(), It.IsAny<int>(),
                It.IsAny<List<string>>(), out getErr, It.IsAny<string>(), It.IsAny<string>(),
                It.IsAny<string>(), It.IsAny<string>(), It.IsAny<int>(), It.IsAny<bool>(),
                It.IsAny<string>(), It.IsAny<string>()
            )).Returns(mockScalars);

            _mockSnmp.Setup(s => s.Walk(
                It.IsAny<string>(), It.IsAny<string>(), It.IsAny<int>(), It.IsAny<int>(),
                It.Is<string>(oid => oid.StartsWith("1.3.6.1.2.1.2.2.1")), out walkErr,
                It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(),
                It.IsAny<int>(), It.IsAny<bool>(), It.IsAny<string>(), It.IsAny<string>()
            )).Returns(mockTable);

            var registry = new SnmpStrategyRegistry<NetworkSwitchMetrics>();
            registry.Register(new StandardMib2SwitchStrategy());

            var engine = new SnmpStrategyEngine<NetworkSwitchMetrics>(_mockSnmp.Object, registry);

            // Act
            var result = engine.Execute(new SnmpTarget
            {
                Host = "10.0.0.1",
                Version = 2,
                Community = "public"
            });

            // Assert
            Assert.IsTrue(result.IsSuccess);
            Assert.IsNotNull(result.Value);
            Assert.AreEqual("SW-CORE-01", result.Value.DeviceName);
            Assert.AreEqual("Cisco Catalyst 3850 24 Port PoE", result.Value.Description);
            Assert.AreEqual(2, result.Value.Interfaces.Count);

            var port1 = result.Value.Interfaces.Find(i => i.Index == 1);
            Assert.IsNotNull(port1);
            Assert.AreEqual("GigabitEthernet1/0/1", port1.Name);
            Assert.AreEqual("Up", port1.AdminStatus);
            Assert.AreEqual("Up", port1.OperStatus);
            Assert.AreEqual(1000000000, port1.SpeedBits);

            var port2 = result.Value.Interfaces.Find(i => i.Index == 2);
            Assert.IsNotNull(port2);
            Assert.AreEqual("GigabitEthernet1/0/2", port2.Name);
            Assert.AreEqual("Down", port2.OperStatus);
        }

        [Test]
        public void DynamicStrategy_ShouldAllowRuntimeCustomMappingWithoutSubclassing()
        {
            // Custom domain DTO
            var customStrategy = new DynamicSnmpStrategy<string>("UpsBatteryStrategy")
                .WithPriority(100)
                .WhenSysDescrContains("Smart-UPS")
                .AddScalar("1.3.6.1.4.1.318.1.1.1.2.2.1.0") // Battery Capacity
                .Map(ctx =>
                {
                    var cap = ctx.GetScalar("1.3.6.1.4.1.318.1.1.1.2.2.1.0", "fallback.oid");
                    return $"Device: {ctx.SysName} | Battery: {cap}%";
                });

            string getErr = "";
            var mockScalars = new Dictionary<string, string>
            {
                { SnmpStrategyEngine<string>.OidSysDescr, "APC Smart-UPS RT 5000 XL" },
                { SnmpStrategyEngine<string>.OidSysObjectId, "1.3.6.1.4.1.318.1.3.4.5" },
                { SnmpStrategyEngine<string>.OidSysName, "UPS-DATA-CENTER-01" },
                { "1.3.6.1.4.1.318.1.1.1.2.2.1.0", "98" }
            };

            _mockSnmp.Setup(s => s.Get(
                It.IsAny<string>(), It.IsAny<string>(), It.IsAny<int>(), It.IsAny<int>(),
                It.IsAny<List<string>>(), out getErr, It.IsAny<string>(), It.IsAny<string>(),
                It.IsAny<string>(), It.IsAny<string>(), It.IsAny<int>(), It.IsAny<bool>(),
                It.IsAny<string>(), It.IsAny<string>()
            )).Returns(mockScalars);

            var registry = new SnmpStrategyRegistry<string>();
            registry.Register(customStrategy);

            var engine = new SnmpStrategyEngine<string>(_mockSnmp.Object, registry);

            // Act
            var result = engine.Execute(new SnmpTarget { Host = "10.0.0.50" });

            // Assert
            Assert.IsTrue(result.IsSuccess);
            Assert.AreEqual("Device: UPS-DATA-CENTER-01 | Battery: 98%", result.Value);
        }

        [Test]
        public void Execute_WithFirewallStrategies_ResolvesAndMapsFortinetSuccessfully()
        {
            // Arrange
            string getErr = "";
            var mockScalars = new Dictionary<string, string>
            {
                { SnmpStrategyEngine<FirewallMetrics>.OidSysDescr, "FortiGate-100F v7.0.5,build0304" },
                { SnmpStrategyEngine<FirewallMetrics>.OidSysObjectId, "1.3.6.1.4.1.12356.101.1.1000" },
                { SnmpStrategyEngine<FirewallMetrics>.OidSysName, "FW-PERIMETER-01" },
                { SnmpStrategyEngine<FirewallMetrics>.OidSysUpTime, "8640000" },
                { "1.3.6.1.4.1.12356.101.4.1.3.0", "15" },    // CPU %
                { "1.3.6.1.4.1.12356.101.4.1.4.0", "42" },    // Mem %
                { "1.3.6.1.4.1.12356.101.4.1.8.0", "12500" }, // Sesiones activas
                { "1.3.6.1.4.1.12356.101.4.1.11.0", "340" },  // Tasa sesiones cps
                { "1.3.6.1.4.1.12356.101.13.2.1.1.2.1", "2" } // HA Active-Passive
            };

            _mockSnmp.Setup(s => s.Get(
                It.IsAny<string>(), It.IsAny<string>(), It.IsAny<int>(), It.IsAny<int>(),
                It.IsAny<List<string>>(), out getErr, It.IsAny<string>(), It.IsAny<string>(),
                It.IsAny<string>(), It.IsAny<string>(), It.IsAny<int>(), It.IsAny<bool>(),
                It.IsAny<string>(), It.IsAny<string>()
            )).Returns(mockScalars);

            string walkErr = "";
            _mockSnmp.Setup(s => s.Walk(
                It.IsAny<string>(), It.IsAny<string>(), It.IsAny<int>(), It.IsAny<int>(),
                It.Is<string>(o => o.Contains("12356.101.12.2.1.1.1")), out walkErr,
                It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(),
                It.IsAny<int>(), It.IsAny<bool>(), It.IsAny<string>(), It.IsAny<string>()
            )).Returns(new Dictionary<string, string>
            {
                { "1.3.6.1.4.1.12356.101.12.2.1.1.1.1", "VPN-HQ" },
                { "1.3.6.1.4.1.12356.101.12.2.1.1.1.2", "VPN-BRANCH" }
            });

            var registry = FirewallStrategies.CreateDefaultRegistry();
            var engine = new SnmpStrategyEngine<FirewallMetrics>(_mockSnmp.Object, registry);

            // Act
            var result = engine.Execute(new SnmpTarget { Host = "192.168.1.1" });

            // Assert
            Assert.IsTrue(result.IsSuccess);
            Assert.IsNotNull(result.Value);
            Assert.AreEqual("FW-PERIMETER-01", result.Value.DeviceName);
            Assert.AreEqual(15.0, result.Value.CpuPercent);
            Assert.AreEqual(42.0, result.Value.MemoryPercent);
            Assert.AreEqual(12500, result.Value.ActiveSessions);
            Assert.AreEqual(340, result.Value.SessionRatePerSec);
            Assert.AreEqual("Active-Passive", result.Value.HaStatus);
            Assert.AreEqual(2, result.Value.VpnTunnelsUp);
        }
    }
}
