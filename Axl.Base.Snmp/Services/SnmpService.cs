using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Axl.Base.Interfaces;
using Axl.Base.Models;
using Axl.Base.Snmp.Core;
using Axl.Base.Statics;

namespace Axl.Base.Snmp.Services
{
    /// <summary>
    /// Thread-safe SNMP Service with support for Builder + Factory pattern,
    /// traffic concurrency control, and backward compatibility.
    /// </summary>
    public class SnmpService : ISnmpService
    {
        private readonly int _delayms = 5;
        private readonly Dictionary<int, ifTypeEl> _ifTypeDefinitions;
        private readonly ISnmpExecutorFactory _executorFactory;

        public SnmpService(ISnmpExecutorFactory executorFactory = null)
        {
            _executorFactory = executorFactory ?? new SnmpExecutorFactory();
            _ifTypeDefinitions = LoadIfTypes();
        }

        #region --- Modern Builder + Factory Execution ---

        public Dictionary<string, string> Execute(SnmpRequest request, out string error)
        {
            if (request == null) throw new ArgumentNullException(nameof(request));
            error = string.Empty;

            if (request.Demo)
            {
                request.Host = "192.168.86.27";
                request.Community = request.Version == SnmpVersionType.V3 ? "EPSON" : "public";
                request.Username = "axl";
                request.AuthPassword = "16845008Af";
                request.PrivPassword = "16845008Af";
            }

            bool lockAcquired = TrafficControl.StartExclusiveHeavy(request.DeviceId);
            try
            {
                if (!lockAcquired)
                {
                    error = $"[BLOCK] Equip {request.DeviceId} isn't responding. Lock timeout.";
                    return new Dictionary<string, string>();
                }

                var executor = _executorFactory.GetExecutor(request.Version);
                if (request.Operation == SnmpOperationType.Walk)
                {
                    return executor.ExecuteWalk(request, out error);
                }
                else
                {
                    return executor.ExecuteGet(request, out error);
                }
            }
            catch (Exception ex)
            {
                error = $"[ERROR(SNMP)] Execution failed: {ex.Message}";
                return new Dictionary<string, string>();
            }
            finally
            {
                if (lockAcquired)
                {
                    Thread.Sleep(_delayms);
                    TrafficControl.StopExclusiveHeavy(request.DeviceId);
                }
            }
        }

        public Task<Result<Dictionary<string, string>>> ExecuteAsync(SnmpRequest request, CancellationToken cancellationToken = default)
        {
            return Task.Factory.StartNew(() =>
            {
                cancellationToken.ThrowIfCancellationRequested();
                string error;
                var data = Execute(request, out error);
                cancellationToken.ThrowIfCancellationRequested();

                if (!string.IsNullOrEmpty(error))
                {
                    return Result<Dictionary<string, string>>.Failure(error);
                }
                return Result<Dictionary<string, string>>.Success(data);
            }, cancellationToken);
        }

        #endregion

        #region --- Legacy Methods (ISnmpService Implementation via Builder) ---

        public Dictionary<string, string> Get(
            string deviceId,
            string ip,
            int port,
            int version,
            List<string> oids,
            out string error,
            string comm = "public",
            string user = "",
            string password = "",
            string privacy = "",
            int to = 500,
            bool demo = false,
            string authProto = "SHA1",
            string privProto = "AES128")
        {
            var reqBuilder = SnmpRequestBuilder.Create()
                .WithDevice(deviceId)
                .WithTarget(ip, port)
                .WithTimeout(to)
                .WithDemo(demo)
                .ForGet(oids);

            if (version == 1)
            {
                reqBuilder.WithVersion1(comm);
            }
            else if (version == 2)
            {
                reqBuilder.WithVersion2c(comm);
            }
            else if (version == 3)
            {
                reqBuilder.WithVersion3(user, password, privacy, authProto, privProto, comm);
            }
            else
            {
                error = "Version no soportada";
                return new Dictionary<string, string>();
            }

            var request = reqBuilder.Build();
            return Execute(request, out error);
        }

        public Dictionary<string, string> Walk(
            string deviceId,
            string ip,
            int port,
            int version,
            string oid,
            out string error,
            string comm = "public",
            string user = "",
            string password = "",
            string privacy = "",
            int to = 500,
            bool demo = false,
            string authProto = "SHA1",
            string privProto = "AES128")
        {
            var reqBuilder = SnmpRequestBuilder.Create()
                .WithDevice(deviceId)
                .WithTarget(ip, port)
                .WithTimeout(to)
                .WithDemo(demo)
                .ForWalk(oid);

            if (version == 1)
            {
                reqBuilder.WithVersion1(comm);
            }
            else if (version == 2)
            {
                reqBuilder.WithVersion2c(comm);
            }
            else if (version == 3)
            {
                reqBuilder.WithVersion3(user, password, privacy, authProto, privProto, comm);
            }
            else
            {
                error = "Version no soportada";
                return new Dictionary<string, string>();
            }

            var request = reqBuilder.Build();
            return Execute(request, out error);
        }

