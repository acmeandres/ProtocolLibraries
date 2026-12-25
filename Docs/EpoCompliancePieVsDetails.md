# Especificación Técnica: `GetCompliancePie` vs `GetComplianceDetails` (Trellix / McAfee ePO)

### Propósito del Documento
Este documento clarifica la relación lógica, el modelo de datos y las diferencias de diseño entre el **Gráfico de Cumplimiento (`GetCompliancePie`)** y la **Grilla de Detalle de Nodos (`GetComplianceDetails`)** en la librería `Axl.Base.Epo`.

---

## 1. Resumen Ejecutivo (Para Frontend / Tooltips de Usuario)

* **`GetCompliancePie` (KPI / Semáforo de Riesgo Operativo):**  
  Mide la **postura de seguridad en tiempo real** de los equipos Windows que tienen el producto instalado. Si un equipo no se ha comunicado con ePO en los últimos 30 días (`staleDays`), **no se le otorga estado de cumplimiento**, reclasificándolo como **Stale (Inactivo / Sin comunicación)** porque sus firmas y políticas pueden estar obsoletas.

* **`GetComplianceDetails` (Inventario General de Auditoría):**  
  Es el **censo completo de todos los equipos registrados** en ePO (Windows, Linux, appliances, etc.). Muestra el último valor histórico crudo registrado (`1`, `0` o `NULL`) junto con la fecha exacta de su última comunicación (`LastCommunication`), sin reclasificar por inactividad.

> **Regla de Oro:** La suma de rebanadas de `GetCompliancePie` **no tiene por qué igualar** el total de filas de `GetComplianceDetails`. El gráfico es un *filtro cualificado de salud operativa*, mientras que la grilla es un *inventario bruto de activos*.

---

## 2. Comparativa de Métricas Reales (Base de Datos `ePO_CCEPO1`)

Esta tabla muestra los valores reales obtenidos directamente de la base de datos de producción y explica el origen exacto de cada diferencia:

| Métrica / Campo | `GetComplianceDetails` | `GetCompliancePie` | Razón de la Diferencia |
| :--- | :---: | :---: | :--- |
| **Total de Equipos Analizados** | **110** | **95** (en Amcore/ENS)<br>**98** (en WebControl) | `GetCompliancePie` filtra **solo Windows** (excluye 8 equipos no-Windows) y realiza `INNER JOIN` (excluye 7 equipos Windows sin módulo ENS reportado). `GetComplianceDetails` lista **todos los equipos** (110). |
| **Equipos Cumpliendo (Amcore / AV)** | **2** | **0** | En el Pie, los equipos que no se han comunicado en los últimos 30 días se reclasifican como **Stale (Naranja)** para no dar falsos positivos. |
| **Equipos No Cumpliendo (Amcore / AV)** | **93** | **1** | En el Pie, de los 93 que fallaban, 92 llevan > 30 días sin comunicarse y pasaron a **Stale**. Solo queda 1 activo en línea que no cumple. |
| **Equipos Stale (> 30 días sin reporte)** | *No existe columna* (muestra fecha real `LastCommunication`) | **94** | Es la categoría de contingencia del Pie para equipos que no reportan al agente ePO hace más de un mes. |
| **Equipos sin el Componente (`NULL`)** | **15** (con valor `NULL`) | **0** (Omitidos del gráfico) | `GetComplianceDetails` usa `LEFT JOIN` (conserva las filas con `NULL`), mientras que el Pie usa `INNER JOIN`. |

---

## 3. Matriz Comparativa Técnica de Consultas

| Característica | `GetCompliancePie` | `GetComplianceDetails` |
| :--- | :--- | :--- |
| **Objetivo** | Dashboard ejecutivo y KPIs de riesgo operativo. | Auditoría técnica y trazabilidad nodo por nodo. |
| **Sistemas Operativos** | **Solo Windows** (`C.OSType LIKE N'Windows%'`). Excluye Linux, Unix y appliances. | **Todos los SOs** registrados en el Árbol de Sistemas de ePO. |
| **Relación de Tablas** | **`INNER JOIN`** con la tabla del módulo (`AM_CustomProps`, `GS_CustomProps`, etc.). | **`LEFT JOIN`** con todas las tablas de módulos. |
| **Equipos sin Módulo ENS** | **Excluidos** del gráfico (no suman rebanadas). | **Incluidos** con valor `NULL` en las columnas correspondientes. |
| **Cálculo de Stale** | **Sí, activo.** Si `LastUpdate < NOW - staleDays`, se fuerza a código de color `2` (Naranja / Stale), anulando si el bit era `1`. | **No.** Expone el bit crudo (`1`, `0`, `NULL`) y la fecha real `LastCommunication`. |
| **Tipo de Resultado** | Agrupado y consolidado por `GroupPath`, `ChartColor`, `Reason` con un `Conteo`. | Lista detallada nodo por nodo (1 fila por equipo físico deduplicado). |

