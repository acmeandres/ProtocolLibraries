# Axl.Base.Background

Standardized thread and background task management library for Windows Services, Daemons, and long-running acquisition engines. Features the **Builder + Factory** pattern, graceful shutdown, transparent retries, and re-entrancy protection.

## Features
- **Multi-Framework**: Fully compatible with .NET 4.0 (`Microsoft.Bcl.Async`) and .NET 4.5.2+.
- **Fluent Builder (`BackgroundTaskBuilder`)**: Expressive, type-safe creation of background tasks with retry policies and callbacks.
- **Task Factory (`BackgroundTaskFactory`)**: Pre-packaged templates for fixed periodic, adaptive backoff, and daily scheduled tasks.
- **Service Orchestrator Builder (`BackgroundServiceManagerBuilder`)**: Centralized task container with graceful shutdown and emergency stop (Kill Switch) handlers.
- **Re-entrancy Protection**: Prevents a task from overlapping itself if a work cycle takes longer than the configured interval.
- **Async & Sync Support**: Native handling of both `Action` and `Func<Task>` execution delegates.

---

## Architecture & Design Patterns

```mermaid
graph TD
    subgraph 1. Task Creation
        TB[BackgroundTaskBuilder] --> BT[BackgroundTask]
        TF[BackgroundTaskFactory] --> BT
        TF --> P1[CreatePeriodic / CreatePeriodicAsync]
        TF --> P2[CreateAdaptive / CreateAdaptiveAsync]
        TF --> P3[CreateDaily]
    end

    subgraph 2. Orchestration
        MB[BackgroundServiceManagerBuilder] --> BSM[BackgroundServiceManager]
        BSM --> OR1[StartAll]
        BSM --> OR2[StopAll - Graceful Shutdown]
        BSM --> OR3[RequestStop - Emergency Kill Switch]
    end
```

---

## Usage Examples

### 1. Fluent Task Builder (`BackgroundTaskBuilder`)

```csharp
using Axl.Base.Background;

var acquisitionTask = BackgroundTaskBuilder.Create("TelemetryAcquisition")
    .EverySeconds(30)                                    // Or .EveryMinutes(5), .EveryHours(1)
    .WithAsyncAction(async () => {
        await DoHeavyTelemetryWorkAsync();
    })
    .WithRetry(maxRetries: 3, retryDelayMs: 2000)        // Automatic retry with delay
    .WithLogger(logger)
    .OnSuccess(() => logger.Info("Telemetry sync completed."))
    .OnFailure(ex => logger.Error($"Sync failed: {ex.Message}"))
    .Build();
```

### 2. Task Factory (`BackgroundTaskFactory`)

```csharp
// 1. Periodic Fixed Task (every 5 seconds)
var heartbeatTask = BackgroundTaskFactory.CreatePeriodic(
    "Heartbeat", 
    intervalMs: 5000, 
    action: () => SendPing(), 
    log: logger
);

// 2. Adaptive Backoff Task (computes dynamic delays based on network state)
var adaptiveTask = BackgroundTaskFactory.CreateAdaptive(
    "AdaptiveSync",
    intervalProvider: () => isNetworkSlow ? 15000 : 3000,
    action: () => SyncData(),
    log: logger
);

// 3. Daily Scheduled Task (executes at 03:00 AM every day)
var dailyCleanup = BackgroundTaskFactory.CreateDaily(
    "DailyCleanup",
    targetTimeOfDay: TimeSpan.FromHours(3),
    action: () => PurgeOldLogs(),
    log: logger
);
```

### 3. Service Orchestrator Builder (`BackgroundServiceManagerBuilder`)

Used in Windows Services (`ServiceBase`) or continuous daemons:

```csharp
public partial class AcquisitionService : ServiceBase
{
    private BackgroundServiceManager _serviceManager;

    protected override void OnStart(string[] args)
    {
        _serviceManager = BackgroundServiceManagerBuilder.Create()
            .WithLogger(logger)
            .WithShutdownTimeoutSeconds(20)
            .RegisterTask(acquisitionTask)
            .RegisterTask(heartbeatTask)
            .RegisterTask(dailyCleanup)
            .OnEmergencyStop(() => this.Stop())          // Invoked if any task triggers a Kill Switch
            .Build();

        _serviceManager.StartAll();
    }

    protected override void OnStop()
    {
        _serviceManager.StopAll(timeoutMs: 20000);       // Waits gracefully for active tasks
    }
}
```

---

## Technical Details

### Re-entrancy Protection
Each task maintains internal synchronization flags. If an execution cycle takes longer than the scheduled interval, incoming timer triggers are dropped safely until the previous cycle finishes.

### Graceful Shutdown
When `StopAll()` is requested:
1. All timers are stopped immediately to prevent new executions.
2. The orchestrator enters a polling loop waiting for active tasks to conclude.
3. If tasks do not conclude before the grace period expires, a warning is logged and disposal is forced cleanly.

---
*Version: 1.1.5*
