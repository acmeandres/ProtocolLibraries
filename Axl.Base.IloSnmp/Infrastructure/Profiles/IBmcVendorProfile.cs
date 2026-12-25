using System;
using System.Collections.Generic;
using Axl.Base.Models;

namespace Axl.Base.IloSnmp.Infrastructure.Profiles
{
    /// <summary>
    /// Define el contrato para el perfil de recolección de métricas por vendor/BMC (HPE iLO, Dell iDRAC, Lenovo XCC, etc.).
    /// </summary>
    public interface IBmcVendorProfile
    {
        /// <summary>
        /// Nombre descriptivo del fabricante / BMC.
        /// </summary>
        string VendorName { get; }

        /// <summary>
        /// Determina si este perfil corresponde al dispositivo según sysObjectId o sysDescr.
        /// </summary>
        bool Matches(string sysObjectId, string sysDescr);

        /// <summary>
        /// OIDs escalares primarios para consultar mediante SNMP GET en una sola pasada.
        /// </summary>
        IEnumerable<string> GetScalarOids();

        /// <summary>
        /// Parsea los valores escalares obtenidos hacia el modelo IloMetrics.
        /// </summary>
        void ParseScalars(Dictionary<string, string> scalarData, IloMetrics metrics);

        /// <summary>
        /// OID raíz para el recorrido (WALK) de la tabla de temperaturas, o null si no aplica.
        /// </summary>
        string ThermalTableOid { get; }

        /// <summary>
        /// Parsea los datos obtenidos del WALK térmico.
        /// </summary>
        void ParseThermalTable(Dictionary<string, string> data, IloMetrics metrics);

        /// <summary>
        /// OID raíz para el recorrido (WALK) de la tabla de fuentes de poder (PSU), o null si no aplica.
        /// </summary>
        string PsuTableOid { get; }

        /// <summary>
        /// Parsea los datos obtenidos del WALK de PSUs.
        /// </summary>
        void ParsePsuTable(Dictionary<string, string> data, IloMetrics metrics);

        /// <summary>
        /// OID raíz para el recorrido (WALK) de la tabla de ventiladores (Fans), o null si no aplica.
        /// </summary>
        string FanTableOid { get; }

        /// <summary>
        /// Parsea los datos obtenidos del WALK de ventiladores.
        /// </summary>
        void ParseFanTable(Dictionary<string, string> data, IloMetrics metrics);

        /// <summary>
        /// OID raíz para el recorrido (WALK) de procesadores (CPU), o null si no aplica.
        /// </summary>
        string CpuTableOid { get; }

        /// <summary>
        /// Parsea los datos obtenidos del WALK de procesadores.
        /// </summary>
        void ParseCpuTable(Dictionary<string, string> data, IloMetrics metrics);

        /// <summary>
        /// OID raíz para el recorrido (WALK) de almacenamiento / discos físicos, o null si no aplica.
        /// </summary>
        string StorageTableOid { get; }

        /// <summary>
        /// Parsea los datos obtenidos del WALK de almacenamiento.
        /// </summary>
        void ParseStorageTable(Dictionary<string, string> data, IloMetrics metrics);
    }
}
