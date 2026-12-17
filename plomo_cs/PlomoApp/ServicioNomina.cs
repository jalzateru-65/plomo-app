using System;
using System.Collections.Generic;

namespace PlomoApp
{
    /// <summary>
    /// HU07: liquidación unificada de nómina al cierre del periodo quincenal.
    /// HU10: autorización de la nómina (EN_REVISION -> AUTORIZADA / EN_AJUSTE), bloqueo y alerta de plazo.
    /// </summary>
    public static partial class Servicio
    {
        static bool EsContadorOCeo(Usuario u)
        {
            return u != null && (u.Rol == Roles.Contador || u.Rol == Roles.CEO);
        }

        // ---------- Plazo de autorización ----------

        /// <summary>Último día para autorizar: 5 días hábiles (lunes a viernes) después del cierre. Los festivos no se modelan.</summary>
        public static DateTime FechaLimiteAutorizacion(DateTime cierre)
        {
            DateTime d = cierre.Date;
            int contados = 0;
            while (contados < Parametros.DiasHabilesAutorizacion)
            {
                d = d.AddDays(1);
                if (d.DayOfWeek != DayOfWeek.Saturday && d.DayOfWeek != DayOfWeek.Sunday) contados++;
            }
            return d;
        }

        /// <summary>
        /// Periodos cerrados cuyo plazo de autorización ya venció sin quedar AUTORIZADOS (sin liquidar, en revisión o en ajuste).
        /// Solo avisa: el sistema nunca autoriza una nómina por su cuenta.
        /// </summary>
        public static List<AlertaNomina> AlertasNomina(Usuario u)
        {
            List<AlertaNomina> lista = new List<AlertaNomina>();
            if (!EsContadorOCeo(u)) return lista;

            DateTime hoy = Reloj.Hoy();
            foreach (Periodo p in Repo.PeriodosCerrados())
            {
                DateTime cierre = p.Cierre.HasValue ? p.Cierre.Value.Date : p.Fin;
                DateTime limite = FechaLimiteAutorizacion(cierre);
                if (hoy <= limite) continue;

                Liquidacion l = Repo.LiquidacionDePeriodo(p.Inicio);
                string estado = l == null ? EstadosLiquidacion.SinLiquidar : l.Estado;
                if (estado == EstadosLiquidacion.Autorizada) continue;

                AlertaNomina a = new AlertaNomina();
                a.Periodo = p; a.FechaCierre = cierre; a.FechaLimite = limite; a.Estado = estado;
                a.DiasVencido = (int)(hoy - limite).TotalDays;
                a.Texto = "Nómina del periodo " + p.Texto + " (" + EstadosLiquidacion.Nombre(estado) + "): el plazo de " +
                          Parametros.DiasHabilesAutorizacion + " días hábiles venció el " + limite.ToString("dd/MM/yyyy") +
                          " (" + a.DiasVencido + " día(s) de retraso).";
                lista.Add(a);
            }
            return lista;
        }

        /// <summary>Verificación previa (sin generar nada): traslados sin fecha y trabajadores sin tarifa del periodo.</summary>
        public static List<string> InconsistenciasPeriodo(Usuario u, DateTime fechaEnPeriodo)
        {
            if (!EsContadorOCeo(u)) return new List<string>();
            Periodo p = Periodo.De(fechaEnPeriodo.Date);
            return Repo.InconsistenciasLiquidacion(p.Inicio, p.Fin);
        }

        // ---------- HU07: generar la liquidación ----------

        static List<LineaCosto> LineasPeriodo(Periodo p)
        {
            List<LineaCosto> lineas = Repo.CostosHoras(p.Inicio, p.Fin, 0);
            foreach (Incapacidad i in Repo.IncapacidadesEnRango(p.Inicio, p.Fin, 0))
            {
                DateTime d1 = i.FechaInicio > p.Inicio ? i.FechaInicio : p.Inicio;
                DateTime d2 = i.FechaFin < p.Fin ? i.FechaFin : p.Fin;
                int dias = (int)(d2 - d1).TotalDays + 1;

                LineaCosto linea = null;
                foreach (LineaCosto l in lineas)
                    if (l.TrabajadorId == i.TrabajadorId && l.ObraId == i.ObraId) linea = l;
                if (linea == null)
                {
                    linea = new LineaCosto();
                    linea.TrabajadorId = i.TrabajadorId; linea.TrabajadorNombre = i.TrabajadorNombre;
                    linea.ObraId = i.ObraId; linea.ObraNombre = i.ObraNombre;
                    lineas.Add(linea);
                }
                linea.CostoIncapacidad += dias * i.ValorDia;
            }
            return lineas;
        }

