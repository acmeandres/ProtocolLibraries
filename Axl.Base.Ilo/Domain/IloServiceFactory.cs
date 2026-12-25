using System;
using Axl.Base.Ilo.Domain.Models;
using Axl.Base.Ilo.Infrastructure.Adapters;
using Axl.Base.Interfaces;

namespace Axl.Base.Ilo.Domain
{
    /// <summary>
    /// Factory for creating and executing iLO telemetry acquisitions based on configuration.
    /// Supports dynamic adapter resolution (Redfish vs SNMP).
    /// </summary>
    public static class IloServiceFactory
    {
        private static Func<IIloService> _customSnmpAdapterFactory;

        /// <summary>
        /// Registers a factory delegate for the SNMP adapter (typically IloSnmpAdapter from Axl.Base.IloSnmp).
        /// </summary>
        public static void RegisterSnmpAdapter(Func<IIloService> adapterFactory)
        {
            _customSnmpAdapterFactory = adapterFactory;
        }

        /// <summary>
        /// Creates an <see cref="IIloService"/> adapter suitable for the requested protocol.
        /// </summary>
        public static IIloService CreateService(IloCommunicationProtocol protocol)
        {
            if (protocol == IloCommunicationProtocol.Redfish)
            {
                return new IloRedfishAdapter();
            }

            if (_customSnmpAdapterFactory != null)
            {
                return _customSnmpAdapterFactory();
            }

            // Fallback: intentar cargar Axl.Base.IloSnmp dinámicamente si está referenciado en la aplicación
            try
            {
                var type = Type.GetType("Axl.Base.IloSnmp.Infrastructure.Adapters.IloSnmpAdapter, Axl.Base.IloSnmp");
                if (type != null)
                {
                    return (IIloService)Activator.CreateInstance(type);
                }
            }
            catch
            {
                // Ignore fallback creation failure
            }

            throw new NotSupportedException("SNMP adapter is not registered. Call IloServiceFactory.RegisterSnmpAdapter(() => new IloSnmpAdapter()) or install Axl.Base.IloSnmp.");
        }

        /// <summary>
        /// Executes an <see cref="IloRequestConfig"/> against the appropriate adapter and returns metrics.
        /// </summary>
        public static Axl.Base.Models.IloMetrics Execute(IloRequestConfig config)
        {
            if (config == null) throw new ArgumentNullException(nameof(config));

            var service = CreateService(config.Protocol);

            if (config.Protocol == IloCommunicationProtocol.Redfish)
            {
                return service.GetMetrics(
                    config.DeviceId,
                    config.TargetIp,
                    config.Port,
                    3,
                    config.Username,
                    config.GetPassword(),
                    string.Empty,
                    string.Empty,
                    "SHA1",
                    "DES",
                    config.TimeoutMs
                );
            }
            else
            {
                return service.GetMetrics(
                    config.DeviceId,
                    config.TargetIp,
                    config.Port,
                    config.SnmpVersion,
                    config.Username,
                    config.GetPassword(),
                    config.GetPrivacy(),
                    config.SnmpVersion == 3 ? config.Context : config.Community,
                    config.AuthProtocol,
                    config.PrivProtocol,
                    config.TimeoutMs
                );
            }
        }
    }
}
