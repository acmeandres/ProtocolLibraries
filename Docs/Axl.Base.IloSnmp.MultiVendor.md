# Mapeo de OIDs SNMP Multi-Vendor y Estrategia Fallback

## 1. OIDs Estándar Universales (MIB-II)
Estos OIDs responden en prácticamente cualquier dispositivo de red o servidor con SNMP habilitado:
- `1.3.6.1.2.1.1.1.0` (sysDescr): Descripción del sistema / OS / Modelo
- `1.3.6.1.2.1.1.2.0` (sysObjectID): ID del fabricante (Vendor Enterprise OID)
- `1.3.6.1.2.1.1.3.0` (sysUpTime): Tiempo de actividad
- `1.3.6.1.2.1.1.5.0` (sysName): Nombre de host del dispositivo

## 2. Prefijos de Fabricante (sysObjectID Enterprise)
- **HPE / Compaq**: `1.3.6.1.4.1.232`
- **Dell (iDRAC / OpenManage)**: `1.3.6.1.4.1.674`
- **Lenovo (XClarity / IMM)**: `1.3.6.1.4.1.19046` o `1.3.6.1.4.1.2.6.159`
- **Cisco Systems**: `1.3.6.1.4.1.9`
- **ASUS Router**: Generalmente MIB-II estándar o Linux NET-SNMP `1.3.6.1.4.1.8072`

## 3. OIDs de Diagnóstico y Salud por Fabricante
### HPE ProLiant (iLO)
- Salud Global: `1.3.6.1.4.1.232.6.1.3.0` (cpqHeSysStatus)
- Consumo Watts: `1.3.6.1.4.1.232.9.2.2.1.0` (cpqPwrSmPwrWatts)
- Estado Encendido: `1.3.6.1.4.1.232.9.2.2.3.0` (cpqPwrSmPwrState)
- Salud Memoria (DIMM): `1.3.6.1.4.1.232.6.2.14.4.0` (cpqHeResilientMemCondition)
- Salud Smart Array (Discos): `1.3.6.1.4.1.232.3.1.3.0` (cpqDaCntlrCondition)
- ROM Firmware: `1.3.6.1.4.1.232.1.2.2.4.0` (cpqSiSysRomVer)

### Dell PowerEdge (iDRAC)
- Salud Global: `1.3.6.1.4.1.674.10892.5.2.1.0` (globalSystemStatus) o `1.3.6.1.4.1.674.10892.1.200.10.1.2.1`
- Consumo Watts: `1.3.6.1.4.1.674.10892.5.4.600.30.1.6.1` (Instantaneous Headroom/Power)
- Salud Memoria: `1.3.6.1.4.1.674.10892.5.4.1100.50.1.5.1` (memoryDeviceStatus)
- Salud Discos/Storage: `1.3.6.1.4.1.674.10892.5.5.1.20.130.1.1.38.1` (virtualDiskRollupStatus)
- ROM Firmware / BIOS: `1.3.6.1.4.1.674.10892.5.1.1.8.0` (systemBIOSVersion)

### Genérico / MIB-II / Host Resources (RFC 2790 / RFC 1213)
- Firmware / Versión: `1.3.6.1.2.1.1.1.0` (sysDescr)
- Interfaces de Red: `1.3.6.1.2.1.2.2.1` (ifTable: .2 Descr, .8 OperStatus)
- CPU / Procesadores: `1.3.6.1.2.1.25.3.3.1.2` (hrProcessorLoad)
