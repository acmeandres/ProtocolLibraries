# Aura - Protocol Diagnostics & Acquisition Tester

Desktop graphical application developed in **WPF** on **.NET Framework 4.7.2** compiled as a **single standalone executable (x86)** with all dependent libraries embedded.

Styled with the official Aura dark theme (`#0D1E2D`, `#0E1422`, `#40D09B`, `#48CBD6`, `#E6B84A`, `#62369B`, and Aura brand icons).

---

## 🚀 Supported Protocols & Integrated Libraries

| Protocol | Local NuGet Package | Service / Adapter |
| :--- | :--- | :--- |
| **ICMP** | `Axl.Base.Icmp` (1.1.4) | `IcmpService.Read()` |
| **WMI** | `Axl.Base.Wmi` (1.1.6) | `WmiService.Read()` |
| **SNMP v1, v2c, v3** | `Axl.Base.Snmp` (1.1.3) | `SnmpService.Get()`, `SnmpService.Walk()` |
| **iLO via Redfish** | `Axl.Base.Ilo` (1.0.3) | `IloRedfishAdapter.GetMetrics()` |
| **iLO via SNMP** | `Axl.Base.IloSnmp` (1.0.5) | `IloSnmpAdapter.GetMetrics()` |
| **OPC UA** | `Axl.Base.OpcUa` (1.1.2) | `OpcUaClient.ReadNodesAsync()`, `BrowseNodesAsync()` |
| **OPC Classic DA** | `Axl.Base.OpcDa` (1.1.3) | `OpcDaService.Read()` (COM/DCOM 32-bit x86) |
| **REST API (GET)** | `System.Net.Http` | Bearer Token / ApiKey testing with OTMS collection presets |

---

## 🛠️ Architecture & Standalone Build

1. **OPC Classic DA & Process Architecture**:
   - The COM wrappers (`TitaniumAS.Opc.Client` / In-Process COM servers such as Graybox OPC Simulator) require 32-bit address pointers.
   - The project is configured with `<PlatformTarget>x86</PlatformTarget>` and `<Prefer32Bit>true</Prefer32Bit>`, preventing memory violation crashes (`System.AccessViolationException`).
   - Default ProgID configured to `Graybox.Simulator.1` with simulated tags `numeric.random.double` and `numeric.saw.double`.

2. **REST API Tab (OTMS Integration)**:
   - Includes preset selectors for all endpoints from `OTMS.postman_collection.json`:
     - `salud`, `estado`, `anfitrion`, `vms`, `volumenes`, `checkpoints`, `alarmas`, `servidor`, `historia`, `eventos`, `aim - health`.
   - Supports Bearer Token, X-API-KEY Header, ApiKey Header, or None.
   - Bypasses self-signed certificate validation for internal OT appliances.

3. **Single Executable (Costura.Fody)**:
   - All managed dependencies (`Axl.Base.*`, `Newtonsoft.Json`, `Opc.Ua.*`, `SnmpSharpNet`, `Costura`, etc.) are bundled directly inside `ProtocolTester.exe`.
   - The application can be moved and run independently as a single `.exe` file.

---

## 📦 Executables

- **Single Executable Release**:
  ```
  C:\Users\Axl\Desktop\Projects\Libraries\ProtocolTester\bin\Release\net472\ProtocolTester.exe
  ```
- **Single Executable Debug**:
  ```
  C:\Users\Axl\Desktop\Projects\Libraries\ProtocolTester\bin\Debug\net472\ProtocolTester.exe
  ```
