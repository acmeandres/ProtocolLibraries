# Axl.Base.Database.MSSQL

Librería de acceso a datos para Microsoft SQL Server, optimizada para alto rendimiento e inserciones masivas mediante `SqlBulkCopy`. Implementa las interfaces `ISql` e `ICheckable`.

## Configuración e Inicialización

La librería permite la inicialización mediante un string de conexión completo, permitiendo configurar opciones avanzadas de seguridad y rendimiento.

### Constructor

```csharp
public MsSQL(string connectionString, string name = "MsSQL", int timeout = 30)
```

- **connectionString**: Cadena de conexión estándar de SQL Server.
- **name**: Identificador de la instancia.
- **timeout**: Tiempo de espera predeterminado para comandos.

> [!IMPORTANT]
> **Seguridad en Memoria (RAM):** El string de conexión se encripta inmediatamente en el constructor utilizando AES-256 y una semilla única del equipo. Solo se desencripta temporalmente al momento de abrir una conexión, minimizando la exposición de credenciales en memoria RAM.

## Integración Unificada (SqlCtr)

Para facilitar el manejo de servicios de base de datos, se recomienda usar el modelo `SqlCtr`:

```csharp
// Configuración mediante Connection String (Recomendado)
// Soporta opciones avanzadas: Pooling, Connect Timeout, Encrypt, TrustServerCertificate, etc.
var connString = "Server=server,1433;Initial Catalog=DB;User Id=user;Password=pass;Pooling=true;Max Pool Size=100;Connect Timeout=30;Encrypt=True;TrustServerCertificate=True;";
var provider = new msSQL(connString, "ProdDB");

var context = new SqlCtr(provider, provider);

// Uso
var health = await context.Check.CheckAsync();
if (health.IsSuccess) {
    var data = await context.Sql.GetList<MyModel>("SELECT * FROM Table");
}
```

## Inserción y Sincronización Masiva (Bulk/Upsert/BulkMerge)

#### `BulkInsert(string tableName, DataTable data)`
Utiliza `SqlBulkCopy` con `BatchSize = 5000` para máximo rendimiento.

#### `BulkMerge(DataTable dataTable, string destinationTable, string[] keyColumns, string[] updateColumns = null, string[] ignoreColumns = null, int batchSize = 10000, int? timeoutSeconds = null)`
#### `BulkMerge<T>(string destinationTable, IEnumerable<T> data, string[] keyColumns, string[] updateColumns = null, string[] ignoreColumns = null, int batchSize = 10000, int? timeoutSeconds = null)`
Ejecuta un MERGE/UPSERT masivo de alta velocidad en SQL Server:
- Crea una tabla temporal `#TempMerge_...` basada en el esquema de la tabla de destino seleccionando solo las columnas válidas (excluyendo `ignoreColumns`).
- Copia masivamente los registros a la tabla temporal mediante `SqlBulkCopy`.
- Ejecuta una sentencia SQL `MERGE INTO destination USING #temp ON (keys) WHEN MATCHED UPDATE WHEN NOT MATCHED INSERT` dentro de una transacción atómica.
- Permite especificar columnas a actualizar (`updateColumns`), o por defecto actualiza todas las columnas no clave.
- **Retorno:** `Task<Result<int>>` con el total de filas afectadas.

#### `Upsert<T>(string tableName, IEnumerable<T> data, string[] keyColumns)`
Realiza una operación MERGE atómica en el servidor utilizando una tabla temporal staging.

## Helpers de Diccionario
Incluye métodos estáticos para extracción segura de tipos desde diccionarios de resultados:
- `DictString(dict, "key")`
- `DictInt(dict, "key")`
- `DictDouble(dict, "key")`
- `DictDateTime(dict, "key")`

---
*Versión: 1.1.10*
