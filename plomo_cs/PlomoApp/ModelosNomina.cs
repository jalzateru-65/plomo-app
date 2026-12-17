using System;
using System.Collections.Generic;

namespace PlomoApp
{
    // ---------- Actividad de la obra (HU09) ----------

    public static class TiposActividad
    {
        public const string Mamposteria = "MAMPOSTERIA";
        public const string Estructura = "ESTRUCTURA";
        public const string Revoque = "REVOQUE";
        public const string Otra = "OTRA";
        public static readonly string[] Todos = new string[] { Mamposteria, Estructura, Revoque, Otra };

        public static string Nombre(string tipo)
        {
            switch (tipo)
            {
                case Mamposteria: return "Mampostería";
                case Estructura: return "Estructura";
                case Revoque: return "Revoque";
                case Otra: return "Otra";
            }
            return tipo;
        }
    }

    // ---------- Liquidación de nómina (HU07 y HU10) ----------

    public static class EstadosLiquidacion
    {
        public const string EnRevision = "EN_REVISION";
        public const string Autorizada = "AUTORIZADA";
        public const string EnAjuste = "EN_AJUSTE";
        public const string SinLiquidar = "SIN_LIQUIDAR";   // solo para alertas: periodo cerrado sin liquidación

        public static string Nombre(string estado)
        {
            switch (estado)
            {
                case EnRevision: return "En revisión";
                case Autorizada: return "Autorizada";
                case EnAjuste: return "En ajuste";
                case SinLiquidar: return "Sin liquidar";
            }
            return estado;
        }
    }

    /// <summary>Costo de un trabajador en una obra dentro de la liquidación (desglose por obra).</summary>
    public class LiquidacionDetalle
    {
        public int TrabajadorId;
        public int ObraId;
        public string ObraNombre;
        public int Dias;
        public decimal Horas;
        public decimal CostoHoras;
        public decimal CostoIncapacidad;

        public decimal Total { get { return CostoHoras + CostoIncapacidad; } }
    }

    /// <summary>Desprendible único del trabajador: devengado total, deducciones y neto, con el desglose por obra.</summary>
    public class LiquidacionTrabajador
    {
        public int Id;
        public int TrabajadorId;
        public string TrabajadorNombre;
        public string Cedula;
        public decimal Devengado;
        public decimal Salud;
        public decimal Pension;
        public decimal Neto;
        public List<LiquidacionDetalle> Detalle = new List<LiquidacionDetalle>();

        public decimal Deducciones { get { return Salud + Pension; } }
    }

    public class Liquidacion
    {
        public int Id;
        public DateTime PeriodoInicio;
        public DateTime PeriodoFin;
        public string Estado;
        public decimal TotalDevengado;
        public decimal TotalDeducciones;
        public decimal TotalNeto;
        public string GeneradaPor;
        public string FechaGeneracion;
        public string DecididaPor;
        public string FechaDecision;
        public string MotivoAjuste;
        public List<LiquidacionTrabajador> Trabajadores = new List<LiquidacionTrabajador>();

        public string PeriodoTexto
        {
            get { return PeriodoInicio.ToString("dd/MM/yyyy") + " al " + PeriodoFin.ToString("dd/MM/yyyy"); }
        }
    }

    public class AlertaNomina
    {
        public Periodo Periodo;
        public DateTime FechaCierre;
        public DateTime FechaLimite;
        public string Estado;        // EstadosLiquidacion.*
        public int DiasVencido;
        public string Texto;
    }

    public class AuditoriaRegistro
    {
        public int Id;
        public string Entidad;
        public int EntidadId;
        public string Accion;
        public string Detalle;
        public string Usuario;
        public string Fecha;
    }

    // ---------- Rentabilidad (HU08 y HU09) ----------

    /// <summary>Ingresos y costos de una obra en un periodo liquidado (o la suma de varios periodos o de varias obras).</summary>
    public class FilaRentabilidad
    {
        public int ObraId;
        public string Codigo;
        public string Nombre;
        public string Actividad;
        public DateTime PeriodoInicio;
        public decimal Presupuesto;
        public decimal Ingresos;
        public decimal ManoObra;          // costo de las horas trabajadas
        public decimal Incapacidades;
        public decimal Fijos;
        public decimal Sst;
        public int Periodos;              // cuántos periodos suma la fila
        public int TrabajadoresPeriodo;   // suma de la cuadrilla de cada periodo (trabajadores con horas)
        public int DiasTrabajados;
        public bool EsTotal;
        public decimal CostoAcumulado;    // costos de todos los periodos liquidados hasta la fecha final (tablero)
        public int PersonalAsignado;      // trabajadores con asignación vigente hoy
        public int PersonalRequerido;     // cupos requeridos por la obra

