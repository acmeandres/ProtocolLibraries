# Axl.Base.Historian.WW

Librería de integración, diagnóstico y telemetría para **Wonderware / AVEVA Historian** (base de datos Runtime) sobre Microsoft SQL Server, desarrollada para los ecosistemas AuditBase y OTMS.

## 1. Explicación Técnica y Funcional

`Axl.Base.Historian.WW` proporciona una capa de acceso a datos de alto rendimiento optimizada para entornos AVEVA / Wonderware Historian, combinando la adquisición de datos de proceso con monitoreo profundo de la salud del sistema:
- **Motor Seguro en Memoria RAM (`MsSqlEngine`)**: La cadena de conexión se cifra en memoria mediante AES-256 vinculado al hardware de la máquina (`MachineInfo.Hash`), descifrándose exclusivamente en el instante de abrir la conexión física.
- **Comprobación Rápida de Conexión**: Método `TestConnection()` (`SELECT 1`) para validación antes de operaciones en lote.
- **Capacidad y Licenciamiento**: Lee el uso de licencias y límites de etiquetas desde la función nativa `faaLicensedTagDetails()`, calculando automáticamente porcentajes de utilización y detectando violaciones de cuota.
- **Salud del Sistema y Telemetría (`Sys*`)**: Extracción en tiempo real de parámetros del sistema (`SystemParameter`), rutas y umbrales de almacenamiento (`StorageLocation`) y variables de rendimiento (`v_Live`).
- **Auditoría de Etiquetas de Mala Calidad**: Filtra etiquetas en vivo con fallas de comunicación o calidad no óptima (`QualityDetail <> 192` o `Quality = 1 AND QualityDetail = 10`), con consultas acotadas (`GetLastGoodSample`) para ubicar la última muestra válida.
- **Doble Compatibilidad**: Permite uso autónomo mediante el motor `MsSqlEngine` o mediante implementaciones previas de `ISql`.

---

## 2. Ciberseguridad & Protección de Credenciales

En cumplimiento con los lineamientos de seguridad de AuditBase:
- **Seguridad en Memoria (RAM)**: La cadena de conexión a SQL Server no permanece en texto plano. Se encripta en el constructor con `Encryption.Encrypt(connectionString, MachineInfo.Hash(32))` (AES-256-CBC con derivación PBKDF2).
- **Vinculación a Hardware**: La clave de cifrado se deriva dinámicamente de identificadores inmutables de la máquina (`UUID`, `BiosSerial`, `BaseBoardId`), impidiendo el descifrado en otros entornos ante volcados de memoria.
- **Filtrado de Parámetros Sensibles**: Las consultas a `SystemParameter` excluyen automáticamente nombres que contengan `Password`, `Secret` o `Key`.

---

## 3. Ejemplos de Uso

### 3.1 Inicialización y Uso del Repositorio
```csharp
using Axl.Base.Historian.WW.Data;
using Axl.Base.Historian.WW.Interfaces;
using Axl.Base.Historian.WW.Services;
using Axl.Base.Historian.WW.Enums;

string connStr = "Server=192.168.1.50;Database=Runtime;User Id=otms_reader;Password=SecretPass123;";

// 1. Inicializar motor seguro
var engine = new MsSqlEngine(connStr);

// 2. Verificar conectividad
var check = engine.TestConnection(timeoutSeconds: 10);
if (!check.IsSuccess)
{
    Console.WriteLine($"Error de conexión: {check.Error}");
    return;
}

// 3. Inicializar repositorio de diagnóstico y licencias
IWWHistorianRepository repo = new WWHistorianRepository(engine);

// 4. Consultar capacidad y utilización de licencias
var licResult = repo.GetLicensedTagDetails();
if (licResult.IsSuccess)
{
    foreach (var lic in licResult.Value)
    {
        Console.WriteLine($"{lic.TagType}: {lic.TagCount}/{lic.LicensedTags} ({lic.UtilizationPercent}%) - Violación: {lic.IsViolation}");
    }
}
```

### 3.2 Adquisición en Vivo e Histórica (WWHistorianService)
```csharp
IWWHistorian historian = new WWHistorianService(engine, chunkSize: 100);

var tags = new List<string> { "Pump01.Speed", "Boiler01.Temp" };

// Valores en vivo
var liveResult = await historian.GetLiveValuesAsync(tags);
if (liveResult.IsSuccess)
{
    foreach (var tag in liveResult.Value)
    {
        Console.WriteLine($"{tag.Tag}: {tag.Valor} {tag.Unit} (Calidad: {tag.Quality})");
    }
}

// Valores históricos (cíclico)
DateTime end = DateTime.Now;
DateTime start = end.AddHours(-1);
var historyResult = await historian.GetHistoricalValuesAsync(tags, start, end, cycleCount: 60);
```

### 3.3 Etiquetas de Mala Calidad y Búsqueda de Última Muestra Buena
```csharp
// Obtener etiquetas en vivo con calidad no óptima
var badTagsResult = repo.GetBadQualityTags(BadTagFilterMode.AnyNotGood, maxRows: 100);
if (badTagsResult.IsSuccess)
{
    foreach (var bad in badTagsResult.Value)
    {
        Console.WriteLine($"Mala calidad: {bad.TagName} (Quality: {bad.Quality}, Detail: {bad.QualityDetail})");

        // Buscar última muestra buena en ventana de 7 días
        var lastGood = repo.GetLastGoodSample(bad.TagName, lookbackDays: 7);
        if (lastGood.IsSuccess && lastGood.Value != null)
        {
            Console.WriteLine($"  Última muestra buena: {lastGood.Value.DateTime} = {lastGood.Value.Value}");
        }
    }
}
```

---

## 4. Referencia de Métodos en `IWWHistorianRepository`

| Método | Descripción |
| :--- | :--- |
| `TestConnection(timeoutSeconds)` | Verifica la conectividad con la base de datos mediante consulta rápida (`SELECT 1`). |
| `GetLicensedTagDetails(topRows)` | Consulta conteo de etiquetas, límites de licencias y porcentaje de uso (`faaLicensedTagDetails()`). |
| `GetSystemParameters(topRows)` | Consulta parámetros de configuración no sensibles (excluyendo contraseñas y llaves). |
| `GetStorageLocations(topRows)` | Obtiene rutas y umbrales de carpetas de almacenamiento (Circular, Alternate, Buffer, Permanent). |
| `GetSystemTagsLive(maxTags)` | Consulta valores en vivo de variables de sistema (`Sys*`), tasas de adquisición y contadores de error. |
| `GetBadQualityTags(mode, maxRows)` | Obtiene etiquetas en vivo con mala calidad bajo reglas Legacy o AnyNotGood. |
| `GetLastGoodSample(tag, days, utc)` | Busca en `History` la muestra más reciente con `Quality = 0` dentro del rango temporal. |
| `GetLastSample(tag, days)` | Busca en `History` la última muestra registrada de cualquier calidad para diagnóstico. |
| `GetTagTypeCounts()` | Retorna el desglose de etiquetas configuradas en el catálogo (Analog, Discrete, String, Total). |
| `GetQualityDistribution()` | Agrupa el total de muestras en vivo por código de calidad (`Quality`, `QualityDetail`). |

---
*Versión: 1.1.0*
