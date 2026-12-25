using System;
using Axl.Base.Ilo.Domain.Models;

namespace Axl.Base.Ilo.Domain.Models
{
    /// <summary>
    /// Fluent builder for constructing iLO telemetry acquisition queries.
    /// Provides built-in in-memory encryption for passwords and privacy keys.
    /// </summary>
    public class IloRequestBuilder
    {
        private readonly IloRequestConfig _config = new IloRequestConfig();

        public static IloRequestBuilder Create() => new IloRequestBuilder();

        public IloRequestBuilder WithDevice(string deviceId)
        {
            _config.DeviceId = deviceId;
            return this;
        }

        public IloRequestBuilder WithTarget(string ip, int port = 0)
        {
            _config.TargetIp = ip;
            _config.Port = port;
            return this;
        }

        public IloRequestBuilder WithTimeout(int timeoutMs)
        {
            _config.TimeoutMs = timeoutMs;
            return this;
        }

        /// <summary>
        /// Configures the request to query iLO via Redfish HTTPS REST API.
        /// </summary>
        public IloRequestBuilder ViaRedfish(string username, string password, int port = 443)
        {
            _config.Protocol = IloCommunicationProtocol.Redfish;
            _config.Username = username;
            _config.SetPassword(password);
            if (port > 0) _config.Port = port;
            return this;
        }

        /// <summary>
        /// Configures the request to query iLO via SNMP v1.
        /// </summary>
        public IloRequestBuilder ViaSnmpV1(string community = "public", int port = 161)
        {
            _config.Protocol = IloCommunicationProtocol.Snmp;
            _config.SnmpVersion = 1;
            _config.Community = community;
            _config.Port = port;
            return this;
        }

        /// <summary>
        /// Configures the request to query iLO via SNMP v2c.
        /// </summary>
        public IloRequestBuilder ViaSnmpV2c(string community = "public", int port = 161)
        {
            _config.Protocol = IloCommunicationProtocol.Snmp;
            _config.SnmpVersion = 2;
            _config.Community = community;
            _config.Port = port;
            return this;
        }

        /// <summary>
        /// Configures the request to query iLO via SNMP v3 with security credentials.
        /// </summary>
        public IloRequestBuilder ViaSnmpV3(
            string username, 
            string authPass, 
            string privPass = "", 
            string authProto = "SHA1", 
            string privProto = "AES128", 
            string context = "", 
            int port = 161)
        {
            _config.Protocol = IloCommunicationProtocol.Snmp;
            _config.SnmpVersion = 3;
            _config.Username = username;
            _config.SetPassword(authPass);
            _config.SetPrivacy(privPass);
            _config.AuthProtocol = authProto;
            _config.PrivProtocol = privProto;
            _config.Context = context;
            _config.Port = port;
            return this;
        }

        public IloRequestConfig Build()
        {
            if (string.IsNullOrEmpty(_config.TargetIp))
            {
                throw new InvalidOperationException("Target IP/Host is required to build an IloRequestConfig.");
            }

            if (string.IsNullOrEmpty(_config.DeviceId))
            {
                _config.DeviceId = _config.TargetIp;
            }

            return _config;
        }
    }
}
