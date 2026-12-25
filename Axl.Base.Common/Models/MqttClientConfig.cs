using System;
using Axl.Base.Models;
using Axl.Base.Statics;

namespace Axl.Base.Models
{
    public enum MqttEngineType
    {
        Auto = 0,
        MqttNet = 1,
        M2Mqtt = 2
    }

    /// <summary>
    /// Configuration parameter model for MQTT broker connection, authentication, and LWT.
    /// Stores passwords with in-memory encryption via MachineInfo.Hash(32).
    /// </summary>
    public class MqttClientConfig
    {
        public string Host { get; set; } = "localhost";
        public int Port { get; set; } = 1883;
        public string ClientId { get; set; } = string.Empty;
        public bool UseTls { get; set; } = false;
        public bool AllowUntrustedCertificates { get; set; } = true;
        public int KeepAliveSeconds { get; set; } = 60;
        public bool CleanSession { get; set; } = true;

        public MqttQos DefaultQos { get; set; } = MqttQos.AtLeastOnce;
        public bool UseCompression { get; set; } = false;
        public MqttEngineType EngineType { get; set; } = MqttEngineType.Auto;

        // Credentials
        public string Username { get; set; } = string.Empty;
        private string _encryptedPassword = string.Empty;

        // Last Will and Testament (LWT)
        public string LwtTopic { get; set; } = string.Empty;
        public string LwtPayload { get; set; } = string.Empty;
        public bool LwtRetain { get; set; } = false;
        public MqttQos LwtQos { get; set; } = MqttQos.AtLeastOnce;

        public void SetPassword(string password)
        {
            if (string.IsNullOrEmpty(password))
            {
                _encryptedPassword = string.Empty;
                return;
            }

            try
            {
                _encryptedPassword = Encryption.Encrypt(password, MachineInfo.Hash(32));
            }
            catch
            {
                _encryptedPassword = password;
            }
        }

        public string GetPassword()
        {
            if (string.IsNullOrEmpty(_encryptedPassword)) return string.Empty;

            try
            {
                return Encryption.Decrypt(_encryptedPassword, MachineInfo.Hash(32));
            }
            catch
            {
                return _encryptedPassword;
            }
        }
    }
}
