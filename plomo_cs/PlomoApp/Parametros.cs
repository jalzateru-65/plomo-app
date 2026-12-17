using System;

namespace PlomoApp
{
    /// <summary>
    /// Valores que usan los cálculos y validaciones. Son supuestos razonables para el prototipo:
    /// conviene confirmarlos con el contador de la empresa antes de usarlos en serio.
    /// </summary>
    public static class Parametros
    {
        public const decimal HorasOrdinariasMax = 8m;     // por jornada
        public const decimal HorasExtrasMax = 2m;         // por jornada
        public const decimal DivisorHorasMes = 240m;      // valor hora = salario base / 240
        public const decimal RecargoExtra = 1.25m;        // hora extra diurna
        public const decimal DiasMesIncapacidad = 30m;    // valor día de incapacidad = salario / 30 x factor
        public const decimal FactorEnfermedad = 0.6667m;  // enfermedad general (2/3 del salario)
        public const decimal FactorAccidente = 1m;        // accidente laboral
        public const decimal FactorAusencia = 0m;         // ausencia sin pago

        // Nómina (HU07 y HU10)
        public const decimal PorcSalud = 0.04m;           // aporte del trabajador a salud sobre lo devengado
        public const decimal PorcPension = 0.04m;         // aporte del trabajador a pensión sobre lo devengado
        public const int DiasHabilesAutorizacion = 5;     // plazo para autorizar, contado desde el cierre del periodo

        // Rentabilidad (HU08)
        public const decimal UmbralAlertaPresupuesto = 0.9m;   // alerta preventiva al consumir el 90 % del presupuesto
    }

    /// <summary>Reloj reemplazable (las pruebas fijan la fecha de "hoy").</summary>
    public static class Reloj
    {
        public static Func<DateTime> Ahora = delegate { return DateTime.Now; };
        public static DateTime Hoy() { return Ahora().Date; }
    }

    /// <summary>Periodo quincenal: del 1 al 15 o del 16 al último día del mes.</summary>
    public class Periodo
    {
        public DateTime Inicio;
        public DateTime Fin;
        public DateTime? Cierre;   // fecha en que se cerró (solo si viene de la lista de periodos cerrados)

        public static Periodo De(DateTime fecha)
        {
            Periodo p = new Periodo();
            if (fecha.Day <= 15)
            {
                p.Inicio = new DateTime(fecha.Year, fecha.Month, 1);
                p.Fin = new DateTime(fecha.Year, fecha.Month, 15);
            }
            else
            {
                p.Inicio = new DateTime(fecha.Year, fecha.Month, 16);
                p.Fin = new DateTime(fecha.Year, fecha.Month, DateTime.DaysInMonth(fecha.Year, fecha.Month));
            }
            return p;
        }

        public Periodo Anterior() { return De(Inicio.AddDays(-1)); }
        public Periodo Siguiente() { return De(Fin.AddDays(1)); }

        public string Texto
        {
            get { return Inicio.ToString("dd/MM/yyyy") + " al " + Fin.ToString("dd/MM/yyyy"); }
        }
    }
}
