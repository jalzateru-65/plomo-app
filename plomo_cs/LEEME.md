# Construcciones a Plomo - HU01 a HU05, HU07 a HU10 y HU12 (Visual Studio, C# / Windows Forms)

Aplicación de escritorio con base de datos SQLite local.

- **HU01** obras y requerimientos de personal - **HU02** trabajadores y asignación
- **HU03** traslados con aprobación del CEO, historial y costo consolidado
- **HU04** registro diario de horas y asistencia, novedades e incapacidades, alerta de pendientes
- **HU05** requerimientos y costos de SST, verificación de requisitos al asignar o trasladar
- **HU10 (ingresos y costos fijos)** ingresos y costos fijos por obra y periodo quincenal
- **HU07** liquidación de nómina unificada multi-obra: desprendible único por trabajador (devengado, deducciones, neto), desglose por obra, estado `EN_REVISION`, auditoría y validación previa (traslados sin fecha, trabajadores sin tarifa)
- **HU08** costos totales y ganancia bruta por obra y periodo liquidado, comparación con el presupuesto contractual (alerta de sobrecosto) y exportación CSV compatible con Excel
- **HU09** tablero ejecutivo (CEO): comparativo entre obras, histórico por actividad y cuadrilla para cotizar, y proyección al reasignar presupuesto o reforzar personal
- **HU10 (autorización de nómina)** `EN_REVISION` -> `AUTORIZADA` (fecha y usuario) o `EN_AJUSTE` (con motivo y reenvío), bloqueo de edición y alerta a los 5 días hábiles sin autorizar (nunca se autoriza sola)
- **HU12** importación de `.csv`, `.tsv`, `.xlsx`, `.xls` y `.ods` (trabajadores, o ingresos y costos fijos si es contador) con reporte de filas inválidas/duplicadas, carga selectiva de las válidas y auditoría

## Requisitos
- Windows 10/11 de 64 bits
- Visual Studio 2022 (17.8 o superior) con la carga "Desarrollo de escritorio de .NET"
- SDK de .NET 8 (si Visual Studio dice que no encuentra "Microsoft.NET.Sdk")

## Abrir y ejecutar
1. Abrir `PlomoApp.sln`, esperar a que restaure el paquete NuGet `Microsoft.Data.Sqlite` (necesita internet).
2. Dejar `PlomoApp` como proyecto de inicio y pulsar **F5**.

**IMPORTANTE si ya habían probado la versión anterior:** cierren el programa y borren
`%LocalAppData%\PlomoApp\plomo.db` (péguenlo en el Explorador de archivos). Así se cargan los datos
de ejemplo nuevos (segunda obra, usuario de SST, direcciones con el formato nuevo).

## Usuarios de ejemplo (clave de todos: `demo12345`)
| Usuario | Rol | Qué hace |
|---|---|---|
| `ceo` | CEO / Contratista | Crea obras, aprueba o rechaza traslados, ve todo |
| `encargado1` | Encargado (OB-001) | Asigna personal, registra horas, novedades, solicita traslados |
| `encargado2` | Encargado (OB-002) | Igual, sobre su obra |
| `contador` | Contador | Registra ingresos y costos fijos, cierra periodos, ve alertas |
| `sst` | Profesional SST | Requerimientos y costos de seguridad, habilita requisitos SST |

## Recorrido sugerido para probarlo
1. `encargado1` > OB-001 > Asignar trabajador > **Andrés Mampostero**: la asignación se bloquea porque tiene
   el requisito SST pendiente (HU05).
2. `sst` > "Requisitos SST del personal" > Andrés > "Marcar requisito vigente".
3. `encargado1` vuelve a asignar a Andrés (ahora sí) y a Juan Mampostero.
4. `encargado1` > OB-001 > "Registro diario de horas": elegir un trabajador, guardar horas (prueben 9 horas
   ordinarias para ver el rechazo) y "Jornada estándar a los pendientes".