---

## 4. Códigos de Estado en `GetCompliancePie` (`ChartColor`)

El modelo `EpoComplianceChartItem.ChartColor` clasifica los equipos bajo la siguiente lógica SQL:

```sql
CASE 
    WHEN N.LastUpdate < DATEADD(day, -@staleDays, GETDATE()) THEN 2  -- Stale / Inactivo (> 30 días sin reporte)
    WHEN X.[ComplianceStatus] = 1 THEN 1                            -- Compliant / Al día (En línea y protegido)
    WHEN X.[ComplianceStatus] = 0 THEN 0                            -- Non-Compliant / En riesgo (En línea pero fallando)
    ELSE -1                                                         -- Unknown / No determinado
END AS ChartColor
```

| `ChartColor` | Color Visual | Estado | Significado Técnico |
| :---: | :---: | :--- | :--- |
| **`1`** | 🟢 Verde | **Compliant** | Equipo activo en los últimos 30 días con el módulo habilitado y firmas actualizadas. |
| **`0`** | 🔴 Rojo | **Non-Compliant** | Equipo activo en los últimos 30 días, pero con firmas viejas o motor de protección deshabilitado. |
| **`2`** | 🟠 Naranja | **Stale** | Equipo que lleva > 30 días sin comunicarse con el servidor ePO *(Riesgo: apagado, agente roto o desinstalado)*. |
| **`-1`** | ⚪ Gris | **Unknown** | Propiedad reportada como desconocida o inconsistente. |

---

## 5. Reconciliación Matemática (Comprobación Paso a Paso)

| Paso | Población de Equipos | Cantidad | Explicación |
| :---: | :--- | :---: | :--- |
| **1** | Total Nodos en `GetComplianceDetails` | **110** | Todos los equipos registrados en ePO. |
| **2** | Menos: Equipos No-Windows | **-8** | Linux, appliances u otros SOs no compatibles con ENS Windows. |
| **3** | Menos: Equipos Windows sin módulo ENS instalado | **-7** | Equipos que no tienen registro en `AM_CustomProps` (`NULL`). |
| **4** | **Total Nodos Evaluados en `GetCompliancePie`** | **95** | Población exacta con módulo activo reportando. |

### Desglose de las 95 Rebanadas del Pie:

| Rebanada del Gráfico | `ChartColor` | Conteo | Condición |
| :--- | :---: | :---: | :--- |
| Compliant (En línea) | `1` (Verde) | **0** | Cumple y `LastUpdate >= NOW - 30d`. |
| Non-Compliant (En línea) | `0` (Rojo) | **1** | Falla y `LastUpdate >= NOW - 30d`. |
| Stale (Sin comunicación) | `2` (Naranja) | **94** | `LastUpdate < NOW - 30d` (Cualquier valor de compliance). |
| **Suma Total del Gráfico** | — | **95** | **Coincide exactamente con la población de 95 equipos.** |

---

## 6. Recomendación de Implementación para el Frontend

Para evitar que el usuario final perciba una discrepancia entre ambas vistas:

1. **Añadir columna calculada / Badge en la Grilla de Detalles:**  
   En el frontend, para cada nodo de la grilla, calcular su estado con la misma regla de negocio:
   ```csharp
   public string GetNodeStatus(DateTime? lastComm, int? rawCompliance, int staleDays = 30)
   {
       if (!rawCompliance.HasValue) return "No Instalado / N/A";
       if (!lastComm.HasValue || lastComm.Value < DateTime.Now.AddDays(-staleDays)) return "Inactivo / Stale";
       return rawCompliance.Value == 1 ? "Cumple" : "No Cumple";
   }
   ```
2. **Interacción Drill-Down (Click en la Torta):**  
   Si el usuario hace clic en el sector **"Stale (94)"** del gráfico de torta, el frontend debe filtrar la grilla de detalles aplicando:  
   `LastCommunication < Now - 30 days` y `Módulo IS NOT NULL`. De esta forma verá exactamente los **94** registros correspondientes.
3. **Tooltip Explicativo en el Dashboard:**  
   > *"El gráfico evalúa la postura activa en equipos Windows con agente reportando en los últimos 30 días. Los equipos sin comunicación reciente se clasifican como Inactivos (Stale) para evitar falsos positivos de cumplimiento."*
