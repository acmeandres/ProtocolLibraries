using System;
using System.Collections.Generic;
using System.Linq;
using Axl.Base.Models;
using Axl.Base.Snmp.Strategies.Core;
using Axl.Base.Snmp.Strategies.Models;
using Axl.Base.Snmp.Strategies.Profiles;
using Axl.Base.Snmp.Strategies.Services;

namespace Playground
{
    #region Domain Models

    /// <summary>
    /// Modelo de datos para Router / Switch Asus RT-BE92U (Wi-Fi 7).
    /// </summary>
    public class AsusRouterDeviceInfo
    {
        public string Hostname { get; set; } = string.Empty;
        public string Model { get; set; } = "ASUS RT-BE92U";
        public string FirmwareVersion { get; set; } = string.Empty;
        public TimeSpan Uptime { get; set; }
        public string MacAddress { get; set; } = string.Empty;
        public double CpuLoad1Min { get; set; }
        public long MemoryFreeKb { get; set; }
        public long MemoryTotalKb { get; set; }
        public List<string> ActiveInterfaces { get; } = new List<string>();

        public double MemoryUsagePercent =>
            MemoryTotalKb > 0 ? Math.Round((double)(MemoryTotalKb - MemoryFreeKb) / MemoryTotalKb * 100.0, 1) : 0;
    }

    /// <summary>
    /// Modelo de datos para Impresora Multifuncional Epson EcoTank L3250.
    /// </summary>
    public class EpsonPrinterDeviceInfo
    {
        public string DeviceName { get; set; } = string.Empty;
        public string Model { get; set; } = "Epson EcoTank L3250";
        public string SerialNumber { get; set; } = string.Empty;
        public string MacAddress { get; set; } = string.Empty;
        public string PrinterStatus { get; set; } = string.Empty;
        public int PrintedPagesTotal { get; set; }
        public Dictionary<string, string> SupplyTanks { get; } = new Dictionary<string, string>();
    }

    #endregion

    internal class Program
    {
        private static void Main(string[] args)
        {
            Console.Title = "Schneider Libraries - Playground & Multi-Module Sandbox";
            Console.ForegroundColor = ConsoleColor.Cyan;
            Console.WriteLine("==========================================================================");
            Console.WriteLine("        SCHNEIDER LIBRARIES - GENERAL PLAYGROUND & EXPERIMENTS");
            Console.WriteLine("  Ejecutor interactivo / Sandbox para pruebas de protocolos y modulos:");
            Console.WriteLine("    1. SNMP Strategy Pattern (ASUS RT-BE92U Router/Switch)");
            Console.WriteLine("    2. SNMP Strategy Pattern (EPSON EcoTank L3250)");
            Console.WriteLine("    3. SNMP Strategy Pattern (Local Windows PC - Performance Model)");
            Console.WriteLine("==========================================================================");
            Console.ResetColor();
            Console.WriteLine();

            RunSnmpStrategyDemos();

            Console.WriteLine();
            Console.WriteLine("Playground execution finished.");
        }

