# Axl.Base.Epo

Librería de extracción, auditoría y métricas para **McAfee / Trellix ePO (ePolicy Orchestrator)** sobre Microsoft SQL Server, desarrollada para los ecosistemas de AuditBase y OTMS.

## 1. Explicación Técnica y Funcional

`Axl.Base.Epo` proporciona una capa de acceso a datos de alto rendimiento optimizada para bases de datos ePO (como `ePO_CCEPO1`), corrigiendo inconsistencias históricas de esquema y problemas de duplicidad de datos:
- **Mapeo del Árbol de Sistemas (`GroupPath`)**: Recorre y mapea la jerarquía organizacional (`EPOBranchNode.NodeTextPath`) en todas las consultas, permitiendo la segmentación por departamentos y ubicaciones sin depender de prefijos en el nombre de los equipos.
- **Deduplicación de Nodos**: Maneja con precisión equipos re-registrados en el Árbol de Sistemas seleccionando el nodo con reporte más reciente (`Rn = 1` particionado por `ComputerName` y ordenado por `LastUpdate DESC`).
- **Uniones Estables mediante `AgentGUID`**: Garantiza la integridad referencial al verificar la aplicación de directivas (`EPOAssignedPolicy`), evitando la duplicación de filas causada por el emparejamiento con nombres mutables de computadoras.

### Flujo de Operación
1. **Inicialización del Motor (`MsSqlEngine`)**: La cadena de conexión en texto plano se cifra en memoria RAM utilizando AES-256 vinculado a los identificadores del hardware.
2. **Validación de Conectividad**: Comprobación rápida de estado mediante `TestConnection()` antes de ejecutar operaciones por lotes.
3. **Ejecución y Mapeo**: Los datos consultados a través de `IEpoRepository` mapean los registros de `SqlDataReader` en modelos DTO fuertemente tipados envueltos en `Result<T>`.

---

## 2. Ciberseguridad & Protección de Credenciales

En cumplimiento con las normas de seguridad de AuditBase:
- **Seguridad en Memoria (RAM)**: La cadena de conexión a SQL Server nunca se mantiene en texto plano. Se encripta inmediatamente en el constructor mediante `Encryption.Encrypt(connectionString, MachineInfo.Hash(32))` (AES-256-CBC con derivación de claves PBKDF2).
- **Vinculación a Hardware (Hardware-Binding)**: La clave de cifrado se deriva dinámicamente de identificadores inmutables de la máquina (`UUID`, `BiosSerial`, `BaseBoardId`), garantizando que los volcados de memoria sin procesar no puedan ser reutilizados ni descifrados en otros equipos.
- **Desencriptación Just-In-Time**: La desencriptación ocurre exclusivamente durante la ventana efímera en la que se abre el socket de conexión de red y se destruye de inmediato al cerrar el bloque `using (SqlConnection)`.

---

## 3. Ejemplos de Uso

### Inicialización y Prueba de Conexión
```csharp
using Axl.Base.Epo.Data;
using Axl.Base.Epo.Repositories;
using Axl.Base.Interfaces; // ILog

// Cadena de conexión estándar de SQL Server
string connStr = "Server=10.147.17.136;Database=ePO_CCEPO1;User Id=sa;Password=Password1;";
ILog log = null; // O la implementación correspondiente de ILog

// 1. Inicializar el motor seguro SQL
var engine = new MsSqlEngine(connStr, log);

// 2. Validar conectividad
var check = engine.TestConnection(timeoutSeconds: 10);
if (!check.IsSuccess)
{
    Console.WriteLine($"Error de conexión: {check.Error}");
    return;
}

// 3. Inicializar el repositorio
IEpoRepository repo = new EpoRepository(engine);
```

### Consultar Versión del Producto Antivirus y Contenido (DAT)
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

### Consultar Equipos sin Antivirus
```csharp
var noAvResult = repo.GetNodesWithoutAntivirus();
if (noAvResult.IsSuccess)
{
    foreach (var node in noAvResult.Value)
    {
        Console.WriteLine($"Sin antivirus: {node.Equipo} ({node.OSType}) en {node.GroupPath}");
    }
}
```

### Gráficos de Cumplimiento (Compliance Pies)
```csharp
using Axl.Base.Epo.Enums;

var pieResult = repo.GetCompliancePie(EpoComplianceFeature.AmcoreContent, staleDays: 30);
if (pieResult.IsSuccess)
{
    foreach (var slice in pieResult.Value)
    {
        // ChartColor: 1 = Cumple, 0 = No cumple, 2 = Desactualizado (>staleDays), -1 = Desconocido
        Console.WriteLine($"Grupo: {slice.GroupPath} | Color: {slice.ChartColor} | Razón: {slice.Reason} | Total: {slice.Conteo}");
    }
}
```

### Detalle Completo de Cumplimiento por Equipo (Todas las características)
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

## 4. Referencia de Métodos en `IEpoRepository`

| Método | Descripción |
| :--- | :--- |
| `TestConnection(timeoutSeconds)` | Verifica la conectividad con la base de datos mediante una consulta rápida y liviana (`SELECT 1`). |
| `GetAntivirusProducts()` | Obtiene la versión del producto antivirus instalado, versión del motor, versión del DAT y fecha del DAT (Query 1). |
| `GetNodesWithoutAntivirus()` | Lista los equipos administrados que no tienen instalado ningún software de antivirus reconocido (Query 1b). |
| `GetCompliancePie(feature, staleDays)` | Devuelve la distribución de estados agrupada para los gráficos circulares de cumplimiento (Query 2). |
| `GetPolicyComplianceSummary()` | Resume el estado general de aplicación de directivas por grupo del árbol (Query 3). |
| `GetPolicyComplianceByComputer()` | Retorna el recuento de aplicación de directivas (TT, Success, Fails, Unknown) por equipo (Query 4). |
| `GetScanDurations(scanType, start, end)` | Retorna las cubetas de distribución de tiempo del último escaneo completado (rápido o completo) (Query 5). |
| `GetEquipmentCounts()` | Retorna el conteo total de equipos administrados, máquinas Windows y con AV instalado por rama (Query 6). |
| `GetComplianceDetails()` | Matriz exhaustiva con banderas de cumplimiento y razones en los 8 módulos de seguridad (Query 7). |
| `GetUnenforcedPolicies()` | Detalle individual de directivas asignadas que no están aplicadas por equipo (Query 8). |
| `GetUnenforcedPoliciesSummary()` | Resumen agrupado de directivas no aplicadas por cantidad de computadoras afectadas (Query 8b). |

---
*Versión: 1.0.0*
