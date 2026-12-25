# Axl.Base.Ilo

Hardware metrics extraction library via HPE iLO Redfish API and unified multi-protocol BMC acquisition.

## Prerequisites
- **Framework:** .NET Framework 4.0.
- **Dependencies:** `System.Web.Extensions` (para serialización JSON nativa), `Axl.Base.Common`.

## Architecture & Design Patterns

The library implements the **Builder + Factory** pattern alongside Hexagonal Architecture:
- **Port / Interface:** `IIloService` (in `Axl.Base.Interfaces`).
- **Builder:** `IloRequestBuilder` with in-memory credential encryption.
- **Factory:** `IloServiceFactory` for dynamic adapter instantiation (Redfish REST vs SNMP).
- **Outbound Adapter:** `IloRedfishAdapter` (Redfish REST API).

---

## Usage Examples

### 1. Using `IloRequestBuilder` + `IloServiceFactory` (Recommended)

```csharp
using Axl.Base.Ilo.Domain;
using Axl.Base.Ilo.Domain.Models;

// Configure Redfish Query (credentials encrypted in RAM)
var config = IloRequestBuilder.Create()
    .WithDevice("HPE_Server_01")
    .WithTarget("192.168.1.100", 443)
    .ViaRedfish("Administrator", "SecretPassword")
    .WithTimeout(8000)
    .Build();

// Execute via Factory
var metrics = IloServiceFactory.Execute(config);

Console.WriteLine($"Server Health: {metrics.SystemHealthRollup}");
Console.WriteLine($"Power Consumption: {metrics.PowerWatts} W");
```

### 2. Multi-Protocol Acquisition with SNMP Fallback

```csharp
// Register SNMP adapter from Axl.Base.IloSnmp
IloServiceFactory.RegisterSnmpAdapter(() => new Axl.Base.IloSnmp.Infrastructure.Adapters.IloSnmpAdapter());

// Build SNMPv3 Query
var snmpConfig = IloRequestBuilder.Create()
    .WithDevice("HPE_Server_02")
    .WithTarget("192.168.1.101", 161)
    .ViaSnmpV3("snmp_user", authPass: "auth123", privPass: "priv123", authProto: "SHA1", privProto: "AES128")
    .WithTimeout(3000)
    .Build();

var snmpMetrics = IloServiceFactory.Execute(snmpConfig);
```

### 3. Direct Adapter Usage (`IloRedfishAdapter`)

```csharp
using Axl.Base.Interfaces;
using Axl.Base.Ilo.Infrastructure.Adapters;

IIloService iloService = new IloRedfishAdapter();
var metrics = iloService.GetMetrics("192.168.1.100", "Admin", "SecretPass");
```

---

## Model `IloMetrics`
Encapsulates all acquired telemetry:
* **Timestamp**: UTC timestamp of acquisition.
* **ServerIp**: Queried IP or hostname.
* **PowerWatts**: Total chassis power consumption.
* **Psu1Watts / Psu2Watts**: Individual power supply loads.
* **InletTempC / Cpu1TempC / Cpu2TempC / HdMaxTempC**: Thermal telemetry in °C.
* **FanAvgPct**: Average fan speed percentage.
* **SystemHealthRollup**: Global hardware condition (OK, Warning, Critical).
* **StorageHealth**: Controller & drive status.
* **Processors / NetworkInterfaces**: Hardware asset inventories.
* **LatestEvents**: Recent IML system event records.
* **RawDetails**: Dictionary with extra telemetry or fault diagnostic details.

---
*Version: 1.0.3*
