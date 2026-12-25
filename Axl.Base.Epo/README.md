# Axl.Base.Epo

Data extraction, auditing, and metrics library for **McAfee / Trellix ePO (ePolicy Orchestrator)** hosted on Microsoft SQL Server, designed for AuditBase and OTMS ecosystems.

## 1. Technical & Functional Overview

`Axl.Base.Epo` provides a high-performance data access layer tailored for ePO databases (such as `ePO_CCEPO1`), resolving historical schema inconsistencies and data deduplication issues:
- **System Tree Mapping (`GroupPath`)**: Traverses and maps the organizational hierarchy (`EPOBranchNode.NodeTextPath`) across all queries, allowing department and location segmentation without relying on machine name prefixes.
- **Node Deduplication**: Accurately handles re-registered computers in the System Tree by selecting the most recently reported node (`Rn = 1` partitioned by `ComputerName` ordered by `LastUpdate DESC`).
- **Stable Joins via `AgentGUID`**: Ensures referential integrity when checking policy enforcement (`EPOAssignedPolicy`), preventing row duplication from matching on mutable computer names.

### Operational Flow
1. **Engine Initialization (`MsSqlEngine`)**: The raw connection string is encrypted in-memory using AES-256 bound to hardware identifiers.
2. **Connectivity Validation**: Fast health check using `TestConnection()` prior to running batch operations.
3. **Execution & Mapping**: Data queried via `IEpoRepository` maps `SqlDataReader` records into strongly-typed DTO models wrapped in `Result<T>`.

---

## 2. Cybersecurity & Credential Protection

In accordance with AuditBase security guidelines:
- **In-Memory Security (RAM)**: The SQL Server connection string is never kept in plain text. It is encrypted immediately inside the constructor via `Encryption.Encrypt(connectionString, MachineInfo.Hash(32))` (AES-256-CBC with PBKDF2 key derivation).
- **Hardware-Binding**: The encryption key is derived dynamically from immutable machine identifiers (`UUID`, `BiosSerial`, `BaseBoardId`), ensuring that raw memory dumps cannot be reused or deciphered on other machines.
- **Just-In-Time Decryption**: Decryption occurs exclusively during the ephemeral window when establishing a network socket connection and is discarded upon closing `using (SqlConnection)`.

---

## 3. Usage Examples

### Initialization and Connection Test
```csharp
using Axl.Base.Epo.Data;
using Axl.Base.Epo.Repositories;
using Axl.Base.Interfaces; // ILog

// Standard SQL Server connection string
string connStr = "Server=10.147.17.136;Database=ePO_CCEPO1;User Id=sa;Password=Password1;";
ILog log = null; // Or your ILog implementation

// 1. Initialize secured SQL engine
var engine = new MsSqlEngine(connStr, log);

// 2. Validate connectivity
var check = engine.TestConnection(timeoutSeconds: 10);
if (!check.IsSuccess)
{
    Console.WriteLine($"Connection failed: {check.Error}");
    return;
}

// 3. Initialize repository
IEpoRepository repo = new EpoRepository(engine);
```

### Query Antivirus Product & DAT Content Version
```csharp
var avResult = repo.GetAntivirusProducts();
if (avResult.IsSuccess)
{
    foreach (var node in avResult.Value)
    {
        Console.WriteLine($"{node.Equipo} | {node.GroupPath} | {node.ProductCode} | DAT: {node.DATDate}");
    }
}
```

### Query Computers Without Antivirus
```csharp
var noAvResult = repo.GetNodesWithoutAntivirus();
if (noAvResult.IsSuccess)
{
    foreach (var node in noAvResult.Value)
    {
        Console.WriteLine($"Missing AV: {node.Equipo} ({node.OSType}) at {node.GroupPath}");
    }
}
```

### Compliance Pie Charts
```csharp
using Axl.Base.Epo.Enums;

var pieResult = repo.GetCompliancePie(EpoComplianceFeature.AmcoreContent, staleDays: 30);
if (pieResult.IsSuccess)
{
    foreach (var slice in pieResult.Value)
    {
        // ChartColor: 1 = Compliant, 0 = Non-Compliant, 2 = Stale (>staleDays), -1 = Unknown
        Console.WriteLine($"Group: {slice.GroupPath} | Color: {slice.ChartColor} | Reason: {slice.Reason} | Total: {slice.Conteo}");
    }
}
```

### Full Endpoint Compliance Details (All Features)
```csharp
var detailsResult = repo.GetComplianceDetails();
if (detailsResult.IsSuccess)
{
    foreach (var item in detailsResult.Value)
    {
        Console.WriteLine($"{item.Equipo} - Amcore: {item.AmcoreContent} ({item.AmcoreReason}) - OAS: {item.OnAccessScan}");
    }
}
```

---

## 4. `IEpoRepository` Method Reference

| Method | Description |
| :--- | :--- |
| `TestConnection(timeoutSeconds)` | Checks database connectivity via a fast lightweight query (`SELECT 1`). |
| `GetAntivirusProducts()` | Returns installed AV product, engine version, DAT version and DAT date (Query 1). |
| `GetNodesWithoutAntivirus()` | Lists managed endpoints without any detected antivirus software installed (Query 1b). |
| `GetCompliancePie(feature, staleDays)` | Returns grouped status distribution for compliance pie charts (Query 2). |
| `GetPolicyComplianceSummary()` | Summarizes general policy enforcement status by branch group (Query 3). |
| `GetPolicyComplianceByComputer()` | Returns policy enforcement counts (TT, Success, Fails, Unknown) per endpoint (Query 4). |
| `GetScanDurations(scanType, start, end)` | Returns distribution buckets for the last completed full or quick scan (Query 5). |
| `GetEquipmentCounts()` | Returns total managed nodes, Windows machines, and AV-equipped nodes per branch (Query 6). |
| `GetComplianceDetails()` | Comprehensive matrix of compliance flags and reasons across all 8 security modules (Query 7). |
| `GetUnenforcedPolicies()` | Endpoint-level breakdown of assigned policies that are not enforced (Query 8). |
| `GetUnenforcedPoliciesSummary()` | Aggregated summary of unenforced policies by computer count (Query 8b). |

---
*Version: 1.0.0*
