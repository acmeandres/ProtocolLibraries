using NUnit.Framework;
using Axl.Base.MqttNet.Services;
using Axl.Base.Interfaces;
using Axl.Base.Models;
using System;
using System.Threading.Tasks;

namespace Axl.Base.Tests
{
    [TestFixture]
    public class MqttNetServiceTests
    {
        private string _brokerUrl = "localhost";

        [Test]
        public void Constructor_ValidParams_ShouldInitialize()
        {
            var service = new MqttNetService(_brokerUrl);
            Assert.IsNotNull(service);
        }

        [Test]
        public async Task DisconnectAsync_WhenNotConnected_ShouldNotThrow()
        {
            var service = new MqttNetService(_brokerUrl);
            await service.DisconnectAsync();
            Assert.Pass();
        }

        [Test]
        public void Dispose_ShouldHandleRepetitiveCalls()
        {
            var service = new MqttNetService(_brokerUrl);
            service.Dispose();
            Assert.DoesNotThrow(() => service.Dispose());
        }

        [Test]
        public void IsConnected_ShouldBeFalseInitially()
        {
            var service = new MqttNetService(_brokerUrl);
            Assert.IsFalse(service.IsConnected);
        }

        [Test]
        public void Events_ShouldAllowSubscription()
        {
            var service = new MqttNetService(_brokerUrl);
            bool connectedCalled = false;
            bool disconnectedCalled = false;

            service.Connected += (s, e) => connectedCalled = true;
            service.Disconnected += (s, e) => disconnectedCalled = true;

            Assert.IsFalse(connectedCalled);
            Assert.IsFalse(disconnectedCalled);
        }

        [Test]
        public void MqttClientBuilder_BuildConfiguration_ShouldSetAllPropertiesAndEncryptPassword()
        {
            var config = Axl.Base.Common.Builders.MqttClientBuilder.Create()
                .WithBroker("broker.hivemq.com", 8883)
                .WithClientId("TestClient_01")
                .WithCredentials("userTest", "secretPassword123")
                .WithTls(true)
                .WithKeepAliveSeconds(30)
                .WithLastWill("status/disconnect", "OFFLINE", retain: true, qos: MqttQos.AtLeastOnce)
                .BuildConfiguration();

            Assert.AreEqual("broker.hivemq.com", config.Host);
            Assert.AreEqual(8883, config.Port);
            Assert.AreEqual("TestClient_01", config.ClientId);
            Assert.AreEqual("userTest", config.Username);
            Assert.AreEqual("secretPassword123", config.GetPassword());
            Assert.IsTrue(config.UseTls);
            Assert.AreEqual(30, config.KeepAliveSeconds);
            Assert.AreEqual("status/disconnect", config.LwtTopic);
            Assert.AreEqual("OFFLINE", config.LwtPayload);
            Assert.IsTrue(config.LwtRetain);
        }

        [Test]
        public void MqttServiceFactory_Create_ShouldInstantiateMqttServiceWithConfig()
        {
            var config = Axl.Base.Common.Builders.MqttClientBuilder.Create()
                .WithBroker("localhost", 1883)
                .WithClientId("FactoryClient")
                .BuildConfiguration();

            var service = Axl.Base.Common.Factories.MqttServiceFactory.Create(config);
            Assert.IsNotNull(service);
            Assert.IsFalse(service.IsConnected);
        }
    }
}

