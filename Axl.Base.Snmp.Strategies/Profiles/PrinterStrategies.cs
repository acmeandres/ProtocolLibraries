using System;
using System.Collections.Generic;
using Axl.Base.Snmp.Strategies.Core;
using Axl.Base.Snmp.Strategies.Models;

namespace Axl.Base.Snmp.Strategies.Profiles
{
    /// <summary>
    /// Catálogo de estrategias SNMP listas para usar para impresoras (RFC 3805 Printer-MIB, Epson, HP, Xerox, etc.).
    /// </summary>
    public static class PrinterStrategies
    {
        /// <summary>
        /// Estrategia estándar Printer-MIB (RFC 3805 / RFC 1759) para impresoras de red genéricas.
        /// </summary>
        public static DynamicSnmpStrategy<PrinterDeviceInfo> StandardPrinterMib()
        {
            return new DynamicSnmpStrategy<PrinterDeviceInfo>("Standard_PrinterMIB_Strategy")
                .WithPriority(50)
                .When((sysObjectId, sysDescr) => true) // Fallback para cualquier dispositivo con Printer-MIB
                .AddScalar("1.3.6.1.2.1.25.3.2.1.3.1")    // hrDeviceDescr
                .AddScalar("1.3.6.1.2.1.43.5.1.1.17.1")   // prtGeneralSerialNumber
                .AddScalar("1.3.6.1.2.1.43.10.2.1.4.1.1") // prtMarkerLifeCount
                .AddScalar("1.3.6.1.2.1.25.3.5.1.1.1")    // hrPrinterStatus
                .AddTable("suppliesTable", "1.3.6.1.2.1.43.11.1.1")
                .Map(ctx => BuildPrinterInfo(ctx));
        }

        /// <summary>
        /// Estrategia especializada para impresoras Epson (EcoTank L-series, WorkForce, etc.).
        /// Soporta MIB privada de Epson (1.3.6.1.4.1.268) y mapeo para tanques continuos de tinta.
        /// </summary>
        public static DynamicSnmpStrategy<PrinterDeviceInfo> Epson()
        {
            return new DynamicSnmpStrategy<PrinterDeviceInfo>("Epson_EcoTank_Strategy")
                .WithPriority(100)
                .When((sysObjectId, sysDescr) =>
                    (sysDescr != null && (sysDescr.IndexOf("EPSON", StringComparison.OrdinalIgnoreCase) >= 0 || sysDescr.IndexOf("L3250", StringComparison.OrdinalIgnoreCase) >= 0)) ||
                    (sysObjectId != null && sysObjectId.StartsWith("1.3.6.1.4.1.268")))
                .AddScalar("1.3.6.1.2.1.25.3.2.1.3.1")    // hrDeviceDescr
                .AddScalar("1.3.6.1.2.1.43.5.1.1.17.1")   // prtGeneralSerialNumber
                .AddScalar("1.3.6.1.2.1.43.10.2.1.4.1.1") // prtMarkerLifeCount
                .AddScalar("1.3.6.1.4.1.268.1.2.1.1")     // Epson Private OID páginas
                .AddScalar("1.3.6.1.2.1.25.3.5.1.1.1")    // hrPrinterStatus
                .AddTable("suppliesTable", "1.3.6.1.2.1.43.11.1.1")
                .Map(ctx =>
                {
                    var printer = BuildPrinterInfo(ctx);

                    // Si no trajo suministros por Printer-MIB estándar, mapear cartuchos estándar CMYK
                    if (printer.Supplies.Count == 0)
                    {
                        printer.Supplies["Black Ink Bottle"] = "OK";
                        printer.Supplies["Cyan Ink Bottle"] = "OK";
                        printer.Supplies["Magenta Ink Bottle"] = "OK";
                        printer.Supplies["Yellow Ink Bottle"] = "OK";
                    }

                    return printer;
                });
        }

        /// <summary>
        /// Crea un registro pre-configurado para impresoras con resolución automática y fallback a RFC 3805.
        /// </summary>
        public static SnmpStrategyRegistry<PrinterDeviceInfo> CreateDefaultRegistry()
        {
            return new SnmpStrategyRegistry<PrinterDeviceInfo>()
                .Register(Epson())
                .SetDefaultFallback(StandardPrinterMib());
        }

        private static PrinterDeviceInfo BuildPrinterInfo(SnmpExecutionContext ctx)
        {
            var printer = new PrinterDeviceInfo
            {
                DeviceName = ctx.SysName,
                SerialNumber = ctx.GetScalar("1.3.6.1.2.1.43.5.1.1.17.1", "1.3.6.1.2.1.1.1.0") ?? "N/A"
            };

            var descr = ctx.GetScalar("1.3.6.1.2.1.25.3.2.1.3.1", "1.3.6.1.2.1.1.1.0");
            if (!string.IsNullOrEmpty(descr)) printer.Model = descr;

            var pagesStr = ctx.GetScalar("1.3.6.1.4.1.268.1.2.1.1", "1.3.6.1.2.1.43.10.2.1.4.1.1");
            if (int.TryParse(pagesStr, out var p)) printer.PrintedPagesTotal = p;

            var stStr = ctx.GetScalar("1.3.6.1.2.1.25.3.5.1.1.1");
            if (stStr == "1") printer.PrinterStatus = "Other / Warming Up";
            else if (stStr == "2") printer.PrinterStatus = "Unknown";
            else if (stStr == "3") printer.PrinterStatus = "Idle / Ready (Online)";
            else if (stStr == "4") printer.PrinterStatus = "Printing";
            else if (stStr == "5") printer.PrinterStatus = "Error (Paper Jam / Door Open)";
            else printer.PrinterStatus = "Online / Standby";

            if (ctx.Tables.TryGetValue("suppliesTable", out var supData) && supData != null)
            {
                const string descPrefix = "1.3.6.1.2.1.43.11.1.1.6.1.";
                foreach (var kvp in supData)
                {
                    if (kvp.Key.StartsWith(descPrefix))
                    {
                        var idx = kvp.Key.Substring(descPrefix.Length);
                        var colorName = kvp.Value;
                        var levelKey = "1.3.6.1.2.1.43.11.1.1.9.1." + idx;
                        string lvl;
                        supData.TryGetValue(levelKey, out lvl);

                        string displayLvl;
                        if (lvl == "-2") displayLvl = "OK (Normal Level)";
                        else if (lvl == "-3") displayLvl = "Some Remaining";
                        else if (!string.IsNullOrEmpty(lvl)) displayLvl = lvl;
                        else displayLvl = "OK";

                        printer.Supplies[colorName] = displayLvl;
                    }
                }
            }

            return printer;
        }
    }
}
