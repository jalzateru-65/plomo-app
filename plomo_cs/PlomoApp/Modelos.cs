using System;

namespace PlomoApp
{
    public static class Roles
    {
        public const string CEO = "CEO";
        public const string Contador = "CONTADOR";
        public const string Encargado = "ENCARGADO";
        public const string SST = "SST";

        public static string Nombre(string rol)
        {
            switch (rol)
            {
                case CEO: return "CEO / Contratista";
                case Contador: return "Contador";
                case Encargado: return "Encargado de obra";
                case SST: return "Profesional SST";
            }
            return rol;
        }
    }

    public static class EstadosObra
    {
        public const string Activa = "ACTIVA";
        public const string Suspendida = "SUSPENDIDA";
        public const string Finalizada = "FINALIZADA";
        public static readonly string[] Todos = new string[] { Activa, Suspendida, Finalizada };

        public static string Nombre(string estado)
        {
            switch (estado)
            {
                case Activa: return "Activa";
                case Suspendida: return "Suspendida";
                case Finalizada: return "Finalizada";
            }
            return estado;
        }
    }

    /// <summary>Rol que cumple un trabajador dentro de una obra.</summary>
    public static class Perfiles
    {
        public const string Mampostero = "MAMPOSTERO";
        public const string AyudanteMamp = "AYUDANTE_MAMP";
        public const string AyudanteGen = "AYUDANTE_GEN";
        public static readonly string[] Todos = new string[] { Mampostero, AyudanteMamp, AyudanteGen };

        public static string Nombre(string perfil)
        {
            switch (perfil)
            {
                case Mampostero: return "Mampostero";
                case AyudanteMamp: return "Ayudante de mampostería";
                case AyudanteGen: return "Ayudante general";
            }
            return perfil;
        }
    }

    public class Usuario
    {
        public int Id;
        public string Username;
        public string Nombre;
        public string Rol;
    }

    public class Obra
    {
        public int Id;
        public string Codigo;
        public string Nombre;
        public string Sede;
        public decimal? Presupuesto;     // null = el usuario no lo indicó
        public decimal? CostosFijos;     // null = el usuario no lo indicó
        public DateTime FechaInicio;
        public string Estado;
        public int EncargadoId;          // 0 = sin encargado
        public string EncargadoNombre;
        public string Actividad;         // actividad principal (TiposActividad); sirve para el histórico de cotización
    }

    public class Trabajador
    {
        public int Id;
        public string Cedula;
        public string Nombre;
        public string Telefono;
        public string Direccion;
        public decimal? SalarioBase;     // null = el usuario no lo indicó
        public DateTime FechaIngreso;
        public bool Activo;
        public bool SstHabilitado;

        public string EstadoSst
        {
            get { return SstHabilitado ? "Habilitado" : "Con requisito pendiente"; }
        }
    }

    public class Requerimiento
    {
        public string Perfil;
        public int Cantidad;
        public int Asignados;
    }

    public class Asignacion
    {
        public int Id;
        public int TrabajadorId;
        public string TrabajadorNombre;
        public string Cedula;
        public int ObraId;
        public string ObraNombre;
        public string Perfil;
        public decimal Tarifa;           // salario base del trabajador al momento de asignarlo
        public DateTime FechaInicio;
        public DateTime? FechaFin;       // null = vigente
        public bool SstHabilitado;

        public string EstadoSst
        {
            get { return SstHabilitado ? "Habilitado" : "Con requisito pendiente"; }
        }
    }

    public static class TiposNovedad
    {
        public const string Enfermedad = "ENFERMEDAD_GENERAL";
        public const string Accidente = "ACCIDENTE_LABORAL";
        public const string Ausencia = "AUSENCIA";
        public static readonly string[] Todos = new string[] { Enfermedad, Accidente, Ausencia };

        public static string Nombre(string tipo)
        {
            switch (tipo)
            {
                case Enfermedad: return "Incapacidad por enfermedad general";
                case Accidente: return "Incapacidad por accidente laboral";
                case Ausencia: return "Ausencia sin pago";
            }
            return tipo;
        }

        public static decimal Factor(string tipo)
        {
            switch (tipo)
            {
                case Enfermedad: return Parametros.FactorEnfermedad;
                case Accidente: return Parametros.FactorAccidente;
            }
            return Parametros.FactorAusencia;
        }
    }

