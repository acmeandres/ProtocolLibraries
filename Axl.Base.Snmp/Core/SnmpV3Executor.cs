using System;
using System.Collections.Generic;
using System.Net;
using Axl.Base.Models;
using SnmpSharpNet;

namespace Axl.Base.Snmp.Core
{
    public class SnmpV3Executor : ISnmpExecutor
    {
        public Dictionary<string, string> ExecuteGet(SnmpRequest request, out string error)
        {
            error = string.Empty;
            var r = new Dictionary<string, string>();

            if (string.IsNullOrEmpty(request.Username) || string.IsNullOrEmpty(request.AuthPassword) || string.IsNullOrEmpty(request.PrivPassword))
            {
                error = $"[ERROR(SNMP)] GET Version 3: User, password and privacy key are required [Ip: {request.Host}] [Port: {request.Port}]";
                return r;
            }

            try
            {
                var ipa = new IpAddress(request.Host);
                using (var target = new UdpTarget((IPAddress)ipa, request.Port, request.TimeoutMs, request.Retries))
                {
                    var param = new SecureAgentParameters();
                    if (!target.Discovery(param))
                    {
                        error = $"[ERROR(SNMP)] GET Version 3: Discovery failed [Ip: {request.Host}] [Port: {request.Port}]";
                        target.Close();
                        return r;
                    }

                    param.authPriv(
                        request.Username,
                        MapAuthDigest(request.AuthProtocol),
                        request.AuthPassword,
                        MapPrivProtocol(request.PrivProtocol),
                        request.PrivPassword
                    );

                    // If context is set in request, carry it in contextName
                    if (!string.IsNullOrEmpty(request.Context))
                    {
                        param.ContextName.Set(request.Context);
                    }

                    var pdu = new ScopedPdu(PduType.Get);
                    foreach (string o in request.Oids)
                    {
                        pdu.VbList.Add(o);
                    }

                    var result = (SnmpV3Packet)target.Request(pdu, param);
                    if (result != null)
                    {
                        if (result.ScopedPdu.ErrorStatus == 0)
                        {
                            foreach (Vb v in result.ScopedPdu.VbList)
                            {
                                string oidKey = v.Oid.ToString();
                                if (!r.ContainsKey(oidKey))
                                    r.Add(oidKey, v.Value.ToString());
                            }
                        }
                        else
                        {
                            error = $"[ERROR(SNMP)] GET Version 3: {SnmpError.ErrorMessage(result.ScopedPdu.ErrorStatus)} {result.ScopedPdu.ErrorStatus}: {result.ScopedPdu.ErrorIndex} [Ip: {request.Host}] [Port: {request.Port}]";
                        }
                    }
                    else
                    {
                        error = $"[ERROR(SNMP)] GET Version 3: No response received from SNMP agent [Ip: {request.Host}] [Port: {request.Port}]";
                    }
                    target.Close();
                }
            }
            catch (Exception ex)
            {
                error = $"[ERROR(SNMP)] GET Version 3: {ex.Message} [Ip: {request.Host}] [Port: {request.Port}]";
            }
            return r;
        }

        public Dictionary<string, string> ExecuteWalk(SnmpRequest request, out string error)
        {
            error = string.Empty;
            var r = new Dictionary<string, string>();

            if (string.IsNullOrEmpty(request.Username) || string.IsNullOrEmpty(request.AuthPassword) || string.IsNullOrEmpty(request.PrivPassword))
            {
                error = $"[ERROR(SNMP)] WALK Version 3: User, password and privacy key are required [Ip: {request.Host}] [Port: {request.Port}]";
                return r;
            }

            try
            {
                string rootStr = request.Oids.Count > 0 ? request.Oids[0] : "1.3.6.1.2.1.1";
                var ipa = new IpAddress(request.Host);
                using (var target = new UdpTarget((IPAddress)ipa, request.Port, request.TimeoutMs, request.Retries))
                {
                    var param = new SecureAgentParameters();
                    if (!target.Discovery(param))
                    {
                        error = $"[ERROR(SNMP)] WALK Version 3: Discovery failed [Ip: {request.Host}] [Port: {request.Port}]";
                        target.Close();
                        return r;
                    }

                    param.authPriv(
                        request.Username,
                        MapAuthDigest(request.AuthProtocol),
                        request.AuthPassword,
                        MapPrivProtocol(request.PrivProtocol),
                        request.PrivPassword
                    );

                    if (!string.IsNullOrEmpty(request.Context))
                    {
                        param.ContextName.Set(request.Context);
                    }

                    var rootOid = new Oid(rootStr);
                    var lastOid = (Oid)rootOid.Clone();
                    var pdu = new ScopedPdu(PduType.GetBulk)
                    {
                        NonRepeaters = request.NonRepeaters,
                        MaxRepetitions = request.MaxRepetitions
                    };

                    while (lastOid != null)
                    {
                        if (pdu.RequestId != 0) pdu.RequestId += 1;
                        pdu.VbList.Clear();
                        pdu.VbList.Add(lastOid);

                        var result = (SnmpV3Packet)target.Request(pdu, param);
                        if (result != null)
                        {
                            if (result.ScopedPdu.ErrorStatus != 0)
                            {
                                error = $"[ERROR(SNMP)] WALK Version 3: {result.ScopedPdu.ErrorStatus}({result.ScopedPdu.ErrorIndex}) [Ip: {request.Host}] [Port: {request.Port}]";
                                break;
                            }

                            foreach (Vb v in result.ScopedPdu.VbList)
                            {
                                if (v.Value.Type == SnmpConstants.SMI_ENDOFMIBVIEW)
                                {
                                    lastOid = null;
                                    break;
                                }

                                if (rootOid.IsRootOf(v.Oid))
                                {
                                    string oidKey = v.Oid.ToString();
                                    if (!r.ContainsKey(oidKey))
                                        r.Add(oidKey, v.Value.ToString());
                                    lastOid = v.Oid;
                                }
                                else
                                {
                                    lastOid = null;
                                }
                            }
                        }
                        else
                        {
                            error = $"[ERROR(SNMP)] WALK Version 3: No response received from SNMP agent [Ip: {request.Host}] [Port: {request.Port}]";
                            break;
                        }
                    }
                    target.Close();
                }
            }
            catch (Exception ex)
            {
                error = $"[ERROR(SNMP)] WALK Version 3: {ex.Message} [Ip: {request.Host}] [Port: {request.Port}]";
            }
            return r;
        }

        private static AuthenticationDigests MapAuthDigest(SnmpAuthProtocol proto)
        {
            switch (proto)
            {
                case SnmpAuthProtocol.MD5:
                    return AuthenticationDigests.MD5;
                case SnmpAuthProtocol.SHA1:
                default:
                    return AuthenticationDigests.SHA1;
            }
        }

        private static PrivacyProtocols MapPrivProtocol(SnmpPrivProtocol proto)
        {
            switch (proto)
            {
                case SnmpPrivProtocol.DES:
                    return PrivacyProtocols.DES;
                case SnmpPrivProtocol.AES192:
                    return PrivacyProtocols.AES192;
                case SnmpPrivProtocol.AES256:
                    return PrivacyProtocols.AES256;
                case SnmpPrivProtocol.AES128:
                default:
                    return PrivacyProtocols.AES128;
            }
        }
    }
}
