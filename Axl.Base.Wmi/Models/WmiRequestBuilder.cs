using System;
using System.Collections.Generic;
using System.Linq;

namespace Axl.Base.Models
{
    /// <summary>
    /// Fluent builder for constructing strongly-typed, validated <see cref="WmiRequest"/> instances.
    /// Supports direct WQL queries or fluent programmatic query composition.
    /// </summary>
    public class WmiRequestBuilder
    {
        private string _deviceId = "wmi_device";
        private string _host = "127.0.0.1";
        private int _port = 0;
        private string _namespace = @"root\cimv2";
        private string _username = string.Empty;
        private string _password = string.Empty;
        private string _wqlQuery = string.Empty;
        private readonly Dictionary<string, string> _properties = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        private string _className = string.Empty;
        private string _whereClause = string.Empty;
        private int _timeoutSec = 15;

        public static WmiRequestBuilder Create() => new WmiRequestBuilder();

        public WmiRequestBuilder WithDevice(string deviceId)
        {
            if (!string.IsNullOrEmpty(deviceId)) _deviceId = deviceId.Trim();
            return this;
        }

        public WmiRequestBuilder WithTarget(string host, int port = 0)
        {
            if (!string.IsNullOrEmpty(host)) _host = host.Trim();
            if (port > 0) _port = port;
            return this;
        }

        public WmiRequestBuilder WithCredentials(string username, string password)
        {
            _username = username?.Trim() ?? string.Empty;
            _password = password ?? string.Empty;
            return this;
        }

        public WmiRequestBuilder WithNamespace(string ns)
        {
            if (!string.IsNullOrEmpty(ns)) _namespace = ns.Trim();
            return this;
        }

        public WmiRequestBuilder WithTimeout(int timeoutSec)
        {
            if (timeoutSec > 0) _timeoutSec = timeoutSec;
            return this;
        }

        /// <summary>
        /// Sets a raw WQL query string (e.g. "SELECT Caption, Version FROM Win32_OperatingSystem WHERE ...").
        /// Automatically extracts requested properties if possible.
        /// </summary>
        public WmiRequestBuilder WithRawQuery(string wqlQuery)
        {
            _wqlQuery = wqlQuery?.Trim() ?? string.Empty;
            ParseRawQuery(_wqlQuery);
            return this;
        }

        public WmiRequestBuilder FromClass(string className)
        {
            if (!string.IsNullOrEmpty(className)) _className = className.Trim();
            return this;
        }

        public WmiRequestBuilder Select(string propertyName, string alias = null)
        {
            if (!string.IsNullOrEmpty(propertyName))
            {
                string key = string.IsNullOrEmpty(alias) ? propertyName.Trim() : alias.Trim();
                _properties[key] = propertyName.Trim();
            }
            return this;
        }

        public WmiRequestBuilder Select(IEnumerable<string> propertyNames)
        {
            if (propertyNames != null)
            {
                foreach (var prop in propertyNames)
                {
                    if (!string.IsNullOrEmpty(prop))
                    {
                        var trimmed = prop.Trim();
                        _properties[trimmed] = trimmed;
                    }
                }
            }
            return this;
        }

        public WmiRequestBuilder Where(string whereClause)
        {
            _whereClause = whereClause?.Trim() ?? string.Empty;
            return this;
        }

        public WmiRequest Build()
        {
            if (string.IsNullOrEmpty(_host))
                throw new ArgumentException("Target host/IP cannot be empty.", nameof(_host));

            string finalWql = _wqlQuery;
            if (string.IsNullOrEmpty(finalWql))
            {
                if (string.IsNullOrEmpty(_className))
                    throw new InvalidOperationException("WMI target class or raw WQL query must be specified.");

                string fieldList = _properties.Count > 0
                    ? string.Join(", ", _properties.Values.Distinct().ToArray())
                    : "*";

                finalWql = $"SELECT {fieldList} FROM {_className}";
                if (!string.IsNullOrEmpty(_whereClause))
                {
                    string wherePrefix = _whereClause.StartsWith("WHERE ", StringComparison.OrdinalIgnoreCase) ? "" : "WHERE ";
                    finalWql += $" {wherePrefix}{_whereClause}";
                }
            }

            return new WmiRequest
            {
                DeviceId = _deviceId,
                Host = _host,
                Port = _port,
                Namespace = _namespace,
                Username = _username,
                Password = _password,
                WqlQuery = finalWql,
                Properties = new Dictionary<string, string>(_properties),
                TimeoutSec = _timeoutSec
            };
        }

        private void ParseRawQuery(string query)
        {
            if (string.IsNullOrEmpty(query)) return;

            var fromIdx = query.IndexOf(" FROM ", StringComparison.OrdinalIgnoreCase);
            if (fromIdx > 0)
            {
                var selectPart = query.Substring(0, fromIdx).Trim();
                if (selectPart.StartsWith("SELECT ", StringComparison.OrdinalIgnoreCase))
                {
                    selectPart = selectPart.Substring(7).Trim();
                }

                var fields = selectPart.Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries);
                foreach (var f in fields)
                {
                    var cleanField = f.Trim();
                    if (!string.IsNullOrEmpty(cleanField) && cleanField != "*")
                    {
                        _properties[cleanField] = cleanField;
                    }
                }
            }
        }
    }
}