5. `encargado1` > "Novedades e incapacidades": registrar una incapacidad; después intenten registrar horas ese día.
6. `encargado1` > OB-001 > "Solicitar traslado..." hacia OB-002 con una fecha posterior a la de asignación.
7. `ceo` > aviso azul de la ventana principal > Traslados > Aprobar. Luego `encargado2` registra horas del trabajador en OB-002.
8. `contador` o `ceo` > "Costo de personal por periodo": se ve el costo repartido entre ambas obras y el total consolidado.
9. `contador` > OB-001 > "Ingresos y costos de la obra" > registrar ingreso y costo fijo.

## Apariencia
- Todas las ventanas llevan un marco de cinta amarilla y negra (`FormBase.cs`). Su grosor es `Marco` (12 px) y el ancho de las franjas es `PeriodoFranja`.
- El logo aparece arriba en el inicio de sesión y en la ventana principal, en su tamaño original para que se lea.
  Está en `Recursos\logo.png` (incrustado en el .exe). Para cambiarlo, reemplacen ese archivo por otro PNG con el mismo nombre.
- Los colores están en la clase `Paleta` (`FormBase.cs`). Los botones son oscuros con texto blanco y borde amarillo;
  al pasar el mouse se invierten (fondo amarillo, texto negro). Las tablas tienen encabezado oscuro y la fila elegida va en amarillo.
- La barra de título de Windows (con los botones de cerrar y minimizar) no se puede pintar sin construir una ventana propia;
  por eso la cinta se dibuja justo debajo de ella, rodeando el contenido.

## Exportar como programa (.exe)
Doble clic en `publicar.bat` (deja `publicado\PlomoApp.exe`, que corre sin instalar .NET).

## Dónde queda la base de datos
`%LocalAppData%\PlomoApp\plomo.db`. Cada computador tiene la suya; los datos no se comparten entre equipos.

## Pruebas automáticas
`dotnet run --project PlomoApp.Pruebas`: verifican las reglas de HU01 a HU05, HU07 a HU10 y HU12 (más de 220 comprobaciones)
contra una base temporal; no tocan la base real.

## Estructura
- `Modelos.cs` clases y constantes - `Parametros.cs` valores de cálculo y periodos quincenales - `Direccion.cs` formato de dirección
- `Db.cs` esquema, transacciones y datos de ejemplo - `Repo.cs` y `RepoOperativo.cs` consultas SQL
- `Servicio.cs` y `ServicioOperativo.cs` reglas de negocio y permisos
- `Form*.cs` ventanas - `CampoDireccion.cs` campo de dirección - `Ui.cs` funciones comunes

## Supuestos que conviene validar con el contador de la empresa (están en `Parametros.cs`)
- Límite por jornada: 8 horas ordinarias y 2 extras.
- Valor hora = salario base / 240; hora extra con recargo del 25 % (diurna). No hay extras nocturnas ni festivas.
- Incapacidad: enfermedad general 66,67 % del salario/30; accidente laboral 100 %; ausencia sin pago 0 %.
  El valor se calcula al registrarla y no separa la parte que paga la EPS o la ARL.
- Días a registrar: lunes a sábado (no se modelan los festivos; si no se trabajó, se registra la inasistencia).
- La incapacidad se imputa a la obra donde estaba el trabajador al registrarla.

## Decisiones y límites
- Dirección: tipo de vía + número de vía # número - número (ej. `Calle 12 A # 8 Sur - 22`). La lista de tipos de vía está en `Direccion.cs`.
- Cerrar un periodo (lo hace el contador, solo después de su último día) bloquea horas, novedades, ingresos, costos y traslados
  en esas fechas. La liquidación completa del cierre pertenece a HU06 y no está hecha.
- El estado SST es un solo indicador por trabajador, no por obra. Los requerimientos de seguridad de cada obra se registran,
  pero no condicionan la verificación.
