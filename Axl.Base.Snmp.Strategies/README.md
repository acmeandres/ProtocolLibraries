# Axl.Base.Snmp.Strategies

Motor desacoplado y extensible para adquisición de telemetría y monitoreo de dispositivos vía **SNMP (v1 / v2c / v3)** implementando el **Patrón Strategy**.

## Características Principales

1. **Desacoplamiento Absoluto (Zero Code Modification):**
   - Agrega nuevos fabricantes (Cisco, Schneider/APC, Fortinet, Eaton, etc.) registrando una estrategia o inyectando un `DynamicSnmpStrategy<TResult>` en tiempo de ejecución.
2. **Auto-Descubrimiento y Matching:**
   - Resuelve automáticamente la estrategia correcta examinando `SysObjectId` o `SysDescr` del dispositivo.
3. **Optimización de Round-trips:**
   - Consolida en un solo `SNMP GET` masivo todos los escalares requeridos antes de ejecutar los `WALK` sobre subárboles tabulares específicos.
4. **Manejo Dinámico de Fallbacks:**
   - Permite consultar escalares alternativos (`ctx.GetScalar(primaryOid, fallbackOid1, fallbackOid2)`).
5. **Compatibilidad:**
   - Compila contra `.NET Framework 4.0` y `.NET Framework 4.5+`.

---

## Arquitectura

```
                        +----------------------------+
                        |    SnmpStrategyEngine<T>   |
                        +--------------+-------------+
                                       |
                   +-------------------+-------------------+
                   |                                       |
        +----------v-----------+               +-----------v----------+
        | SnmpStrategyRegistry |               |     ISnmpService     |
        +----------+-----------+               +----------------------+
                   |
     +-------------+-------------+
     |                           |
+----v--------------------+ +----v--------------------+
|  StandardMib2Strategy   | | DynamicSnmpStrategy<T>  |
|  (Universal Switches)   | |  (Fluent / Inyectable)  |
+-------------------------+ +-------------------------+
```

---

## Ejemplos de Uso

### 1. Inyección Dinámica (Fluent API sin crear clases)

```csharp
var customStrategy = new DynamicSnmpStrategy<UpsMetrics>("ApcSmartUpsStrategy")
    .WithPriority(100)
    .WhenSysDescrContains("Smart-UPS")
    .AddScalar("1.3.6.1.4.1.318.1.1.1.2.2.1.0") // Batería %
    .AddScalar("1.3.6.1.4.1.318.1.1.1.2.2.2.0") // Temperatura C
    .Map(ctx => new UpsMetrics
    {
        Name = ctx.SysName,
        BatteryPercent = int.Parse(ctx.GetScalar("1.3.6.1.4.1.318.1.1.1.2.2.1.0") ?? "0"),
        Temperature = double.Parse(ctx.GetScalar("1.3.6.1.4.1.318.1.1.1.2.2.2.0") ?? "0")
    });

var registry = new SnmpStrategyRegistry<UpsMetrics>();
registry.Register(customStrategy);

var engine = new SnmpStrategyEngine<UpsMetrics>(registry: registry);
var result = engine.Execute(new SnmpTarget
{
    Host = "10.147.17.50",
    Version = 3,
    User = "axl",
    AuthPassword = "Password123"
});

if (result.IsSuccess)
{
    Console.WriteLine($"UPS: {result.Value.Name} - Batería: {result.Value.BatteryPercent}%");
}
```

### 2. Catálogos de Estrategias Listas para Usar (Pre-built Catalogs)

La librería incluye catálogos estáticos organizados por dominio:

- **`HostPerformanceStrategies`** (Servidores y PCs mapeados a `Performance` de `PC.cs`):
  - `HostPerformanceStrategies.Windows()`: Monitoreo de Windows (CPU Cores, RAM, Discos) vía `HOST-RESOURCES-MIB`.
  - `HostPerformanceStrategies.Linux()`: Monitoreo de Linux (Ubuntu, Debian, RHEL, Alpine) vía `UCD-SNMP-MIB` + `hrStorage`.
  - `HostPerformanceStrategies.CreateDefaultRegistry()`: Registro combinado con prioridades y resolución automática.

- **`PrinterStrategies`** (Impresoras mapeadas a `PrinterDeviceInfo`):
  - `PrinterStrategies.Epson()`: Mapeo de tanques continuos EcoTank, seriales y contadores.
  - `PrinterStrategies.StandardPrinterMib()`: Estándar RFC 3805 / RFC 1759.
  - `PrinterStrategies.CreateDefaultRegistry()`: Resolución inteligente con fallback RFC 3805.

- **`NetworkSwitchStrategies`** (Switches y Routers mapeados a `NetworkSwitchMetrics`):
  - `NetworkSwitchStrategies.Cisco()`: Switches y routers Cisco (Catalyst, Nexus, ISR).
  - `NetworkSwitchStrategies.Extreme()`: Switches Extreme Networks (Summit, EXOS, VSP).
  - `NetworkSwitchStrategies.AsusRouter()`: Routers y gateways Asus / AsusWRT.
  - `NetworkSwitchStrategies.StandardMib2()`: RFC 1213 / IF-MIB universal.
  - `NetworkSwitchStrategies.CreateDefaultRegistry()`: Resolución por fabricante con fallback MIB-II.

```csharp
// Ejemplo de consumo inmediato de un catálogo pre-construido:
var pcRegistry = HostPerformanceStrategies.CreateDefaultRegistry();
var engine = new SnmpStrategyEngine<Performance>(registry: pcRegistry);

var result = engine.Execute(new SnmpTarget
{
    Host = "127.0.0.1",
    Version = 2,
    Community = "public"
});
```

---

### 3. Creación de una Estrategia Fuertemente Tipada

```csharp
public class CiscoSwitchStrategy : ISnmpStrategy<NetworkSwitchMetrics>
{
    public string Name => "Cisco Catalyst Strategy";
    public int Priority => 50;

    public bool CanHandle(string sysObjectId, string sysDescr) =>
        sysObjectId.StartsWith("1.3.6.1.4.1.9.") || sysDescr.Contains("Cisco");

    public IEnumerable<string> GetScalarOids() => new[] { "1.3.6.1.4.1.9.9.109.1.1.1.1.5.1" }; // CPU 5min
    public IDictionary<string, string> GetTableRoots() => new Dictionary<string, string>
    {
        { "ifTable", "1.3.6.1.2.1.2.2.1" }
    };

    public NetworkSwitchMetrics BuildResult(SnmpExecutionContext context)
    {
        // Parseo con fallbacks garantizados
        return new NetworkSwitchMetrics { ... };
    }
}
```
