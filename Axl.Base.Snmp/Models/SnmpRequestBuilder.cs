using System;
using System.Collections.Generic;
using System.Linq;

namespace Axl.Base.Models
{
    /// <summary>
    /// Fluent builder for constructing strongly-typed, validated <see cref="SnmpRequest"/> instances.
    /// </summary>
    public class SnmpRequestBuilder
    {
        private string _deviceId = "snmp_device";
        private string _host = "127.0.0.1";
        private int _port = 161;
        private SnmpVersionType _version = SnmpVersionType.V2c;
        private SnmpOperationType _operation = SnmpOperationType.Get;
        private readonly List<string> _oids = new List<string>();
        private string _community = "public";
        private string _context = string.Empty;
        private string _username = string.Empty;
        private string _authPassword = string.Empty;
        private string _privPassword = string.Empty;
        private SnmpAuthProtocol _authProtocol = SnmpAuthProtocol.SHA1;
        private SnmpPrivProtocol _privProtocol = SnmpPrivProtocol.AES128;
        private int _timeoutMs = 1500;
        private int _retries = 3;
        private int _nonRepeaters = 0;
        private int _maxRepetitions = 5;
        private bool _demo = false;

        public static SnmpRequestBuilder Create() => new SnmpRequestBuilder();

        public SnmpRequestBuilder WithDevice(string deviceId)
        {
            if (!string.IsNullOrEmpty(deviceId)) _deviceId = deviceId.Trim();
            return this;
        }

        public SnmpRequestBuilder WithTarget(string host, int port = 161)
        {
            if (!string.IsNullOrEmpty(host)) _host = host.Trim();
            if (port > 0) _port = port;
            return this;
        }

        public SnmpRequestBuilder WithTimeout(int timeoutMs, int retries = 3)
        {
            if (timeoutMs > 0) _timeoutMs = timeoutMs;
            if (retries >= 0) _retries = retries;
            return this;
        }

        public SnmpRequestBuilder WithVersion1(string community = "public")
        {
            _version = SnmpVersionType.V1;
            _community = string.IsNullOrEmpty(community) ? "public" : community.Trim();
            return this;
        }

        public SnmpRequestBuilder WithVersion2c(string community = "public")
        {
            _version = SnmpVersionType.V2c;
            _community = string.IsNullOrEmpty(community) ? "public" : community.Trim();
            return this;
        }

        public SnmpRequestBuilder WithVersion3(
            string username,
            string authPassword = "",
            string privPassword = "",
            SnmpAuthProtocol authProtocol = SnmpAuthProtocol.SHA1,
            SnmpPrivProtocol privProtocol = SnmpPrivProtocol.AES128,
            string context = "")
        {
            _version = SnmpVersionType.V3;
            _username = username?.Trim() ?? string.Empty;
            _authPassword = authPassword ?? string.Empty;
            _privPassword = privPassword ?? string.Empty;
            _authProtocol = authProtocol;
            _privProtocol = privProtocol;
            _context = context?.Trim() ?? string.Empty;
            return this;
        }

        public SnmpRequestBuilder WithVersion3(
            string username,
            string authPassword,
            string privPassword,
            string authProtocol,
            string privProtocol,
            string context = "")
        {
            return WithVersion3(
                username,
                authPassword,
                privPassword,
                ParseAuthProtocol(authProtocol),
                ParsePrivProtocol(privProtocol),
                context
            );
        }

        public SnmpRequestBuilder ForGet(params string[] oids)
        {
            _operation = SnmpOperationType.Get;
            if (oids != null && oids.Length > 0)
            {
                _oids.Clear();
                foreach (var oid in oids)
                {
                    if (!string.IsNullOrEmpty(oid)) _oids.Add(oid.Trim());
                }
            }
            return this;
        }

        public SnmpRequestBuilder ForGet(IEnumerable<string> oids)
        {
            _operation = SnmpOperationType.Get;
            if (oids != null)
            {
                _oids.Clear();
                foreach (var oid in oids)
                {
                    if (!string.IsNullOrEmpty(oid)) _oids.Add(oid.Trim());
                }
            }
            return this;
        }

        public SnmpRequestBuilder ForWalk(string rootOid)
        {
            _operation = SnmpOperationType.Walk;
            _oids.Clear();
            if (!string.IsNullOrEmpty(rootOid)) _oids.Add(rootOid.Trim());
            return this;
        }

        public SnmpRequestBuilder WithBulkParameters(int nonRepeaters, int maxRepetitions)
        {
            _nonRepeaters = Math.Max(0, nonRepeaters);
            _maxRepetitions = Math.Max(1, maxRepetitions);
            return this;
        }

        public SnmpRequestBuilder WithDemo(bool demo = true)
        {
            _demo = demo;
            return this;
        }

        public SnmpRequest Build()
        {
            if (string.IsNullOrEmpty(_host))
                throw new ArgumentException("SNMP Target host/IP is required.", nameof(_host));

            if (_oids.Count == 0)
            {
                if (_operation == SnmpOperationType.Walk)
                    _oids.Add("1.3.6.1.2.1.1"); // Default MIB-II system root
                else
                    throw new ArgumentException("At least one OID is required for SNMP Get operation.", nameof(_oids));
            }

            return new SnmpRequest
            {
                DeviceId = _deviceId,
                Host = _host,
                Port = _port,
                Version = _version,
                Operation = _operation,
                Oids = new List<string>(_oids),
                Community = _community,
                Context = _context,
                Username = _username,
                AuthPassword = _authPassword,
                PrivPassword = _privPassword,
                AuthProtocol = _authProtocol,
                PrivProtocol = _privProtocol,
                TimeoutMs = _timeoutMs,
                Retries = _retries,
                NonRepeaters = _nonRepeaters,
                MaxRepetitions = _maxRepetitions,
                Demo = _demo
            };
        }

        public static SnmpAuthProtocol ParseAuthProtocol(string proto)
        {
            var p = (proto ?? "").Trim().ToUpperInvariant();
            if (p == "MD5") return SnmpAuthProtocol.MD5;
            if (p == "NONE") return SnmpAuthProtocol.None;
            return SnmpAuthProtocol.SHA1;
        }

        public static SnmpPrivProtocol ParsePrivProtocol(string proto)
        {
            var p = (proto ?? "").Trim().ToUpperInvariant();
            if (p == "DES") return SnmpPrivProtocol.DES;
            if (p == "AES192") return SnmpPrivProtocol.AES192;
            if (p == "AES256") return SnmpPrivProtocol.AES256;
            if (p == "NONE") return SnmpPrivProtocol.None;
            return SnmpPrivProtocol.AES128;
        }
    }
}
