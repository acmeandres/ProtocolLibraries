using System;
using System.Collections.Generic;
using System.Net;
using Axl.Base.Models;
using SnmpSharpNet;

namespace Axl.Base.Snmp.Core
{
    public class SnmpV2Executor : ISnmpExecutor
    {
        public Dictionary<string, string> ExecuteGet(SnmpRequest request, out string error)
        {
            error = string.Empty;
            var r = new Dictionary<string, string>();
            try
            {
                var community = new OctetString(request.Community);
                var param = new AgentParameters(community) { Version = SnmpVersion.Ver2 };
                var agent = new IpAddress(request.Host);
                using (var target = new UdpTarget((IPAddress)agent, request.Port, request.TimeoutMs, request.Retries))
                {
                    var pdu = new Pdu(PduType.Get);
                    foreach (string o in request.Oids)
                    {
                        pdu.VbList.Add(o);
                    }

                    var result = (SnmpV2Packet)target.Request(pdu, param);
                    if (result != null)
                    {
                        if (result.Pdu.ErrorStatus != 0)
                        {
                            error = $"[ERROR(SNMP)] GET Version 2: {result.Pdu.ErrorStatus}({result.Pdu.ErrorIndex}) [Ip: {request.Host}] [Port: {request.Port}]";
                        }
                        else
                        {
                            foreach (Vb v in result.Pdu.VbList)
                            {
                                string oidKey = v.Oid.ToString();
                                if (!r.ContainsKey(oidKey))
                                    r.Add(oidKey, v.Value.ToString());
                            }
                        }
                    }
                    else
                    {
                        error = $"[ERROR(SNMP)] GET Version 2: No response received from SNMP agent [Ip: {request.Host}] [Port: {request.Port}]";
                    }
                    target.Close();
                }
            }
            catch (Exception ex)
            {
                error = $"[ERROR(SNMP)] GET Version 2: {ex.Message} [Ip: {request.Host}] [Port: {request.Port}]";
            }
            return r;
        }

        public Dictionary<string, string> ExecuteWalk(SnmpRequest request, out string error)
        {
            error = string.Empty;
            var r = new Dictionary<string, string>();
            try
            {
                string rootStr = request.Oids.Count > 0 ? request.Oids[0] : "1.3.6.1.2.1.1";
                var community = new OctetString(request.Community);
                var param = new AgentParameters(community) { Version = SnmpVersion.Ver2 };
                var agent = new IpAddress(request.Host);
                using (var target = new UdpTarget((IPAddress)agent, request.Port, request.TimeoutMs, request.Retries))
                {
                    var rootOid = new Oid(rootStr);
                    var lastOid = (Oid)rootOid.Clone();
                    var pdu = new Pdu(PduType.GetBulk)
                    {
                        NonRepeaters = request.NonRepeaters,
                        MaxRepetitions = request.MaxRepetitions
                    };

                    while (lastOid != null)
                    {
                        if (pdu.RequestId != 0) pdu.RequestId += 1;
                        pdu.VbList.Clear();
                        pdu.VbList.Add(lastOid);

                        var result = (SnmpV2Packet)target.Request(pdu, param);
                        if (result != null)
                        {
                            if (result.Pdu.ErrorStatus != 0)
                            {
                                error = $"[ERROR(SNMP)] WALK Version 2: {result.Pdu.ErrorStatus}({result.Pdu.ErrorIndex}) [Ip: {request.Host}] [Port: {request.Port}]";
                                break;
                            }

                            foreach (Vb v in result.Pdu.VbList)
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
                            error = $"[ERROR(SNMP)] WALK Version 2: No response received from SNMP agent [Ip: {request.Host}] [Port: {request.Port}]";
                            break;
                        }
                    }
                    target.Close();
                }
            }
            catch (Exception ex)
            {
                error = $"[ERROR(SNMP)] WALK Version 2: {ex.Message} [Ip: {request.Host}] [Port: {request.Port}]";
            }
            return r;
        }
    }
}
