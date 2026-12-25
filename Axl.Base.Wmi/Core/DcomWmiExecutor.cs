using System;
using System.Collections.Generic;
using System.Linq;
using System.Management;
using System.Net;
using System.Net.Sockets;
using Axl.Base.Models;

namespace Axl.Base.Wmi.Core
{
    /// <summary>
    /// Default DCOM/WMI executor based on System.Management.
    /// Safely differentiates local vs remote execution, packet privacy and disposal.
    /// </summary>
    public class DcomWmiExecutor : IWmiExecutor
    {
        private readonly List<string> _localIPs;

        public DcomWmiExecutor()
        {
            _localIPs = GetLocalIPs();
        }

        public List<Dictionary<string, string>> Execute(WmiRequest request, out string error)
        {
            error = string.Empty;
            var results = new List<Dictionary<string, string>>();

            if (request == null)
            {
                error = "WmiRequest cannot be null.";
                return results;
            }

            if (string.Equals(request.Username, "inhabilitado", StringComparison.OrdinalIgnoreCase))
            {
                error = "[OPERACION(WMI)] Usuario no configurado para " + request.Host;
                return results;
            }

            try
            {
                var options = CreateConnectionOptions(request);
                string host = (request.Port <= 0 || request.Port > 65535) ? request.Host : $"{request.Host}:{request.Port}";
                string scopePath = $@"\\{host}\{request.Namespace}";

                var scope = new ManagementScope(scopePath, options);
                scope.Connect();

                var query = new ObjectQuery(request.WqlQuery);

                using (var searcher = new ManagementObjectSearcher(scope, query))
                using (var collection = searcher.Get())
                {
                    foreach (ManagementObject obj in collection)
                    {
                        var row = new Dictionary<string, string>();

                        if (request.Properties != null && request.Properties.Count > 0)
                        {
                            foreach (var q in request.Properties)
                            {
                                try
                                {
                                    var val = obj[q.Value];
                                    row.Add(q.Key, val?.ToString().Trim() ?? string.Empty);
                                }
                                catch
                                {
                                    row.Add(q.Key, string.Empty);
                                }
                            }
                        }
                        else
                        {
                            // If no explicit properties specified, dump all available properties
                            foreach (PropertyData prop in obj.Properties)
                            {
                                try
                                {
                                    row.Add(prop.Name, prop.Value?.ToString().Trim() ?? string.Empty);
                                }
                                catch
                                {
                                    row.Add(prop.Name, string.Empty);
                                }
                            }
                        }

                        results.Add(row);
                        obj.Dispose();
                    }
                }
            }
            catch (Exception ex)
            {
                error = $"[ERROR(WMI)] Read en {request.Host}: {ex.Message}";
            }

            return results;
        }

        private ConnectionOptions CreateConnectionOptions(WmiRequest request)
        {
            string host = request.Host;
            if (IsLocal(host))
            {
                return new ConnectionOptions
                {
                    Timeout = TimeSpan.FromSeconds(request.TimeoutSec)
                };
            }

            return new ConnectionOptions
            {
                Username = request.Username,
                Password = request.Password,
                EnablePrivileges = true,
                Impersonation = ImpersonationLevel.Impersonate,
                Authentication = AuthenticationLevel.PacketPrivacy,
                Timeout = TimeSpan.FromSeconds(request.TimeoutSec)
            };
        }

        private bool IsLocal(string host)
        {
            if (string.IsNullOrEmpty(host)) return true;
            string clean = host.Trim().ToLowerInvariant();
            return clean == "localhost" || clean == "127.0.0.1" || clean == "::1" || _localIPs.Contains(clean);
        }

        private List<string> GetLocalIPs()
        {
            var ips = new List<string>();
            try
            {
                var host = Dns.GetHostEntry(Dns.GetHostName());
                ips.AddRange(host.AddressList
                    .Where(x => x.AddressFamily == AddressFamily.InterNetwork)
                    .Select(x => x.ToString().ToLowerInvariant()));
            }
            catch { }
            return ips;
        }
    }
}
