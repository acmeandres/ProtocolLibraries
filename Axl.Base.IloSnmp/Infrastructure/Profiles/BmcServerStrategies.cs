using System;
using System.Collections.Generic;
using Axl.Base.IloSnmp.Infrastructure.Profiles;
using Axl.Base.Models;
using Axl.Base.Snmp.Strategies.Core;

namespace Axl.Base.IloSnmp.Infrastructure.Profiles
{
    /// <summary>
    /// Catálogo de estrategias SNMP listas para usar para Controladores de Gestión Fuera de Banda (BMC):
    /// - HPE iLO (Integrated Lights-Out) Gen8 / Gen9 / Gen10 / Gen10 Plus / Gen11
    /// - Dell iDRAC (Integrated Dell Remote Access Controller) 7 / 8 / 9
    /// - Lenovo XCC (XClarity Controller)
    /// - BMC Genérico (IPMI / DMTF / Standard Host Resources)
    /// </summary>
    public static class BmcServerStrategies
    {
        /// <summary>
        /// Crea una estrategia fuertemente tipada a partir de un perfil de vendor de BMC.
        /// </summary>
        public static DynamicSnmpStrategy<IloMetrics> FromVendorProfile(IBmcVendorProfile vendorProfile)
        {
            if (vendorProfile == null) throw new ArgumentNullException(nameof(vendorProfile));

            var strategy = new DynamicSnmpStrategy<IloMetrics>("BMC_" + vendorProfile.VendorName + "_Strategy")
                .WithPriority(100)
                .When((sysObjectId, sysDescr) => vendorProfile.Matches(sysObjectId, sysDescr))
                .AddScalars(vendorProfile.GetScalarOids());

            // Tablas configuradas en el perfil
            if (!string.IsNullOrEmpty(vendorProfile.ThermalTableOid))
                strategy.AddTable("thermalTable", vendorProfile.ThermalTableOid);

            if (!string.IsNullOrEmpty(vendorProfile.FanTableOid))
                strategy.AddTable("fanTable", vendorProfile.FanTableOid);

            if (!string.IsNullOrEmpty(vendorProfile.PsuTableOid))
                strategy.AddTable("psuTable", vendorProfile.PsuTableOid);

            if (!string.IsNullOrEmpty(vendorProfile.CpuTableOid))
                strategy.AddTable("cpuTable", vendorProfile.CpuTableOid);

            if (!string.IsNullOrEmpty(vendorProfile.StorageTableOid))
                strategy.AddTable("storageTable", vendorProfile.StorageTableOid);

            // Mapeo hacia el modelo IloMetrics
            strategy.Map(ctx =>
            {
                var metrics = new IloMetrics
                {
                    ServerIp = ctx.Target?.Host ?? string.Empty,
                    Timestamp = DateTime.UtcNow
                };

                // 1. Escalares
                vendorProfile.ParseScalars(ctx.Scalars, metrics);

                // 2. Tablas
                if (ctx.Tables.TryGetValue("thermalTable", out var therm) && therm != null)
                    vendorProfile.ParseThermalTable(therm, metrics);

                if (ctx.Tables.TryGetValue("fanTable", out var fan) && fan != null)
                    vendorProfile.ParseFanTable(fan, metrics);

                if (ctx.Tables.TryGetValue("psuTable", out var psu) && psu != null)
                    vendorProfile.ParsePsuTable(psu, metrics);

                if (ctx.Tables.TryGetValue("cpuTable", out var cpu) && cpu != null)
                    vendorProfile.ParseCpuTable(cpu, metrics);

                if (ctx.Tables.TryGetValue("storageTable", out var stg) && stg != null)
                    vendorProfile.ParseStorageTable(stg, metrics);

                return metrics;
            });

            return strategy;
        }

        /// <summary>
        /// Estrategia para servidores HPE ProLiant (iLO 4 / iLO 5 / iLO 6).
        /// </summary>
        public static DynamicSnmpStrategy<IloMetrics> HpeIlo()
        {
            return FromVendorProfile(new HpeIloProfile());
        }

        /// <summary>
        /// Estrategia para servidores Dell PowerEdge (iDRAC 7 / iDRAC 8 / iDRAC 9).
        /// </summary>
        public static DynamicSnmpStrategy<IloMetrics> DellIdrac()
        {
            return FromVendorProfile(new DellIdracProfile());
        }

        /// <summary>
        /// Estrategia para servidores Lenovo ThinkSystem (XClarity Controller / XCC).
        /// </summary>
        public static DynamicSnmpStrategy<IloMetrics> LenovoXcc()
        {
            return FromVendorProfile(new LenovoXccProfile());
        }

        /// <summary>
        /// Estrategia de Fallback genérica para servidores o BMCs IPMI.
        /// </summary>
        public static DynamicSnmpStrategy<IloMetrics> GenericBmc()
        {
            var generic = FromVendorProfile(new GenericBmcProfile());
            return generic;
        }

        /// <summary>
        /// Crea un registro configurado para servidores físicos BMC (HPE iLO, Dell iDRAC, Lenovo XCC) con fallback a Generic BMC.
        /// </summary>
        public static SnmpStrategyRegistry<IloMetrics> CreateDefaultRegistry()
        {
            return new SnmpStrategyRegistry<IloMetrics>()
                .Register(HpeIlo())
                .Register(DellIdrac())
                .Register(LenovoXcc())
                .SetDefaultFallback(GenericBmc());
        }
    }
}