    public static class EstadosTraslado
    {
        public const string Pendiente = "PENDIENTE";
        public const string Aprobado = "APROBADO";
        public const string Rechazado = "RECHAZADO";

        public static string Nombre(string estado)
        {
            switch (estado)
            {
                case Pendiente: return "Pendiente";
                case Aprobado: return "Aprobado";
                case Rechazado: return "Rechazado";
            }
            return estado;
        }
    }

    public static class TiposMovimiento
    {
        public const string Ingreso = "INGRESO";
        public const string Fijo = "FIJO";
        public const string Seguridad = "SEGURIDAD";

        public static string Nombre(string tipo)
        {
            switch (tipo)
            {
                case Ingreso: return "Ingreso";
                case Fijo: return "Costo fijo";
                case Seguridad: return "Costo de seguridad (SST)";
            }
            return tipo;
        }
    }

    public static class TiposRequerimientoSst
    {
        public const string Dotacion = "DOTACION";
        public const string Epp = "EPP";
        public const string Medida = "MEDIDA";
        public static readonly string[] Todos = new string[] { Dotacion, Epp, Medida };

        public static string Nombre(string tipo)
        {
            switch (tipo)
            {
                case Dotacion: return "Dotación";
                case Epp: return "Elementos de protección personal (EPP)";
                case Medida: return "Medida específica de seguridad";
            }
            return tipo;
        }
    }

    public class Traslado
    {
        public int Id;
        public int TrabajadorId;
        public string TrabajadorNombre;
        public int ObraOrigenId;
        public string ObraOrigenNombre;
        public int ObraDestinoId;
        public string ObraDestinoNombre;
        public DateTime Fecha;
        public string Motivo;
        public string Estado;
        public string SolicitadoPor;
        public string FechaSolicitud;
        public string DecididoPor;
        public string FechaDecision;
        public string MotivoDecision;
    }

    public class RegistroHoras
    {
        public int Id;
        public int TrabajadorId;
        public string TrabajadorNombre;
        public int ObraId;
        public DateTime Fecha;
        public bool Asistio;
        public decimal HorasOrdinarias;
        public decimal HorasExtras;
        public decimal CostoDia;
    }

    public class Incapacidad
    {
        public int Id;
        public int TrabajadorId;
        public string TrabajadorNombre;
        public int ObraId;
        public string ObraNombre;
        public string Tipo;
        public DateTime FechaInicio;
        public DateTime FechaFin;
        public string Soporte;
        public decimal ValorDia;

        public int Dias { get { return (int)(FechaFin.Date - FechaInicio.Date).TotalDays + 1; } }
    }

    public class Movimiento
    {
        public int Id;
        public int ObraId;
        public string Tipo;
        public string Concepto;
        public decimal Valor;
        public DateTime Fecha;
        public DateTime PeriodoInicio;
        public string RegistradoPor;
    }

    public class RequerimientoSst
    {
        public int Id;
        public int ObraId;
        public string Tipo;
        public string Descripcion;
        public string RegistradoPor;
        public string FechaRegistro;
    }

    public class EstadoSstTrabajador
    {
        public int TrabajadorId;
        public string Nombre;
        public string Cedula;
        public bool SstHabilitado;
        public int Alertas;
    }

    public class Pendiente
    {
        public int TrabajadorId;
        public string TrabajadorNombre;
        public int ObraId;
        public string ObraNombre;
        public System.Collections.Generic.List<DateTime> Dias = new System.Collections.Generic.List<DateTime>();

        public string DiasTexto
        {
            get
            {
                System.Text.StringBuilder sb = new System.Text.StringBuilder();
                int mostrados = 0;
                foreach (DateTime d in Dias)
                {
                    if (mostrados == 6) { sb.Append(", ..."); break; }
                    if (mostrados > 0) sb.Append(", ");
                    sb.Append(d.ToString("dd/MM"));
                    mostrados++;
                }
                return sb.ToString();
            }
        }
    }

    public class LineaCosto
    {
        public int TrabajadorId;
        public string TrabajadorNombre;
        public int ObraId;
        public string ObraNombre;
        public int Dias;
        public decimal Horas;
        public decimal CostoHoras;
        public decimal CostoIncapacidad;
        public bool EsTotal;

        public decimal Total { get { return CostoHoras + CostoIncapacidad; } }
    }
}
