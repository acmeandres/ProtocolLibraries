# Tools.Wmi

Pre-packaged WMI manipulation library for Windows metrics extraction with local and remote DCOM/RPC support.

## Prerequisites
- **Framework:** .NET Framework 4.0.
- **Dependencies:** `Axl.Base.Common`.

## Architecture & Design Patterns

The library implements the **Builder + Factory** pattern:
- **`WmiRequestBuilder`**: Fluent builder to assemble target machines, namespaces, credentials, ports, and WQL queries.
- **`WmiExecutorFactory`**: Factory providing concrete executors (e.g. `DcomWmiExecutor`).
- **`IWmiService`**: Unified contract with synchronous and asynchronous (`ExecuteAsync`) execution methods.

---

## Usage Examples

### 1. Fluent Builder (`WmiRequestBuilder`) + Service (Recommended)

```csharp
using Axl.Base.Wmi.Models;
using Axl.Base.Wmi.Services;

var wmi = new WmiService();

// Build Remote Query with Credentials
var request = WmiRequestBuilder.Create()
    .WithDevice("Server_01")
    .WithTarget("192.168.1.50")
    .WithCredentials("domain\\admin", "adminPass")
    .WithNamespace(@"root\cimv2")
    .WithWql("SELECT Caption, Version, FreePhysicalMemory FROM Win32_OperatingSystem")
    .Build();

// Asynchronous execution
var result = await wmi.ExecuteAsync(request);

if (result.IsSuccess) {
    foreach (var row in result.Value) {
        Console.WriteLine($"OS: {row["Caption"]}, Version: {row["Version"]}");
    }
} else {
    Console.WriteLine($"Error: {result.Error}");
}
```

### 2. Local Query (Anonymous / Local Credentials)

```csharp
var localRequest = WmiRequestBuilder.Create()
    .ForLocalhost()
    .WithWql("SELECT Name, NumberOfCores, LoadPercentage FROM Win32_Processor")
    .Build();

var result = await wmi.ExecuteAsync(localRequest);
```

### 3. Classic Synchronous API (Backwards Compatibility)

```csharp
var query = new WmiQuery {
    Nmspace = @"root\cimv2",
    CLspace = "Win32_OperatingSystem",
    Queries = new Dictionary<string, string> {
        { "OS", "Caption" },
        { "Version", "Version" }
    }
};

var results = wmi.Read("LocalHost", "127.0.0.1", "", "", query, out string err);
```

---
*Version: 1.1.6*