        /// <summary>
        /// Genera la liquidación consolidada del periodo (todas las obras) con un desprendible único por trabajador.
        /// Exige el periodo cerrado y sin inconsistencias. Si la liquidación estaba EN_AJUSTE la recalcula y la reenvía a revisión.
        /// </summary>
        public static Resultado GenerarLiquidacion(Usuario u, DateTime fechaEnPeriodo)
        {
            if (u == null || u.Rol != Roles.Contador) return Fallo("permiso", "Solo el contador genera la liquidación de nómina.");

            Periodo p = Periodo.De(fechaEnPeriodo.Date);
            if (!Repo.PeriodoCerrado(p.Inicio))
                return Fallo("periodo", "El periodo " + p.Texto + " debe estar cerrado antes de liquidar la nómina (ciérrelo desde \"Costo de personal por periodo\").");

            Liquidacion existente = Repo.LiquidacionDePeriodo(p.Inicio);
            if (existente != null)
            {
                if (existente.Estado == EstadosLiquidacion.Autorizada)
                    return Fallo("estado", "La nómina del periodo " + p.Texto + " ya está autorizada y no se puede editar ni regenerar.");
                if (existente.Estado == EstadosLiquidacion.EnRevision)
                    return Fallo("estado", "La liquidación del periodo " + p.Texto + " ya fue generada y está en revisión. Si requiere cambios, el CEO debe devolverla a ajuste.");
            }

            List<string> inconsistencias = Repo.InconsistenciasLiquidacion(p.Inicio, p.Fin);
            if (inconsistencias.Count > 0)
            {
                Resultado bloqueo = new Resultado();
                bloqueo.Error("periodo", "No se generó la liquidación del periodo " + p.Texto + ". Corrija estas inconsistencias y vuelva a intentar:");
                foreach (string s in inconsistencias) bloqueo.Error("inconsistencia", s);
                return bloqueo;
            }

            List<LineaCosto> lineas = LineasPeriodo(p);
            if (lineas.Count == 0)
                return Fallo("periodo", "El periodo " + p.Texto + " no tiene horas trabajadas ni novedades con costo; no hay nada que liquidar.");

            Liquidacion liq = new Liquidacion();
            liq.Id = existente == null ? 0 : existente.Id;
            liq.PeriodoInicio = p.Inicio;
            liq.PeriodoFin = p.Fin;
            liq.Estado = EstadosLiquidacion.EnRevision;

            Dictionary<int, LiquidacionTrabajador> porTrabajador = new Dictionary<int, LiquidacionTrabajador>();
            foreach (LineaCosto l in lineas)
            {
                LiquidacionTrabajador lt;
                if (!porTrabajador.TryGetValue(l.TrabajadorId, out lt))
                {
                    lt = new LiquidacionTrabajador();
                    lt.TrabajadorId = l.TrabajadorId;
                    lt.TrabajadorNombre = l.TrabajadorNombre;
                    porTrabajador[l.TrabajadorId] = lt;
                    liq.Trabajadores.Add(lt);
                }
                LiquidacionDetalle d = new LiquidacionDetalle();
                d.TrabajadorId = l.TrabajadorId; d.ObraId = l.ObraId; d.ObraNombre = l.ObraNombre;
                d.Dias = l.Dias; d.Horas = l.Horas;
                d.CostoHoras = Math.Round(l.CostoHoras, 2, MidpointRounding.AwayFromZero);
                d.CostoIncapacidad = Math.Round(l.CostoIncapacidad, 2, MidpointRounding.AwayFromZero);
                lt.Detalle.Add(d);
                lt.Devengado += d.Total;
            }

            liq.Trabajadores.Sort(delegate (LiquidacionTrabajador x, LiquidacionTrabajador y)
            {
                return string.Compare(x.TrabajadorNombre, y.TrabajadorNombre, StringComparison.CurrentCultureIgnoreCase);
            });

            foreach (LiquidacionTrabajador lt in liq.Trabajadores)
            {
                lt.Devengado = Math.Round(lt.Devengado, 2, MidpointRounding.AwayFromZero);
                lt.Salud = Math.Round(lt.Devengado * Parametros.PorcSalud, 2, MidpointRounding.AwayFromZero);
                lt.Pension = Math.Round(lt.Devengado * Parametros.PorcPension, 2, MidpointRounding.AwayFromZero);
                lt.Neto = lt.Devengado - lt.Salud - lt.Pension;
                liq.TotalDevengado += lt.Devengado;
                liq.TotalDeducciones += lt.Deducciones;
                liq.TotalNeto += lt.Neto;
            }

            bool reenvio = existente != null;
            string accion = reenvio ? "REENVIADA_A_REVISION" : "GENERADA";
            string detalle = "Periodo " + p.Texto + "; " + liq.Trabajadores.Count + " trabajador(es); devengado " +
                             liq.TotalDevengado.ToString("N0") + "; neto " + liq.TotalNeto.ToString("N0") + "; estado " + liq.Estado;

            Resultado r = new Resultado();
            r.Id = Repo.GuardarLiquidacion(liq, u.Id, accion, detalle);
            r.Ok = true;
            r.Mensaje = (reenvio ? "Liquidación recalculada y reenviada a revisión" : "Liquidación generada y en revisión") +
                        " (" + liq.Trabajadores.Count + " desprendible(s) únicos, neto total " + FormatoPesos(liq.TotalNeto) + ").";
            return r;
        }

