# Axl.Base.Historian.WW

Integration, diagnostic, and telemetry library for **Wonderware / AVEVA Historian** (Runtime database) over Microsoft SQL Server, designed for AuditBase and OTMS ecosystems.

## 1. Technical & Functional Overview

`Axl.Base.Historian.WW` provides a high-performance data access layer tailored for AVEVA / Wonderware Historian environments, combining operational data collection with deep system health monitoring:
- **Secured In-Memory Connection Engine (`MsSqlEngine`)**: The raw connection string is encrypted in-memory using AES-256 bound to hardware identifiers (`MachineInfo.Hash`), decrypted only when opening a connection.
- **Fast Connectivity Validation**: Quick ping via `TestConnection()` (`SELECT 1`).
- **Tag Licensing & Capacity Tracking**: Reads license utilization and tag count limits from `faaLicensedTagDetails()`, automatically calculating percentage usage and detecting violations.
- **System Health & Telemetry (Sys*)**: Real-time extraction of system status parameters (`SystemParameter`), storage paths and thresholds (`StorageLocation`), and live system counters (`v_Live`).
- **Bad-Quality Tag Auditing**: Filter live samples that report communication failures or non-good quality (`QualityDetail <> 192` or `Quality = 1 AND QualityDetail = 10`), with bounded lookback queries (`GetLastGoodSample`) to determine when the tag last reported a good state.
- **Dual Compatibility**: Operates directly with the secured `MsSqlEngine` or with legacy `ISql` implementations.

---

## 2. Cybersecurity & Credential Protection

In accordance with AuditBase security guidelines:
- **In-Memory Security (RAM)**: The SQL Server connection string is never kept in plain text. It is encrypted immediately in the constructor using `Encryption.Encrypt(connectionString, MachineInfo.Hash(32))` (AES-256-CBC with PBKDF2 key derivation).
- **Hardware-Binding**: The encryption key is derived dynamically from immutable machine identifiers (`UUID`, `BiosSerial`, `BaseBoardId`), ensuring that raw memory dumps cannot be reused or deciphered on other machines.
- **Sensitive Parameter Filtering**: Queries reading `SystemParameter` automatically exclude any parameters containing `Password`, `Secret`, or `Key`.

---

## 3. Usage Examples

### 3.1 Initialization and Repository Usage
```csharp
using Axl.Base.Historian.WW.Data;
using Axl.Base.Historian.WW.Interfaces;
using Axl.Base.Historian.WW.Services;
using Axl.Base.Historian.WW.Enums;

string connStr = "Server=192.168.1.50;Database=Runtime;User Id=otms_reader;Password=SecretPass123;";

// 1. Initialize secured SQL engine
var engine = new MsSqlEngine(connStr);

// 2. Validate connectivity
var check = engine.TestConnection(timeoutSeconds: 10);
if (!check.IsSuccess)
{
    Console.WriteLine($"Connection failed: {check.Error}");
    return;
}

// 3. Initialize repository for diagnostics and licensing
IWWHistorianRepository repo = new WWHistorianRepository(engine);

// 4. Query capacity and license utilization
var licenseResult = repo.GetLicensedTagDetails();
if (licenseResult.IsSuccess)
{
    foreach (var lic in licenseResult.Value)
    {
        Console.WriteLine($"{lic.TagType}: {lic.TagCount}/{lic.LicensedTags} ({lic.UtilizationPercent}%) - Violation: {lic.IsViolation}");
    }
}
```

### 3.2 Live and Historical Values (WWHistorianService)
```csharp
IWWHistorian historian = new WWHistorianService(engine, chunkSize: 100);

var tags = new List<string> { "Pump01.Speed", "Boiler01.Temp" };

// Live values
var liveResult = await historian.GetLiveValuesAsync(tags);
if (liveResult.IsSuccess)
{
    foreach (var tag in liveResult.Value)
    {
        Console.WriteLine($"{tag.Tag}: {tag.Valor} {tag.Unit} (Quality: {tag.Quality})");
    }
}

// Historical values (cyclic)
DateTime end = DateTime.Now;
DateTime start = end.AddHours(-1);
var historyResult = await historian.GetHistoricalValuesAsync(tags, start, end, cycleCount: 60);
```

### 3.3 Bad-Quality Tags and Last Good Sample Lookup
```csharp
// Retrieve live tags with non-good quality
var badTagsResult = repo.GetBadQualityTags(BadTagFilterMode.AnyNotGood, maxRows: 100);
if (badTagsResult.IsSuccess)
{
    foreach (var bad in badTagsResult.Value)
    {
        Console.WriteLine($"Bad Tag: {bad.TagName} (Quality: {bad.Quality}, Detail: {bad.QualityDetail})");

        // Lookup last good sample within a 7-day window
        var lastGood = repo.GetLastGoodSample(bad.TagName, lookbackDays: 7);
        if (lastGood.IsSuccess && lastGood.Value != null)
        {
            Console.WriteLine($"  Last Good: {lastGood.Value.DateTime} = {lastGood.Value.Value}");
        }
    }
}
```

---

## 4. `IWWHistorianRepository` Method Reference

| Method | Description |
| :--- | :--- |
| `TestConnection(timeoutSeconds)` | Checks database connectivity via a fast lightweight query (`SELECT 1`). |
| `GetLicensedTagDetails(topRows)` | Retrieves tag counts, license limits, and usage percentage per tag type (`faaLicensedTagDetails()`). |
| `GetSystemParameters(topRows)` | Retrieves non-sensitive runtime parameters (excluding secrets and keys). |
| `GetStorageLocations(topRows)` | Retrieves storage folder configuration (Circular, Alternate, Buffer, Permanent) and thresholds. |
| `GetSystemTagsLive(maxTags)` | Retrieves live values for system tags (`Sys*`) including data acquisition rates and counters. |
| `GetBadQualityTags(mode, maxRows)` | Retrieves live tags with bad quality according to Legacy or AnyNotGood rules. |
| `GetLastGoodSample(tag, days, utc)` | Searches `History` for the most recent sample with `Quality = 0` inside the lookback window. |
| `GetLastSample(tag, days)` | Searches `History` for the most recent sample of any quality for diagnostic purposes. |
| `GetTagTypeCounts()` | Returns total configured counts for Analog, Discrete, and String tags in the catalog. |
| `GetQualityDistribution()` | Aggregates all live tags by `Quality` and `QualityDetail`. |

---
*Version: 1.1.0*
