# Axl.Base.Orchestrator.Mqtt 📡

Library for dynamic MQTT topic routing, autonomous subscription management, in-memory credential encryption, and auto-reconnection resilience. Fully compatible with legacy and modern MQTT implementations.

## Features
- **Fluent Orchestrator Builder (`MqttOrchestratorBuilder`)**: Declarative configuration combining MQTT client setup and topic routing handlers.
- **Transport Factory (`MqttServiceFactory`)**: Decouples broker client creation (`Axl.Base.MqttNet` modern vs `Axl.Base.Mqtt` legacy net40).
- **Dual Compatibility**: Operates seamlessly with `Axl.Base.Mqtt` (M2Mqtt) and `Axl.Base.MqttNet` (MQTTnet) via `IMqttService`.
- **In-Memory Credential Encryption**: Broker passwords are encrypted with `MachineInfo.Hash(32)`.
- **Autonomous Subscriptions**: Collects required topics directly from registered `IMqttTopicHandler` strategies upon initial connection and reconnection.
- **Asynchronous Non-blocking Dispatch**: Dispatches incoming MQTT payloads to background tasks (`Task.Factory.StartNew`), ensuring the network listener loop remains unblocked.

---

## Architecture & Design Patterns

```mermaid
graph TD
    subgraph 1. Client Configuration & Transport
        MB[MqttClientBuilder] --> CFG[MqttClientConfig]
        CFG --> MF[MqttServiceFactory]
        MF --> S1[Axl.Base.MqttNet - Modern]
        MF --> S2[Axl.Base.Mqtt - Legacy net40]
    end

    subgraph 2. Orchestration
        OB[MqttOrchestratorBuilder] --> ORCH[MqttMessageOrchestrator]
        ORCH --> H1[Topic Handler A]
        ORCH --> H2[Topic Handler B]
        ORCH --> SUB[Auto-Subscribe on Connect/Reconnect]
        ORCH --> DISP[Async Non-Blocking Dispatch]
    end
```

---

## Usage Examples

### 1. Using `MqttOrchestratorBuilder` (Recommended)

```csharp
using Axl.Base.Orchestrator.Mqtt;
using Axl.Base.Orchestrator.Mqtt.Ports;

// 1. Declare topic handlers
public class TelemetryHandler : IMqttTopicHandler
{
    public string SubscriptionTopic => "SENSORS/+/TELEMETRY";
    public bool CanHandle(string topic) => topic.StartsWith("SENSORS/");

    public async Task HandleAsync(string topic, MqttData data, CancellationToken ct)
    {
        Console.WriteLine($"[Telemetry] {topic}: {data.Payload}");
        await Task.Yield();
    }
}

// 2. Build Orchestrator
var orchestrator = MqttOrchestratorBuilder.Create()
    .ConfigureBroker(b => b
        .WithBroker("192.168.1.10", 1883)
        .WithClientId("Gateway_01")
        .WithCredentials("scada_user", "encrypted_pass")
        .WithTls(allowUntrustedCertificates: true)
        .WithLastWill("gateways/status", payload: "OFFLINE", retain: true)
    )
    .RegisterHandler(new TelemetryHandler())
    .WithLogger(logger)
    .Build();

// 3. Connect broker client
orchestrator.SubscribeAllTopics();
```

### 2. Manual Transport Injection

```csharp
using Axl.Base.Common.Builders;
using Axl.Base.Common.Factories;

var clientConfig = MqttClientBuilder.Create()
    .WithBroker("broker.hivemq.com", 1883)
    .WithClientId("TestClient")
    .BuildConfiguration();

IMqttService mqttService = MqttServiceFactory.Create(clientConfig);

var orchestrator = MqttOrchestratorBuilder.Create()
    .WithClient(mqttService)
    .RegisterHandler(new TelemetryHandler())
    .Build();

mqttService.Connect();
```

---
*Version: 1.0.1*
