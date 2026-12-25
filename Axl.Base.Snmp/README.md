# Tools.Snmp

High-performance SNMP manipulation and acquisition library supporting SNMP v1, v2c, and v3 (AuthPriv).

## Prerequisites
- **Framework:** .NET Framework 4.0.
- **Dependencies:** `SnmpSharpNet` (v0.9.7), `Axl.Base.Common`.

## Architecture & Design Patterns

The library implements the **Builder + Factory** pattern, decoupling query specification from protocol execution:
- **`SnmpRequestBuilder`**: Fluent builder to assemble targets, versions, credentials, timeouts, and OID lists.
- **`SnmpExecutorFactory`**: Factory returning specialized executors (`SnmpV1Executor`, `SnmpV2Executor`, `SnmpV3Executor`).
- **`ISnmpService`**: Unified contract with synchronous and asynchronous (`ExecuteAsync`) execution methods.

---

## Usage Examples

### 1. Fluent Builder (`SnmpRequestBuilder`) + Service (Recommended)

```csharp
using Axl.Base.Snmp.Models;
using Axl.Base.Snmp.Services;

var snmp = new SnmpService();

// Build SNMP v3 GET Request (Encrypted credentials)
var request = SnmpRequestBuilder.Create()
    .WithDevice("Switch_Core_01")
    .WithTarget("192.168.1.10", 161)
    .WithTimeout(2000)
    .WithVersion3(username: "axl", authPass: "authSecret", privPass: "privSecret", authProto: "SHA1", privProto: "AES128")
    .ForGet(new List<string> { "1.3.6.1.2.1.1.1.0", "1.3.6.1.2.1.1.3.0" })
    .Build();

// Asynchronous execution
var result = await snmp.ExecuteAsync(request);

if (result.IsSuccess) {
    foreach (var kvp in result.Value) {
        Console.WriteLine($"OID: {kvp.Key} => {kvp.Value}");
    }
} else {
    Console.WriteLine($"Error: {result.Error}");
}
```

### 2. Walk Traversal with SNMP v2c

```csharp
var walkRequest = SnmpRequestBuilder.Create()
    .WithDevice("Router_Branch")
    .WithTarget("192.168.1.1", 161)
    .WithVersion2c(community: "public")
    .ForWalk("1.3.6.1.2.1.2.2.1.2") // IfDescr Table
    .Build();

var result = await snmp.ExecuteAsync(walkRequest);
```

### 3. Classic Synchronous API (Backwards Compatibility)

```csharp
var oids = new List<string> { "1.3.6.1.2.1.1.1.0" };
var results = snmp.Get("Switch01", "192.168.1.10", 161, 2, oids, out string err, "public");

if (string.IsNullOrEmpty(err)) {
    foreach (var kvp in results) {
        Console.WriteLine($"OID: {kvp.Key}, Value: {kvp.Value}");
    }
}
```

---

## Interface Type Mapping Helper

- **`InterpretIfTypes(Dictionary<string, string> data, out Dictionary<int, ifTypeEl> dict)`**: Maps RFC 1213 `ifType` integer values to friendly enumeration names.

---
*Version: 1.1.3*