        private static void RunSnmpStrategyDemos()
        {
            // -----------------------------------------------------------------------------------------
            // CASO 1: CATÁLOGO MULTI-MARCA: SWITCHES Y ROUTERS (Extreme, Cisco, Aruba, Asus, MIB-II)
            // -----------------------------------------------------------------------------------------
            // Soporta adquisición de:
            // - Topología Spanning Tree (dot1dStpTopChanges, TimeSinceLastTopologyChange, RootMac)
            // - Salud del Chasis (CPU %, RAM %, Temperatura C)
            // - Interfaces de red (ifTable / ifXTable)
            // -----------------------------------------------------------------------------------------
            var switchRegistry = NetworkSwitchStrategies.CreateDefaultRegistry();
            var switchEngine = new SnmpStrategyEngine<NetworkSwitchMetrics>(registry: switchRegistry);

            // -----------------------------------------------------------------------------------------
            // CASO 2: CATÁLOGO DE ESTRATEGIAS: IMPRESORAS (EPSON / PRINTER-MIB RFC 3805)
            // -----------------------------------------------------------------------------------------
            var epsonRegistry = PrinterStrategies.CreateDefaultRegistry();
            var epsonEngine = new SnmpStrategyEngine<PrinterDeviceInfo>(registry: epsonRegistry);

            // 1. Ejecución Switch / Router (ASUS RT-BE92U)
            Console.ForegroundColor = ConsoleColor.Yellow;
            Console.WriteLine("==========================================================================");
            Console.WriteLine(" [1] CONSULTA SNMP: Switch / Router ASUS (NetworkSwitchStrategies Multi-Brand)");
            Console.WriteLine("==========================================================================");
            Console.ResetColor();

            var asusResult = switchEngine.Execute(new SnmpTarget
            {
                DeviceId = "asus_router_01",
                Host = "192.168.50.1",
                Port = 161,
                Version = 2,
                Community = "public",
                TimeoutMs = 1500
            });

            if (asusResult.IsSuccess && asusResult.Value != null)
            {
                var r = asusResult.Value;
                Console.ForegroundColor = ConsoleColor.Green;
                Console.WriteLine($"[OK] Hostname:          {r.DeviceName}");
                Console.WriteLine($"     Modelo Detectado:  {r.Model}");
                Console.WriteLine($"     Firmware / Descr:  {r.Description}");
                Console.WriteLine($"     Uptime:            {r.UpTime.TotalDays:F1} días ({r.UpTime})");
                Console.WriteLine($"     CPU Load:          {(r.CpuPercent.HasValue ? $"{r.CpuPercent.Value:F1}%" : "N/A")}");
                Console.WriteLine($"     Memoria RAM:       {(r.MemoryPercent.HasValue ? $"{r.MemoryPercent.Value:F1}%" : "N/A")} (Libre: {r.MemoryFreeKb} kB / Total: {r.MemoryTotalKb} kB)");
                Console.WriteLine($"     Cambios Topología: {r.TopologyChanges} (Último cambio hace: {r.TimeSinceLastTopologyChangeSec}s)");
                Console.WriteLine($"     Root Bridge MAC:   {(string.IsNullOrEmpty(r.DesignatedRootMac) ? "N/A" : r.DesignatedRootMac)}");
                Console.WriteLine($"     Interfaces ({r.Interfaces.Count}): {string.Join(", ", r.Interfaces.Take(8).Select(i => i.Name))}...");
                Console.ResetColor();
            }
            else
            {
                Console.ForegroundColor = ConsoleColor.Red;
                Console.WriteLine($"[AVISO] No se pudo comunicar con el switch/router: {asusResult.Error}");
                Console.ResetColor();
            }

            // 2. Ejecución EPSON
            Console.WriteLine();
            Console.ForegroundColor = ConsoleColor.Yellow;
            Console.WriteLine("==========================================================================");
            Console.WriteLine(" [2] CONSULTA SNMP: Impresora EPSON L3250 (192.168.50.241 / SNMPv3)");
            Console.WriteLine("==========================================================================");
            Console.ResetColor();

            var epsonResult = epsonEngine.Execute(new SnmpTarget
            {
                DeviceId = "epson_l3250_01",
                Host = "192.168.50.241",
                Port = 161,
                Version = 3,
                User = "axl",
                Context = "EPSON",
                TimeoutMs = 1500,
                PrivProtocol = "AES128",
                PrivPassword = "16845008Af",
                AuthProtocol = "SHA1",
                AuthPassword = "16845008Af"
            });

            if (epsonResult.IsSuccess && epsonResult.Value != null)
            {
                var p = epsonResult.Value;
                Console.ForegroundColor = ConsoleColor.Green;
                Console.WriteLine($"[OK] Dispositivo:       {p.DeviceName}");
                Console.WriteLine($"     Modelo:            {p.Model}");
                Console.WriteLine($"     Serial:            {p.SerialNumber}");
                Console.WriteLine($"     Estado:            {p.PrinterStatus}");
                Console.WriteLine($"     Total Páginas:     {p.PrintedPagesTotal}");
                Console.WriteLine("     Tanques EcoTank:");
                foreach (var tank in p.Supplies)
                {
                    Console.WriteLine($"       - {tank.Key}: {tank.Value}");
                }
                Console.ResetColor();
            }
            else
            {
                Console.ForegroundColor = ConsoleColor.Red;
                Console.WriteLine($"[AVISO] Impresora EPSON fuera de línea o no responde: {epsonResult.Error}");
                Console.ResetColor();
            }

            // -----------------------------------------------------------------------------------------
            // CASO 3: CATÁLOGO DE ESTRATEGIAS: HOSTS (WINDOWS / LINUX) -> Performance (PC.cs)
            // -----------------------------------------------------------------------------------------
            // En lugar de instanciar OIDs en línea, consumimos el catálogo HostPerformanceStrategies:
            // - HostPerformanceStrategies.Windows()
            // - HostPerformanceStrategies.Linux()
            // - HostPerformanceStrategies.CreateDefaultRegistry()
            // -----------------------------------------------------------------------------------------
            var pcRegistry = HostPerformanceStrategies.CreateDefaultRegistry();
            var pcEngine = new SnmpStrategyEngine<Performance>(registry: pcRegistry);

            Console.WriteLine();
            Console.ForegroundColor = ConsoleColor.Yellow;
            Console.WriteLine("==========================================================================");
            Console.WriteLine(" [3] CONSULTA SNMP: PC Localhost (Windows / Performance Model)");
            Console.WriteLine("==========================================================================");
            Console.ResetColor();

            var pcResult = pcEngine.Execute(new SnmpTarget
            {
                DeviceId = "local_pc",
                Host = "127.0.0.1",
                Port = 161,
                Version = 2,
                Community = "AXL",
                TimeoutMs = 1500
            });

            if (pcResult.IsSuccess && pcResult.Value != null)
            {
                var perf = pcResult.Value;
                Console.ForegroundColor = ConsoleColor.Green;
                Console.WriteLine("[OK] Métricas de Rendimiento del PC Local (Objeto Performance):");
                
                // CPU Cores
                Console.WriteLine($" -> CPU Procesadores / Cores ({perf.Processor.Count}):");
                foreach (var prc in perf.Processor)
                {
                    Console.WriteLine($"      - {prc.Core}: {prc.Load}% (Factor: {prc.LoadPrc:P1})");
                }

                // RAM
                Console.WriteLine($" -> Memoria RAM ({perf.MemRAM.Count}):");
                foreach (var ram in perf.MemRAM)
                {
                    double installedGb = Math.Round(ram.Installed / (1024 * 1024 * 1024), 2);
                    double freeGb = Math.Round(ram.Free / (1024 * 1024 * 1024), 2);
                    Console.WriteLine($"      - Instalada: {installedGb} GB | Libre: {freeGb} GB | Usado: {ram.Used:P1}");
                }

                // Discos HDD / SSD
                Console.WriteLine($" -> Almacenamiento Discos ({perf.MemHDD.Count}):");
                foreach (var disk in perf.MemHDD)
                {
                    double sizeGb = Math.Round(disk.Size / (1024 * 1024 * 1024), 2);
                    double freeGb = Math.Round(disk.Free / (1024 * 1024 * 1024), 2);
                    Console.WriteLine($"      - {disk.Name}: {sizeGb} GB | Libre: {freeGb} GB | Usado: {disk.Used:P1}");
                }
                Console.ResetColor();
            }
            else
            {
                Console.ForegroundColor = ConsoleColor.Red;
                Console.WriteLine($"[AVISO] No se pudo obtener métricas del PC Local vía SNMP: {pcResult.Error}");
                Console.WriteLine("  (Verifique si la comunidad 'public' está permitida en las propiedades del Servicio SNMP de Windows).");
                Console.ResetColor();
            }
        }
    }
}