- Un traslado se rechaza al aprobarlo si ya hay horas registradas en la obra de origen desde la fecha del traslado.
- Una obra solo se puede eliminar mientras no tenga asignaciones, horas, novedades, ingresos, costos ni traslados; con historial
  se debe finalizar (así no se pierden los costos que respaldan la nómina). Al eliminarla se borra su configuración (cupos y requerimientos SST).
- "Cerrar sesión" vuelve al inicio de sesión; "Salir" cierra el programa.
- No hay pantalla para terminar una asignación ni para editar o borrar registros de costos, ingresos o novedades.
- Los montos se escriben con el formato regional del equipo (en Colombia: 1500000 o 1.500.000).
- Las claves usan SHA-256 sin sal: suficiente para un prototipo académico, no para producción.


## Nuevas funciones (HU07, HU08, HU09, HU10-autorización, HU12)
Botones nuevos en la ventana principal (según el rol): **Liquidación de nómina**, **Ganancia por obra**, **Importar datos** (CEO y contador) y **Tablero ejecutivo** (solo CEO). Si hay una nómina con el plazo de autorización vencido aparece un aviso rojo.

Flujo de nómina: el contador cierra el periodo (Costo de personal por periodo) -> genera la liquidación -> el CEO la autoriza o la devuelve a ajuste con motivo -> el contador la reenvía. Una nómina autorizada no se puede regenerar, devolver ni reautorizar.

Importación: columnas obligatorias de trabajadores: Cédula, Nombre, Salario base (opcionales: Teléfono, Dirección, Fecha de ingreso). De ingresos y costos fijos: Obra (código), Tipo (Ingreso / Costo fijo), Valor, Fecha (Concepto es obligatorio en costos fijos). Los encabezados aceptan variantes (documento, nombre completo, monto...).

### Supuestos nuevos (validar con el contador; están en `Parametros.cs`)
- Deducciones del trabajador: salud 4 % y pensión 4 % sobre lo devengado (horas + incapacidades). No incluye auxilio de transporte ni otros descuentos.
- Plazo de autorización: 5 días hábiles (lunes a viernes, sin festivos) desde la fecha en que se cerró el periodo.
- Alerta de presupuesto: atención al 90 % y sobrecosto al superar el 100 % del presupuesto contractual, con los costos acumulados de los periodos liquidados.
- La actividad (mampostería, estructura, revoque, otra) es una por obra (campo "Actividad principal" al editar la obra); el histórico para cotizar la usa junto con el tamaño de cuadrilla (trabajadores con horas en el periodo).
- Importación: los trabajadores quedan con el requisito SST pendiente; la dirección, si viene, debe cumplir el formato de la app; los montos como `1.500` se leen como 1500 (un solo separador con tres cifras = miles).
- `.xls` (formato binario antiguo) se lee con el paquete NuGet ExcelDataReader; los demás formatos no necesitan librerías.
- Límites: el CSV de exportación redondea a 2 decimales; la corrección de una nómina "en ajuste" recalcula con los datos actuales (los periodos cerrados no admiten nuevos registros).

## Ajustes por revisión contra el Product Backlog
- HU01: el mensaje de error de ingreso es "Usuario o contraseña incorrectos".
- HU07: botón "Resumen por obra y reporte financiero" (total general a pagar y costo de personal imputado a cada obra) y botón "Verificar inconsistencias" (traslados sin fecha / trabajadores sin tarifa) antes de generar la liquidación.
- HU08: alerta cuando los costos fijos de un periodo superan los costos fijos base de la obra; el CSV consolidado incluye un resumen ejecutivo (ingresos, egresos por rubro y ganancia bruta).
- HU09: el tablero muestra presupuesto, % ejecutado, holgura y personal asignado vs requerido; el histórico muestra también el costo promedio de SST.
- HU010: el CEO revisa el reporte financiero por obra del periodo desde la ventana de liquidación.
- HU12: además de trabajadores e ingresos/costos fijos, se importan obras (solo CEO; columnas Código, Nombre, Sede, Presupuesto, Costos fijos, Encargado; opcionales Fecha de inicio y Actividad).