        public decimal CostoTotal { get { return ManoObra + Incapacidades + Fijos + Sst; } }
        public decimal Ganancia { get { return Ingresos - CostoTotal; } }
        public decimal? Margen
        {
            get
            {
                if (Ingresos <= 0m) return null;
                return Ganancia / Ingresos;
            }
        }
        public decimal CuadrillaPromedio
        {
            get { return Periodos > 0 ? (decimal)TrabajadoresPeriodo / Periodos : 0m; }
        }
        public string PeriodoTexto
        {
            get
            {
                if (EsTotal) return "TOTAL";
                Periodo p = Periodo.De(PeriodoInicio);
                return p.Inicio.ToString("dd/MM/yyyy") + " al " + p.Fin.ToString("dd/MM/yyyy");
            }
        }
    }

    /// <summary>HU08: consolidado de una obra en los periodos liquidados, comparado con el presupuesto contractual.</summary>
    public class InformeObra
    {
        public string Error;             // null si la consulta fue válida
        public Obra Obra;
        public List<FilaRentabilidad> Periodos = new List<FilaRentabilidad>();
        public FilaRentabilidad Totales; // suma del rango consultado
        public decimal CostoAcumulado;   // costos de todos los periodos liquidados hasta el final del rango
        public decimal Presupuesto;
        public decimal PorcPresupuesto;  // CostoAcumulado / Presupuesto (0,95 = 95 %)
        public bool Sobrecosto;
        public bool Alerta;              // sobrecosto o cercanía al presupuesto
        public string TextoAlerta;
        public string TextoAlertaFijos;  // null si los costos fijos no superan los previstos
    }

    /// <summary>HU09: resumen histórico de una actividad (por tipo y tamaño de cuadrilla) para cotizar.</summary>
    public class FilaHistorico
    {
        public string Actividad;
        public int Obras;
        public int Periodos;
        public decimal CuadrillaPromedio;
        public int CuadrillaMin;
        public int CuadrillaMax;
        public decimal ManoObraPorPeriodo;          // promedio por obra y periodo
        public decimal CostoPorTrabajadorPeriodo;   // mano de obra / (trabajadores x periodos)
        public decimal CostoPorJornal;              // mano de obra / días trabajados
        public decimal SstPorPeriodo;               // costo promedio de seguridad (SST) por obra y periodo
        public decimal IndirectoPorPeriodo;         // fijos + SST + incapacidades, promedio por obra y periodo
        public decimal? MargenPromedio;             // ganancia / ingresos de las filas consideradas
    }

    public class LineaProyeccion
    {
        public string Concepto;
        public decimal Antes;
        public decimal Despues;
        public bool EsPorcentaje;   // true: los valores son fracciones (0,25 = 25 %)

        public LineaProyeccion(string concepto, decimal antes, decimal despues, bool esPorcentaje)
        {
            Concepto = concepto; Antes = antes; Despues = despues; EsPorcentaje = esPorcentaje;
        }
    }

    public class Proyeccion
    {
        public string Error;
        public string Titulo;
        public List<LineaProyeccion> Lineas = new List<LineaProyeccion>();
        public List<string> Alertas = new List<string>();
    }

    // ---------- Importación (HU12) ----------

    public static class TiposImportacion
    {
        public const string Trabajadores = "TRABAJADORES";
        public const string Movimientos = "MOVIMIENTOS";
        public const string Obras = "OBRAS";

        public static string Nombre(string tipo)
        {
            switch (tipo)
            {
                case Trabajadores: return "Trabajadores";
                case Movimientos: return "Ingresos y costos fijos de obras";
                case Obras: return "Obras";
            }
            return tipo;
        }
    }

    /// <summary>Una fila del archivo ya analizada: válida (con su objeto), inválida o duplicada (con el motivo).</summary>
    public class FilaImportada
    {
        public int Numero;            // número de fila en el archivo (la primera, con los encabezados, es la 1)
        public string Contenido;      // valores originales de la fila, para mostrarlos en el reporte
        public string Motivo;         // null si la fila es válida
        public Trabajador Trabajador;
        public Movimiento Movimiento;
        public Obra Obra;
    }

    public class AnalisisImportacion
    {
        public string Error;          // error que impide importar todo el archivo (permiso, extensión, vacío, columnas...)
        public string Tipo;
        public string Archivo;
        public int TotalFilas;        // filas con datos (sin contar encabezados ni filas en blanco)
        public List<FilaImportada> Validas = new List<FilaImportada>();
        public List<FilaImportada> Invalidas = new List<FilaImportada>();
        public List<FilaImportada> Duplicadas = new List<FilaImportada>();
        public int Cargadas;
        public bool Cargado;

        public bool Ok { get { return Error == null; } }
    }
}