        /// <summary>Reenvía a revisión una liquidación que el CEO devolvió a ajuste (recalcula con los datos actuales).</summary>
        public static Resultado ReenviarLiquidacion(Usuario u, int liquidacionId)
        {
            if (u == null || u.Rol != Roles.Contador) return Fallo("permiso", "Solo el contador reenvía la liquidación a revisión.");
            Liquidacion l = liquidacionId > 0 ? Repo.ObtenerLiquidacion(liquidacionId) : null;
            if (l == null) return Fallo("liquidacion", "La liquidación no existe.");
            if (l.Estado == EstadosLiquidacion.Autorizada)
                return Fallo("estado", "La nómina del periodo " + l.PeriodoTexto + " ya está autorizada y no se puede editar.");
            if (l.Estado != EstadosLiquidacion.EnAjuste)
                return Fallo("estado", "Solo se reenvía una liquidación que esté en ajuste (estado actual: " + EstadosLiquidacion.Nombre(l.Estado) + ").");
            return GenerarLiquidacion(u, l.PeriodoInicio);
        }

        static string FormatoPesos(decimal v)
        {
            return "$ " + v.ToString("N0");
        }

        // ---------- HU10: autorizar o devolver a ajuste ----------

        public static Resultado AutorizarLiquidacion(Usuario u, int liquidacionId)
        {
            if (u == null || u.Rol != Roles.CEO) return Fallo("permiso", "Solo el CEO / Contratista puede autorizar la nómina.");
            Liquidacion l = liquidacionId > 0 ? Repo.ObtenerLiquidacion(liquidacionId) : null;
            if (l == null) return Fallo("liquidacion", "La liquidación no existe.");
            if (l.Estado == EstadosLiquidacion.Autorizada)
                return Fallo("estado", "La nómina del periodo " + l.PeriodoTexto + " ya está autorizada.");
            if (l.Estado != EstadosLiquidacion.EnRevision)
                return Fallo("estado", "Solo se autoriza una nómina en revisión (estado actual: " + EstadosLiquidacion.Nombre(l.Estado) + ").");

            string detalle = "Periodo " + l.PeriodoTexto + "; neto " + l.TotalNeto.ToString("N0") + "; autorizada por " + u.Nombre;
            Repo.CambiarEstadoLiquidacion(l.Id, EstadosLiquidacion.Autorizada, null, u.Id, "AUTORIZADA", detalle);
            Resultado r = new Resultado();
            r.Ok = true;
            r.Id = l.Id;
            r.Mensaje = "Nómina del periodo " + l.PeriodoTexto + " autorizada el " + Reloj.Hoy().ToString("dd/MM/yyyy") + " por " + u.Nombre +
                        ". Quedó cerrada y bloqueada para edición.";
            return r;
        }

        public static Resultado DevolverLiquidacion(Usuario u, int liquidacionId, string motivo)
        {
            if (u == null || u.Rol != Roles.CEO) return Fallo("permiso", "Solo el CEO / Contratista puede devolver la nómina a ajuste.");
            Liquidacion l = liquidacionId > 0 ? Repo.ObtenerLiquidacion(liquidacionId) : null;
            if (l == null) return Fallo("liquidacion", "La liquidación no existe.");
            if (l.Estado == EstadosLiquidacion.Autorizada)
                return Fallo("estado", "La nómina del periodo " + l.PeriodoTexto + " ya está autorizada y no se puede devolver ni editar.");
            if (l.Estado != EstadosLiquidacion.EnRevision)
                return Fallo("estado", "Solo se devuelve a ajuste una nómina en revisión (estado actual: " + EstadosLiquidacion.Nombre(l.Estado) + ").");

            motivo = Limpio(motivo);
            if (motivo.Length == 0) return Fallo("motivo", "Indique el motivo del ajuste.");
            if (motivo.Length > 255) return Fallo("motivo", "El motivo no puede superar 255 caracteres.");

            Repo.CambiarEstadoLiquidacion(l.Id, EstadosLiquidacion.EnAjuste, motivo, u.Id, "DEVUELTA_A_AJUSTE",
                "Periodo " + l.PeriodoTexto + "; motivo: " + motivo);
            Resultado r = new Resultado();
            r.Ok = true;
            r.Id = l.Id;
            r.Mensaje = "Nómina devuelta a ajuste. El contador debe corregir y reenviarla a revisión.";
            return r;
        }

        // ---------- Consultas ----------

        public static List<Liquidacion> ListarLiquidaciones(Usuario u)
        {
            if (!EsContadorOCeo(u)) return new List<Liquidacion>();
            return Repo.ListarLiquidaciones();
        }

        /// <summary>Liquidación completa (trabajadores y desglose por obra); null si no existe o no hay permiso.</summary>
        public static Liquidacion ObtenerLiquidacion(Usuario u, int liquidacionId)
        {
            if (!EsContadorOCeo(u)) return null;
            return Repo.ObtenerLiquidacion(liquidacionId);
        }

        public static List<AuditoriaRegistro> ListarAuditoria(Usuario u, string entidad, int entidadId)
        {
            if (!EsContadorOCeo(u)) return new List<AuditoriaRegistro>();
            return Repo.ListarAuditoria(entidad, entidadId);
        }
    }
}
