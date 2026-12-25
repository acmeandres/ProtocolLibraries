using System;
using Axl.Base.Models;

namespace Axl.Base.Common.Builders
{
    /// <summary>
    /// Fluent builder for constructing and configuring MQTT connections.
    /// Supports in-memory credential encryption, TLS, and Last Will and Testament (LWT).
    /// </summary>
    public class MqttClientBuilder
    {
        private readonly MqttClientConfig _config = new MqttClientConfig();

        public static MqttClientBuilder Create() => new MqttClientBuilder();

        public MqttClientBuilder WithBroker(string host, int port = 1883)
        {
            _config.Host = host ?? "localhost";
            _config.Port = port;
            return this;
        }

        public MqttClientBuilder WithClientId(string clientId)
        {
            _config.ClientId = clientId;
            return this;
        }

        public MqttClientBuilder WithCredentials(string username, string password)
        {
            _config.Username = username;
            _config.SetPassword(password);
            return this;
        }

        public MqttClientBuilder WithTls(bool allowUntrustedCertificates = true)
        {
            _config.UseTls = true;
            _config.AllowUntrustedCertificates = allowUntrustedCertificates;
            return this;
        }

        public MqttClientBuilder WithKeepAliveSeconds(int seconds)
        {
            _config.KeepAliveSeconds = Math.Max(5, seconds);
            return this;
        }

        public MqttClientBuilder WithCleanSession(bool cleanSession = true)
        {
            _config.CleanSession = cleanSession;
            return this;
        }

        public MqttClientBuilder WithQos(MqttQos qos)
        {
            _config.DefaultQos = qos;
            return this;
        }

        public MqttClientBuilder WithCompression(bool useCompression = true)
        {
            _config.UseCompression = useCompression;
            return this;
        }

        public MqttClientBuilder WithLastWill(string topic, string payload, bool retain = false, MqttQos qos = MqttQos.AtLeastOnce)
        {
            _config.LwtTopic = topic;
            _config.LwtPayload = payload;
            _config.LwtRetain = retain;
            _config.LwtQos = qos;
            return this;
        }

        public MqttClientBuilder UseEngine(MqttEngineType engineType)
        {
            _config.EngineType = engineType;
            return this;
        }

        public MqttClientConfig BuildConfiguration() => _config;
    }
}
