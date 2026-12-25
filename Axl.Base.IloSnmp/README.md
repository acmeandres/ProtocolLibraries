# Axl.Base.IloSnmp

Hardware metrics extraction library for HPE iLO (Integrated Lights-Out) via SNMP (v1, v2c and v3) using HPE Enterprise MIBs (CPQHLTH-MIB, CPQHOST-MIB, CPQIDA-MIB, CPQSINFO-MIB).

## Architecture

This library is decoupled and standalone, following Hexagonal Architecture:
* **Port / Interface**: `IIloService` in `Axl.Base.Interfaces` (`Axl.Base.Common`).
* **Infrastructure Adapter**: `IloSnmpAdapter` in `Axl.Base.IloSnmp.Infrastructure.Adapters`.
* **Domain Model**: `IloMetrics` in `Axl.Base.Models` (`Axl.Base.Common`).

## Usage Example (SNMPv3)

```csharp
using Axl.Base.Interfaces;
using Axl.Base.Models;
using Axl.Base.IloSnmp.Infrastructure.Adapters;

IIloService iloSnmp = new IloSnmpAdapter();

IloMetrics metrics = iloSnmp.GetMetrics(
    deviceId: "HPE_Server_01",
    ip: "172.20.150.41",
    port: 161,
    version: 3,
    user: "user 1",
    password: "tu_auth_password",
    privacy: "tu_priv_password",
    comm: "",                       // Context vacío para v3
    authProto: "SHA1",              // SHA1 o MD5
    privProto: "DES",               // DES, AES128, etc.
    timeoutMs: 1000
);

Console.WriteLine($"Health: {metrics.SystemHealthRollup}");
Console.WriteLine($"Power: {metrics.PowerWatts} W (State: {metrics.PowerState})");
Console.WriteLine($"Inlet Temp: {metrics.InletTempC} °C | CPU1 Temp: {metrics.Cpu1TempC} °C");
Console.WriteLine($"Fan Speed: {metrics.FanAvgPct}%");
Console.WriteLine($"Storage Health: {metrics.StorageHealth}");
```

## Usage Example (SNMPv2c)

```csharp
IIloService iloSnmp = new IloSnmpAdapter();

IloMetrics metrics = iloSnmp.GetMetrics(
    deviceId: "HPE_Server_02",
    ip: "172.20.150.42",
    port: 161,
    version: 2,
    comm: "public",
    timeoutMs: 1000
);
```

## Mapped HPE OIDs

| Metric | OID | Description |
| :--- | :--- | :--- |
| `SystemHealthRollup` | `1.3.6.1.4.1.232.6.1.3.0` | `cpqHeSysStatus` (Overall Health) |
| `PowerWatts` | `1.3.6.1.4.1.232.9.2.2.1.0` | `cpqPwrSmPwrWatts` (Chassis Power) |
| `PowerState` | `1.3.6.1.4.1.232.9.2.2.3.0` | `cpqPwrSmPwrState` (Power Status) |
| `DimmHealth` | `1.3.6.1.4.1.232.6.2.14.4.0` | `cpqHeResilientMemCondition` (Memory Condition) |
| `StorageHealth` | `1.3.6.1.4.1.232.3.1.3.0` | `cpqDaCntlrCondition` (Smart Array Controller) |
| `FirmwareVersion` | `1.3.6.1.4.1.232.1.2.2.4.0` | `cpqSiSysRomVer` (ROM / Firmware Version) |
| `InletTempC` / `Cpu1TempC` / `HdMaxTempC` | `1.3.6.1.4.1.232.6.2.6.8.1` | `cpqHeThermalTempTable` (Thermal sensors) |
| `Psu1Watts` / `Psu2Watts` | `1.3.6.1.4.1.232.6.2.9.3.1.5` | `cpqHeFltTolPwrSupplyCurPwr` (PSU Watts) |
| `FanAvgPct` | `1.3.6.1.4.1.232.6.2.6.7.1.4` | `cpqHeFltTolFanSpeed` (Fan speed percentage) |
| `Processors` | `1.3.6.1.4.1.232.1.2.2.1.1` | `cpqSiCpuTable` (CPU Table) |
| `NetworkInterfaces` | `1.3.6.1.2.1.2.2.1` | `ifEntry` (Network Interfaces) |