        public Dictionary<int, int> InterpretIfTypes(Dictionary<string, string> datas, out Dictionary<int, ifTypeEl> dict)
        {
            dict = _ifTypeDefinitions;
            var results = new Dictionary<int, int>();
            if (datas == null) return results;

            foreach (var d in datas)
            {
                if (d.Key != null && d.Key.Contains("1.3.6.1.2.1.2.2.1.3"))
                {
                    var parts = d.Key.Split('.');
                    int prt, val;
                    if (int.TryParse(parts[parts.Length - 1], out prt) && int.TryParse(d.Value, out val))
                    {
                        if (_ifTypeDefinitions.ContainsKey(val) && !results.ContainsKey(prt))
                            results.Add(prt, val);
                    }
                }
            }
            return results;
        }

        #endregion

        #region --- Definitions MIB ---

        private Dictionary<int, ifTypeEl> LoadIfTypes() => new Dictionary<int, ifTypeEl>()
        {
            { 1, new ifTypeEl() { Nombre = "other", Tipo = "Varios", Descripcion = "Puede abarcar tecnologías propietarias, experimentales o simplemente aquellas que no han sido estandarizadas." } },
            { 2, new ifTypeEl() { Nombre = "regular1822", Tipo = "RFC1822", Descripcion = "Se refiere a la interfaz de una red ARPANET basada en la especificación RFC 1822." } },
            { 3, new ifTypeEl() { Nombre = "hdh1822", Tipo = "Host-to-Destination Header", Descripcion = "Interfaces HDH (Host-to-Destination Header) de redes ARPANET." } },
            { 4, new ifTypeEl() { Nombre = "ddn-x25", Tipo = "DDNX25", Descripcion = "Interfaz para redes DDN (Defense Data Network) que utilizaban el protocolo X.25." } },
            { 5, new ifTypeEl() { Nombre = "rfc877-x25", Tipo = "RFC877", Descripcion = "Interfaz para redes X.25 que cumplen con la especificación RFC 877." } },
            { 6, new ifTypeEl() { Nombre = "ethernet-csmacd", Tipo = "Fisico", Descripcion = "Interfaz Ethernet (CSMA/CD, lo más común). Casi cualquier puerto Ethernet estándar (10BASE-T, 100BASE-TX, Gigabit Ethernet, etc.) caerá bajo este tipo." } },
            { 7, new ifTypeEl() { Nombre = "iso88023-csmacd", Tipo = "Fisico", Descripcion = "Implementación de Ethernet según el estándar ISO 8802.3." } },
            { 8, new ifTypeEl() { Nombre = "iso88024-tokenbus", Tipo = "TokenBus", Descripcion = "Interfaz para redes Token Bus, un tipo de red de área local que utilizaba un esquema de paso de testigo." } },
            { 9, new ifTypeEl() { Nombre = "iso88025-tokenring", Tipo = "TokenRing", Descripcion = "Interfaz para redes Token Ring, otro tipo de red de área local que utilizaba un esquema de paso de testigo en una topología de anillo." } },
            { 10, new ifTypeEl() { Nombre = "iso88026-man", Tipo = "MAN", Descripcion = "Interfaz para redes MAN (Metropolitan Area Network) basadas en el estándar ISO 8802.6." } },
            { 11, new ifTypeEl() { Nombre = "starlan", Tipo = "StarLAN", Descripcion = "Interfaz para redes StarLAN, una implementación temprana de Ethernet que utilizaba topología de estrella." } },
            { 12, new ifTypeEl() { Nombre = "proteon-10nbit", Tipo = "Proteon10Mbps", Descripcion = "Interfaz para redes Proteon de 10 Mbps." } },
            { 13, new ifTypeEl() { Nombre = "proteon-80mbit", Tipo = "Proteon80Mbps", Descripcion = "Interfaz para redes Proteon de 80 Mbps." } },
            { 14, new ifTypeEl() { Nombre = "hyperchannel", Tipo = "Hyperchannel", Descripcion = "Interfaz para redes Hyperchannel, una tecnología de red de alta velocidad utilizada en supercomputadoras." } },
            { 15, new ifTypeEl() { Nombre = "fddi", Tipo = "Fibra", Descripcion = "Interfaz para redes FDDI (Fiber Distributed Data Interface), una tecnología de red de área local que utilizaba fibra óptica." } },
            { 16, new ifTypeEl() { Nombre = "lapb", Tipo = "LAPB", Descripcion = "Interfaz para conexiones LAPB (Link Access Procedure Balanced), un protocolo de enlace de datos utilizado en X.25." } },
            { 17, new ifTypeEl() { Nombre = "sdlc", Tipo = "SDLC", Descripcion = "Interfaz para conexiones SDLC (Synchronous Data Link Control), un protocolo de enlace de datos desarrollado por IBM." } },
            { 18, new ifTypeEl() { Nombre = "ds1", Tipo = "DS1", Descripcion = "Interfaz para líneas DS1 (Digital Signal 1), una línea telefónica digital de 1.544 Mbps." } },
            { 19, new ifTypeEl() { Nombre = "e1", Tipo = "E1", Descripcion = "Interfaz para líneas E1, una línea telefónica digital de 2.048 Mbps, utilizada en Europa." } },
            { 20, new ifTypeEl() { Nombre = "basicisdn", Tipo = "BasicISDN", Descripcion = "Interfaz para ISDN básico (Integrated Services Digital Network), un servicio telefónico digital que proporcionaba canales de voz y datos." } },
            { 21, new ifTypeEl() { Nombre = "primaryisdn", Tipo = "PrimaryISDN", Descripcion = "Interfaz para ISDN primario, una versión de mayor capacidad de ISDN básico." } },
            { 22, new ifTypeEl() { Nombre = "proppointtopointserial", Tipo = "PointToPointSerial", Descripcion = "Interfaz para conexiones seriales punto a punto propietarias." } },
            { 23, new ifTypeEl() { Nombre = "ppp", Tipo = "PPP", Descripcion = "Interfaz para PPP (Point-to-Point Protocol), un protocolo de enlace de datos utilizado para conexiones directas entre dos nodos." } },
            { 24, new ifTypeEl() { Nombre = "softwareloopback", Tipo = "Loopback", Descripcion = "Interfaz de loopback (virtual, usada para pruebas y direccionamiento interno)." } },
            { 25, new ifTypeEl() { Nombre = "eon", Tipo = "EON", Descripcion = "No tiene un uso muy extendido, era parte de una tecnología de redes de comunicaciones, hoy en día es obsoleto." } },
            { 26, new ifTypeEl() { Nombre = "ethernet-3mbit", Tipo = "Fisico", Descripcion = "Una versión más antigua de ethernet, que trabaja a una velocidad de 3 megabits por segundo, hoy en día es obsoleta." } },
            { 27, new ifTypeEl() { Nombre = "nsip", Tipo = "NSIP", Descripcion = "Protocolo de internet nativo. No está muy extendido su uso en redes de datos actuales, y es de carácter experimental." } },
            { 28, new ifTypeEl() { Nombre = "slip", Tipo = "SLIP", Descripcion = "Protocolo de internet de línea serial, antecesor del protocolo ppp. Es un protocolo de conexión serial muy antiguo." } },
            { 29, new ifTypeEl() { Nombre = "ultra", Tipo = "ULTRA", Descripcion = "Implementación propietaria o de carácter experimental." } },
            { 30, new ifTypeEl() { Nombre = "ds3", Tipo = "DS3", Descripcion = "Línea de transmisión digital de 44.736 Mbps. Usada en comunicaciones de alta velocidad." } },
            { 31, new ifTypeEl() { Nombre = "sip", Tipo = "SIP", Descripcion = "Protocolo de inicio de sesión. Usado en VoIP, video conferencias, etc." } },
            { 32, new ifTypeEl() { Nombre = "propvirtual", Tipo = "Virtual", Descripcion = "Interfaz virtual propietaria." } },
            { 37, new ifTypeEl() { Nombre = "atm", Tipo = "ATM", Descripcion = "Interfaz ATM (Asynchronous Transfer Mode)." } },
            { 53, new ifTypeEl() { Nombre = "propmultiplexor", Tipo = "Multiplexor", Descripcion = "Interfaz de multiplexación propietaria." } },
            { 56, new ifTypeEl() { Nombre = "fo", Tipo = "Fibra", Descripcion = "Interfaz para redes con fibra óptica." } },
            { 71, new ifTypeEl() { Nombre = "wifi", Tipo = "WiFi", Descripcion = "Interfaces inalámbricas." } },
            { 117, new ifTypeEl() { Nombre = "gigabitethernet", Tipo = "Fisico", Descripcion = "Interfaces Ethernet de 1 Gigabit por segundo." } },
            { 131, new ifTypeEl() { Nombre = "tengigabitethernet", Tipo = "Fisico", Descripcion = "Interfaces Ethernet de 10 Gigabits por segundo." } },
            { 132, new ifTypeEl() { Nombre = "tunnel", Tipo = "Tunel", Descripcion = "Interfaz de túnel (usada para VPNs y otras conexiones encapsuladas)." } },
            { 135, new ifTypeEl() { Nombre = "l2vlan", Tipo = "VLAN", Descripcion = "Interfaz VLAN de capa 2." } },
            { 136, new ifTypeEl() { Nombre = "l3ipvlan", Tipo = "VLAN", Descripcion = "Interfaz VLAN de capa 3." } },
            { 161, new ifTypeEl() { Nombre = "ieee8023adLag", Tipo = "LAG", Descripcion = "Interfaz LAG (Link Aggregation Group) definida en IEEE 802.3ad." } },
            { 166, new ifTypeEl() { Nombre = "fortygigabitethernet", Tipo = "Fisico", Descripcion = "Interfaces Ethernet de 40 gigabits por segundo." } },
            { 209, new ifTypeEl() { Nombre = "stackedVlan", Tipo = "VLAN", Descripcion = "VLAN apilada." } },
            { 243, new ifTypeEl() { Nombre = "hundredgigabitethernet", Tipo = "Fisico", Descripcion = "Interfaces Ethernet de 100 gigabits por segundo." } },
        };

        #endregion
    }
}
