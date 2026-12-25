using System;
using Axl.Base.Statics;

namespace Axl.Base.Ilo.Domain.Models
{
    /// <summary>
    /// Configuration parameter model for iLO telemetry acquisition queries.
    /// Stores credentials with in-memory encryption.
    /// </summary>
    public class IloRequestConfig
    {
        public string DeviceId { get; set; } = string.Empty;
        public string TargetIp { get; set; } = string.Empty;
        public int Port { get; set; } = 0;
        public int TimeoutMs { get; set; } = 3000;
        public IloCommunicationProtocol Protocol { get; set; } = IloCommunicationProtocol.Redfish;

        // Credentials & Tokens (Encrypted in memory)
        public string Username { get; set; } = string.Empty;
        private string _encryptedPassword = string.Empty;

        // SNMP Specifics
        public int SnmpVersion { get; set; } = 3;
        private string _encryptedPrivacy = string.Empty;
        public string Community { get; set; } = string.Empty;
        public string Context { get; set; } = string.Empty;
        public string AuthProtocol { get; set; } = "SHA1";
        public string PrivProtocol { get; set; } = "AES128";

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

        public void SetPrivacy(string privacy)
        {
            if (string.IsNullOrEmpty(privacy))
            {
                _encryptedPrivacy = string.Empty;
                return;
            }
            try
            {
                _encryptedPrivacy = Encryption.Encrypt(privacy, MachineInfo.Hash(32));
            }
            catch
            {
                _encryptedPrivacy = privacy;
            }
        }

        public string GetPrivacy()
        {
            if (string.IsNullOrEmpty(_encryptedPrivacy)) return string.Empty;
            try
            {
                return Encryption.Decrypt(_encryptedPrivacy, MachineInfo.Hash(32));
            }
            catch
            {
                return _encryptedPrivacy;
            }
        }
    }
}
