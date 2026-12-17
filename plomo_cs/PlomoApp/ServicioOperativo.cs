using System;
using System.Collections.Generic;

namespace PlomoApp
{
    /// <summary>Reglas del registro operativo: periodos, traslados (HU03), horas y novedades (HU04), SST (HU05) e ingresos/costos (HU10).</summary>
    public static partial class Servicio
    {
        public const string MensajeSst =
            "El trabajador no tiene vigentes la inducción y los requisitos de SST. " +
            "Se notificó al profesional de SST; podrá continuar cuando SST registre el requisito como vigente.";

        static Resultado Fallo(string campo, string mensaje)
        {
            Resultado r = new Resultado();
            r.Error(campo, mensaje);
            return r;
        }

        static Periodo PrimerPeriodoCerrado(DateTime ini, DateTime fin)
        {
            Periodo p = Periodo.De(ini);
            while (p.Inicio <= fin)
            {
                if (Repo.PeriodoCerrado(p.Inicio)) return p;
                p = p.Siguiente();
            }
            return null;
        }

        static string MensajeHoras()
        {
            return "Verifique la cantidad de horas ingresadas: por jornada se permiten de 0 a " +
                   Parametros.HorasOrdinariasMax.ToString("0.##") + " horas ordinarias y de 0 a " +
                   Parametros.HorasExtrasMax.ToString("0.##") + " horas extras.";
        }

        // ---------- Eliminar obras ----------

        /// <summary>
        /// Solo el CEO elimina obras, y solo si no tienen historial (asignaciones, horas, novedades, ingresos, costos o traslados).
        /// Con historial se debe finalizar la obra, para no perder los costos que respaldan la nómina.
        /// </summary>
        public static Resultado EliminarObra(Usuario u, int obraId)
        {
            if (u == null || u.Rol != Roles.CEO) return Fallo("permiso", "Solo el CEO / Contratista puede eliminar obras.");
            Obra obra = obraId > 0 ? Repo.ObtenerObra(obraId) : null;
            if (obra == null) return Fallo("obra", "La obra no existe.");

            string dependencias = Repo.DependenciasObra(obraId);
            if (dependencias.Length > 0)
                return Fallo("obra", "No se puede eliminar la obra " + obra.Codigo + " porque ya tiene registros asociados (" + dependencias +
                                     "). Para conservar el historial, edítela y cambie su estado a Finalizada.");

            Repo.EliminarObra(obraId);
            Resultado r = new Resultado();
            r.Ok = true;
            r.Mensaje = "La obra " + obra.Codigo + " - " + obra.Nombre + " fue eliminada.";
            return r;
        }

        // ---------- Cierre de periodo ----------

        public static Resultado CerrarPeriodo(Usuario u, DateTime fechaEnPeriodo)
        {
            if (u == null || u.Rol != Roles.Contador) return Fallo("permiso", "Solo el contador puede cerrar un periodo.");
            Periodo p = Periodo.De(fechaEnPeriodo);
            if (p.Fin >= Reloj.Hoy())
                return Fallo("periodo", "El periodo " + p.Texto + " aún no termina; solo se puede cerrar después de su último día.");
            if (Repo.PeriodoCerrado(p.Inicio)) return Fallo("periodo", "El periodo " + p.Texto + " ya está cerrado.");

            Repo.CerrarPeriodo(p, u.Id);
            Resultado r = new Resultado();
            r.Ok = true;
            r.Mensaje = "Periodo " + p.Texto + " cerrado. Ya no admite registros.";
            return r;
        }

        // ---------- HU03: traslados ----------

        public static Resultado SolicitarTraslado(Usuario u, int trabajadorId, int destinoId, DateTime? fecha, string motivo)
        {
            Resultado r = new Resultado();
            if (u == null || (u.Rol != Roles.Encargado && u.Rol != Roles.CEO))
                return Fallo("permiso", "No tiene permiso para solicitar traslados.");

            Trabajador t = trabajadorId > 0 ? Repo.ObtenerTrabajador(trabajadorId) : null;
            Obra destino = destinoId > 0 ? Repo.ObtenerObra(destinoId) : null;
            if (t == null) r.Error("trabajador", "Seleccione el trabajador que se va a trasladar.");
            if (destino == null) r.Error("destino", "Seleccione la obra de destino.");
            if (!fecha.HasValue) r.Error("fecha", "Indique la fecha desde la cual aplica el traslado.");
            motivo = Limpio(motivo);
            if (motivo.Length > 255) r.Error("motivo", "El motivo no puede superar 255 caracteres.");
            if (r.Errores.Count > 0) return r;

            DateTime desde = fecha.Value.Date;
            if (!t.Activo) return Fallo("trabajador", "El trabajador no está activo en la empresa.");
            if (destino.Estado != EstadosObra.Activa) return Fallo("destino", "La obra de destino debe estar activa.");

            Asignacion origen = Repo.AsignacionVigenteEn(t.Id, desde.AddDays(-1));
            if (origen == null)
                return Fallo("trabajador", "El trabajador no tiene una asignación vigente el día anterior a la fecha del traslado.");

            Obra obraOrigen = Repo.ObtenerObra(origen.ObraId);
            if (u.Rol == Roles.Encargado && obraOrigen.EncargadoId != u.Id && destino.EncargadoId != u.Id)
                return Fallo("permiso", "Solo puede solicitar traslados desde o hacia una obra a su cargo.");
            if (origen.ObraId == destino.Id) return Fallo("destino", "La obra de destino debe ser distinta a la de origen.");
            if (desde <= origen.FechaInicio.Date)
                return Fallo("fecha", "El traslado debe aplicar después del inicio de la asignación actual (" + origen.FechaInicio.ToString("dd/MM/yyyy") + ").");

            Periodo p = Periodo.De(desde);
            if (Repo.PeriodoCerrado(p.Inicio))
                return Fallo("fecha", "El periodo " + p.Texto + " ya está cerrado; elija una fecha en un periodo abierto.");
            if (Repo.TienePendiente(t.Id))
                return Fallo("trabajador", "El trabajador ya tiene una solicitud de traslado pendiente de aprobación.");

            // HU05 escenario 3: también se verifica al trasladar.
            if (!t.SstHabilitado)
            {
                Repo.RegistrarBloqueoSst(t.Id, destino.Id, "TRASLADO", u.Id);
                return Fallo("sst", MensajeSst);
            }

            Traslado tr = new Traslado();
            tr.TrabajadorId = t.Id; tr.ObraOrigenId = origen.ObraId; tr.ObraDestinoId = destino.Id;
            tr.Fecha = desde; tr.Motivo = motivo;
            r.Id = Repo.CrearTraslado(tr, u.Id);
            r.Ok = true;
            r.Mensaje = "Solicitud registrada. Queda pendiente hasta que el CEO / Contratista la apruebe.";
            return r;
        }

        public static Resultado AprobarTraslado(Usuario u, int trasladoId)
        {
            if (u == null || u.Rol != Roles.CEO) return Fallo("permiso", "Solo el CEO / Contratista puede aprobar traslados.");
            Traslado tr = Repo.ObtenerTraslado(trasladoId);
            if (tr == null) return Fallo("traslado", "La solicitud de traslado no existe.");
            if (tr.Estado != EstadosTraslado.Pendiente) return Fallo("traslado", "Esta solicitud ya fue resuelta (" + EstadosTraslado.Nombre(tr.Estado) + ").");

            Trabajador t = Repo.ObtenerTrabajador(tr.TrabajadorId);
            Obra destino = Repo.ObtenerObra(tr.ObraDestinoId);
            if (destino.Estado != EstadosObra.Activa) return Fallo("traslado", "La obra de destino ya no está activa.");

            Asignacion origen = Repo.AsignacionVigenteEn(tr.TrabajadorId, tr.Fecha.AddDays(-1));
            if (origen == null || origen.ObraId != tr.ObraOrigenId)
                return Fallo("traslado", "La asignación del trabajador cambió desde que se solicitó el traslado. Registre una nueva solicitud.");
            if (tr.Fecha.Date <= origen.FechaInicio.Date)
                return Fallo("traslado", "La fecha del traslado debe ser posterior al inicio de la asignación en la obra de origen.");

            Periodo p = Periodo.De(tr.Fecha);
            if (Repo.PeriodoCerrado(p.Inicio))
                return Fallo("traslado", "El periodo " + p.Texto + " ya está cerrado; no se puede aplicar el traslado.");
            if (Repo.HayHorasDesde(tr.TrabajadorId, tr.ObraOrigenId, tr.Fecha))
                return Fallo("traslado", "Ya hay horas registradas en la obra de origen desde la fecha del traslado. Cada jornada debe imputarse a una sola obra; rechace la solicitud y registre una nueva con una fecha posterior.");
            if (Repo.BuscarChoque(tr.TrabajadorId, tr.Fecha, origen.FechaFin, origen.Id) != null)
                return Fallo("traslado", "El trabajador tiene otra asignación que se cruza con las fechas del traslado.");
            if (!t.SstHabilitado)
            {
                Repo.RegistrarBloqueoSst(t.Id, destino.Id, "TRASLADO", u.Id);
                return Fallo("sst", MensajeSst);
            }

            Repo.AprobarTraslado(tr, origen, t.SalarioBase.Value, u.Id);
            Resultado r = new Resultado();
            r.Ok = true;
            r.Mensaje = "Traslado aprobado. En " + tr.ObraOrigenNombre + " cuenta hasta el " + tr.Fecha.AddDays(-1).ToString("dd/MM/yyyy") +
                        " y en " + tr.ObraDestinoNombre + " desde el " + tr.Fecha.ToString("dd/MM/yyyy") + ".";
            return r;
        }

        public static Resultado RechazarTraslado(Usuario u, int trasladoId, string motivo)
        {
            if (u == null || u.Rol != Roles.CEO) return Fallo("permiso", "Solo el CEO / Contratista puede rechazar traslados.");
            Traslado tr = Repo.ObtenerTraslado(trasladoId);
            if (tr == null) return Fallo("traslado", "La solicitud de traslado no existe.");
            if (tr.Estado != EstadosTraslado.Pendiente) return Fallo("traslado", "Esta solicitud ya fue resuelta (" + EstadosTraslado.Nombre(tr.Estado) + ").");
            motivo = Limpio(motivo);
            if (motivo.Length > 255) return Fallo("motivo", "El motivo no puede superar 255 caracteres.");

            Repo.RechazarTraslado(tr.Id, motivo, u.Id);
            Resultado r = new Resultado();
            r.Ok = true;
            r.Mensaje = "Traslado rechazado. El trabajador sigue en " + tr.ObraOrigenNombre + ".";
            return r;
        }

        /// <summary>Historial cronológico. El CEO ve todo; el encargado, los traslados de sus obras.</summary>
        public static List<Traslado> ListarTraslados(Usuario u, int trabajadorId)
        {
            if (u == null || (u.Rol != Roles.CEO && u.Rol != Roles.Encargado)) return new List<Traslado>();
            return Repo.ListarTraslados(trabajadorId, u.Rol == Roles.Encargado ? u.Id : 0);
        }

        // ---------- HU04: horas, asistencia y novedades ----------

        public static Resultado RegistrarHoras(Usuario u, int obraId, int trabajadorId, DateTime fecha, bool asistio, decimal? horasOrd, decimal? horasExt)
        {
            Resultado r = new Resultado();
            Obra obra = Repo.ObtenerObra(obraId);
            if (obra == null) return Fallo("obra", "La obra no existe.");
            if (!PuedeGestionar(u, obra)) return Fallo("permiso", "No tiene permiso para registrar horas en esta obra.");
            if (obra.Estado != EstadosObra.Activa) return Fallo("obra", "Solo se registran horas en obras activas.");

            fecha = fecha.Date;
            if (fecha > Reloj.Hoy()) return Fallo("fecha", "No se pueden registrar horas de una fecha futura.");
            Periodo p = Periodo.De(fecha);
            if (Repo.PeriodoCerrado(p.Inicio))
                return Fallo("fecha", "El periodo " + p.Texto + " ya está cerrado; no se permiten registros.");

            Asignacion a = Repo.AsignacionVigenteEn(trabajadorId, fecha);
            if (a == null || a.ObraId != obraId)
                return Fallo("trabajador", "El trabajador no está asignado a esta obra en la fecha indicada.");

            List<Incapacidad> novedades = Repo.IncapacidadesDe(trabajadorId, fecha, fecha);
            if (novedades.Count > 0)
                return Fallo("trabajador", "El trabajador tiene una novedad ese día (" + TiposNovedad.Nombre(novedades[0].Tipo) + "); no se registran horas.");

            RegistroHoras existente = Repo.ObtenerRegistro(trabajadorId, fecha);
            if (existente != null && existente.ObraId != obraId)
                return Fallo("trabajador", "El trabajador ya tiene un registro de ese día en otra obra.");

            decimal ord = 0m, ext = 0m;
            if (asistio)
            {
                if (!horasOrd.HasValue) r.Error("ordinarias", "Ingrese las horas ordinarias trabajadas (use 0 si solo hubo horas extras).");
                else ord = horasOrd.Value;
                ext = horasExt.HasValue ? horasExt.Value : 0m;

                if (horasOrd.HasValue && (ord < 0m || ord > Parametros.HorasOrdinariasMax)) r.Error("ordinarias", MensajeHoras());
                if (ext < 0m || ext > Parametros.HorasExtrasMax) r.Error("extras", MensajeHoras());
                if (r.Errores.Count == 0 && ord == 0m && ext == 0m)
                    r.Error("ordinarias", "Si el trabajador asistió, ingrese las horas trabajadas.");
                if (r.Errores.Count > 0) return r;
            }

            decimal valorHora = a.Tarifa / Parametros.DivisorHorasMes;
            RegistroHoras h = new RegistroHoras();
            h.TrabajadorId = trabajadorId; h.ObraId = obraId; h.Fecha = fecha; h.Asistio = asistio;
            h.HorasOrdinarias = ord; h.HorasExtras = ext;
            h.CostoDia = Math.Round(ord * valorHora + ext * valorHora * Parametros.RecargoExtra, 2, MidpointRounding.AwayFromZero);
            Repo.GuardarRegistro(h, p.Inicio, u.Id);

            r.Ok = true;
            r.Mensaje = asistio ? "Registro guardado. Costo del día: " + h.CostoDia.ToString("N0") : "Inasistencia registrada.";
            return r;
        }

        /// <summary>Registra jornada estándar (asistió, horas ordinarias máximas, sin extras) a quienes no tienen registro ni novedad ese día.</summary>
        public static Resultado RegistrarJornadaEstandar(Usuario u, int obraId, DateTime fecha)
        {
            Obra obra = Repo.ObtenerObra(obraId);
            if (obra == null) return Fallo("obra", "La obra no existe.");
            if (!PuedeGestionar(u, obra)) return Fallo("permiso", "No tiene permiso para registrar horas en esta obra.");

            int registrados = 0;
            Resultado ultimoError = null;
            foreach (Asignacion a in Repo.AsignacionesEnFecha(obraId, fecha.Date))
            {
                if (Repo.ObtenerRegistro(a.TrabajadorId, fecha.Date) != null) continue;
                if (Repo.IncapacidadesDe(a.TrabajadorId, fecha.Date, fecha.Date).Count > 0) continue;
                Resultado r = RegistrarHoras(u, obraId, a.TrabajadorId, fecha, true, Parametros.HorasOrdinariasMax, 0m);
                if (r.Ok) registrados++; else ultimoError = r;
            }
            if (registrados == 0 && ultimoError != null) return ultimoError;

            Resultado ok = new Resultado();
            ok.Ok = true;
            ok.Id = registrados;
            ok.Mensaje = registrados + " trabajador(es) registrados con jornada estándar.";
            return ok;
        }

        public static Resultado RegistrarIncapacidad(Usuario u, int obraId, int trabajadorId, string tipo,
            DateTime? inicio, DateTime? fin, string soporte, bool reemplazarHoras)
        {
            Resultado r = new Resultado();
            Obra obra = Repo.ObtenerObra(obraId);
            if (obra == null) return Fallo("obra", "La obra no existe.");
            if (!PuedeGestionar(u, obra)) return Fallo("permiso", "No tiene permiso para registrar novedades en esta obra.");
            if (obra.Estado != EstadosObra.Activa) return Fallo("obra", "Solo se registran novedades en obras activas.");

            if (trabajadorId <= 0) r.Error("trabajador", "Seleccione el trabajador.");
            if (string.IsNullOrEmpty(tipo) || Array.IndexOf(TiposNovedad.Todos, tipo) < 0) r.Error("tipo", "Seleccione el tipo de novedad.");
            if (!inicio.HasValue) r.Error("inicio", "Indique la fecha de inicio.");
            if (!fin.HasValue) r.Error("fin", "Indique la fecha de fin.");
            soporte = Limpio(soporte);
            if (soporte.Length == 0) r.Error("soporte", "Indique el soporte (número de la incapacidad o descripción del documento).");
            else if (soporte.Length > 255) r.Error("soporte", "El soporte no puede superar 255 caracteres.");
            if (r.Errores.Count > 0) return r;

            DateTime ini = inicio.Value.Date, fn = fin.Value.Date;
            if (fn < ini) return Fallo("fin", "La fecha de fin no puede ser anterior a la de inicio.");

            Asignacion a = Repo.AsignacionVigenteEn(trabajadorId, ini);
            if (a == null || a.ObraId != obraId)
                return Fallo("trabajador", "El trabajador no está asignado a esta obra en la fecha de inicio de la novedad.");

            Periodo cerrado = PrimerPeriodoCerrado(ini, fn);
            if (cerrado != null)
                return Fallo("inicio", "El periodo " + cerrado.Texto + " ya está cerrado; no se pueden registrar novedades en esas fechas.");
            if (Repo.IncapacidadesDe(trabajadorId, ini, fn).Count > 0)
                return Fallo("inicio", "El trabajador ya tiene una novedad registrada que se cruza con esas fechas.");

            int conHoras = Repo.ContarRegistros(trabajadorId, ini, fn);
            if (conHoras > 0 && !reemplazarHoras)
            {
                r.ConflictoHoras = conHoras;
                r.Error("inicio", "Ya hay " + conHoras + " registro(s) de horas del trabajador en esas fechas. Si continúa, se reemplazan por la novedad.");
                return r;
            }

            Incapacidad i = new Incapacidad();
            i.TrabajadorId = trabajadorId; i.ObraId = obraId; i.Tipo = tipo;
            i.FechaInicio = ini; i.FechaFin = fn; i.Soporte = soporte;
            i.ValorDia = Math.Round(a.Tarifa / Parametros.DiasMesIncapacidad * TiposNovedad.Factor(tipo), 2, MidpointRounding.AwayFromZero);
            r.Id = Repo.CrearIncapacidad(i, conHoras > 0, u.Id);
            r.Ok = true;
            r.Mensaje = "Novedad registrada (" + i.Dias + " día(s)). Las horas de esos días quedan bloqueadas.";
            return r;
        }

        /// <summary>HU04 escenario 3: trabajadores con días hábiles (lunes a sábado) sin horas ni novedad en los periodos abiertos.</summary>
        public static List<Pendiente> TrabajadoresPendientes(Usuario u)
        {
            List<Pendiente> resultado = new List<Pendiente>();
            if (u == null || (u.Rol != Roles.Encargado && u.Rol != Roles.Contador && u.Rol != Roles.CEO)) return resultado;

            int enc = u.Rol == Roles.Encargado ? u.Id : 0;
            DateTime hoy = Reloj.Hoy();
            DateTime ayer = hoy.AddDays(-1);   // la jornada de hoy aún puede estar en curso

            Periodo actual = Periodo.De(hoy);
            Periodo anterior = actual.Anterior();
            List<Periodo> periodos = new List<Periodo>();
            if (!Repo.PeriodoCerrado(anterior.Inicio)) periodos.Add(anterior);
            periodos.Add(actual);

            Dictionary<string, Pendiente> mapa = new Dictionary<string, Pendiente>();
            foreach (Periodo p in periodos)
            {
                DateTime hasta = p.Fin < ayer ? p.Fin : ayer;
                if (hasta < p.Inicio) continue;

                foreach (Asignacion a in Repo.AsignacionesEnRango(p.Inicio, hasta, enc))
                {
                    DateTime desde = a.FechaInicio > p.Inicio ? a.FechaInicio : p.Inicio;
                    DateTime fin = (a.FechaFin.HasValue && a.FechaFin.Value < hasta) ? a.FechaFin.Value : hasta;
                    if (fin < desde) continue;

                    HashSet<DateTime> registradas = Repo.FechasRegistradas(a.TrabajadorId, desde, fin);
                    List<Incapacidad> novedades = Repo.IncapacidadesDe(a.TrabajadorId, desde, fin);

                    for (DateTime d = desde; d <= fin; d = d.AddDays(1))
                    {
                        if (d.DayOfWeek == DayOfWeek.Sunday) continue;
                        if (registradas.Contains(d)) continue;
                        bool conNovedad = false;
                        foreach (Incapacidad n in novedades)
                            if (d >= n.FechaInicio && d <= n.FechaFin) conNovedad = true;
                        if (conNovedad) continue;

                        string clave = a.TrabajadorId + "|" + a.ObraId;
                        Pendiente pend;
                        if (!mapa.TryGetValue(clave, out pend))
                        {
                            pend = new Pendiente();
                            pend.TrabajadorId = a.TrabajadorId; pend.TrabajadorNombre = a.TrabajadorNombre;
                            pend.ObraId = a.ObraId; pend.ObraNombre = a.ObraNombre;
                            mapa[clave] = pend;
                            resultado.Add(pend);
                        }
                        pend.Dias.Add(d);
                    }
                }
            }
            resultado.Sort(delegate (Pendiente x, Pendiente y)
            {
                int c = string.Compare(x.TrabajadorNombre, y.TrabajadorNombre, StringComparison.CurrentCultureIgnoreCase);
                return c != 0 ? c : string.Compare(x.ObraNombre, y.ObraNombre, StringComparison.CurrentCultureIgnoreCase);
            });
            return resultado;
        }

        // ---------- HU03 esc. 2: costo consolidado por trabajador y obra ----------

        public static List<LineaCosto> ResumenCostos(Usuario u, DateTime fechaEnPeriodo)
        {
            List<LineaCosto> lineas = new List<LineaCosto>();
            if (u == null || (u.Rol != Roles.CEO && u.Rol != Roles.Contador && u.Rol != Roles.Encargado)) return lineas;

            Periodo p = Periodo.De(fechaEnPeriodo);
            int enc = u.Rol == Roles.Encargado ? u.Id : 0;
            lineas = Repo.CostosHoras(p.Inicio, p.Fin, enc);

            foreach (Incapacidad i in Repo.IncapacidadesEnRango(p.Inicio, p.Fin, enc))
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

            lineas.Sort(delegate (LineaCosto x, LineaCosto y)
            {
                int c = string.Compare(x.TrabajadorNombre, y.TrabajadorNombre, StringComparison.CurrentCultureIgnoreCase);
                return c != 0 ? c : string.Compare(x.ObraNombre, y.ObraNombre, StringComparison.CurrentCultureIgnoreCase);
            });

            // Subtotal consolidado para quien trabajó en más de una obra (traslado) y total general.
            List<LineaCosto> conTotales = new List<LineaCosto>();
            LineaCosto general = new LineaCosto();
            general.TrabajadorNombre = "TOTAL DEL PERIODO"; general.ObraNombre = ""; general.EsTotal = true;

            int n = 0;
            while (n < lineas.Count)
            {
                int m = n;
                LineaCosto sub = new LineaCosto();
                sub.TrabajadorId = lineas[n].TrabajadorId; sub.TrabajadorNombre = lineas[n].TrabajadorNombre;
                sub.ObraNombre = "TOTAL consolidado del trabajador"; sub.EsTotal = true;
                while (m < lineas.Count && lineas[m].TrabajadorId == lineas[n].TrabajadorId)
                {
                    conTotales.Add(lineas[m]);
                    sub.Dias += lineas[m].Dias; sub.Horas += lineas[m].Horas;
                    sub.CostoHoras += lineas[m].CostoHoras; sub.CostoIncapacidad += lineas[m].CostoIncapacidad;
                    m++;
                }
                if (m - n > 1 && u.Rol != Roles.Encargado) conTotales.Add(sub);
                general.Dias += sub.Dias; general.Horas += sub.Horas;
                general.CostoHoras += sub.CostoHoras; general.CostoIncapacidad += sub.CostoIncapacidad;
                n = m;
            }
            if (conTotales.Count > 0) conTotales.Add(general);
            return conTotales;
        }

        // ---------- HU10 y HU05: ingresos y costos ----------

        public static Resultado RegistrarMovimiento(Usuario u, int obraId, string tipo, string concepto, decimal? valor, DateTime? fecha)
        {
            Resultado r = new Resultado();
            bool esSeguridad = tipo == TiposMovimiento.Seguridad;
            bool esContable = tipo == TiposMovimiento.Ingreso || tipo == TiposMovimiento.Fijo;
            if (!esSeguridad && !esContable) return Fallo("tipo", "Tipo de registro no válido.");

            // RN-12: los costos fijos y los ingresos los registra el contador; los de seguridad, SST.
            if (esSeguridad && (u == null || u.Rol != Roles.SST))
                return Fallo("permiso", "Los costos de seguridad solo los registra el profesional de SST.");
            if (esContable && (u == null || u.Rol != Roles.Contador))
                return Fallo("permiso", "Los ingresos y los costos fijos solo los registra el contador.");

            Obra obra = obraId > 0 ? Repo.ObtenerObra(obraId) : null;
            if (obra == null) r.Error("obra", "Seleccione la obra.");
            concepto = Limpio(concepto);
            if (tipo != TiposMovimiento.Ingreso && concepto.Length == 0) r.Error("concepto", "Indique el concepto.");
            if (concepto.Length > 100) r.Error("concepto", "El concepto no puede superar 100 caracteres.");
            if (!valor.HasValue) r.Error("valor", "Indique el valor (un número mayor que cero).");
            else if (valor.Value <= 0m) r.Error("valor", "El valor debe ser mayor que cero. Corríjalo para registrar.");
            if (!fecha.HasValue) r.Error("fecha", "Indique la fecha.");
            if (r.Errores.Count > 0) return r;

            if (obra.Estado != EstadosObra.Activa) return Fallo("obra", "Solo se registran ingresos y costos en obras activas.");
            Periodo p = Periodo.De(fecha.Value);
            if (Repo.PeriodoCerrado(p.Inicio))
                return Fallo("fecha", "El periodo " + p.Texto + " ya está cerrado; no se permiten registros.");

            Movimiento m = new Movimiento();
            m.ObraId = obraId; m.Tipo = tipo; m.Concepto = concepto; m.Valor = valor.Value;
            m.Fecha = fecha.Value.Date; m.PeriodoInicio = p.Inicio;
            r.Id = Repo.CrearMovimiento(m, u.Id);
            r.Ok = true;
            r.Mensaje = TiposMovimiento.Nombre(tipo) + " registrado en el periodo " + p.Texto + ".";
            return r;
        }

        public static Resultado RegistrarRequerimientoSst(Usuario u, int obraId, string tipo, string descripcion)
        {
            Resultado r = new Resultado();
            if (u == null || u.Rol != Roles.SST) return Fallo("permiso", "Solo el profesional de SST registra requerimientos de seguridad.");
            Obra obra = obraId > 0 ? Repo.ObtenerObra(obraId) : null;
            if (obra == null) r.Error("obra", "Seleccione la obra.");
            if (string.IsNullOrEmpty(tipo) || Array.IndexOf(TiposRequerimientoSst.Todos, tipo) < 0) r.Error("tipo", "Seleccione el tipo de requerimiento.");
            descripcion = Limpio(descripcion);
            if (descripcion.Length == 0) r.Error("descripcion", "Describa el requerimiento de seguridad.");
            else if (descripcion.Length > 255) r.Error("descripcion", "La descripción no puede superar 255 caracteres.");
            if (r.Errores.Count > 0) return r;
            if (obra.Estado == EstadosObra.Finalizada) return Fallo("obra", "La obra ya está finalizada.");

            RequerimientoSst q = new RequerimientoSst();
            q.ObraId = obraId; q.Tipo = tipo; q.Descripcion = descripcion;
            r.Id = Repo.CrearRequerimientoSst(q, u.Id);
            r.Ok = true;
            r.Mensaje = "Requerimiento de seguridad registrado.";
            return r;
        }

        public static List<EstadoSstTrabajador> ListarEstadosSst(Usuario u, bool soloConAlertas)
        {
            if (u == null || (u.Rol != Roles.SST && u.Rol != Roles.CEO)) return new List<EstadoSstTrabajador>();
            return Repo.EstadosSst(soloConAlertas);
        }

        /// <summary>HU05 escenario 3: el profesional de SST registra que el requisito está vigente (o vuelve a pendiente).</summary>
        public static Resultado CambiarSst(Usuario u, int trabajadorId, bool vigente)
        {
            if (u == null || (u.Rol != Roles.SST && u.Rol != Roles.CEO))
                return Fallo("permiso", "Solo el profesional de SST puede cambiar el estado SST de un trabajador.");
            Trabajador t = trabajadorId > 0 ? Repo.ObtenerTrabajador(trabajadorId) : null;
            if (t == null) return Fallo("trabajador", "Seleccione un trabajador.");

            Repo.CambiarSst(trabajadorId, vigente, u.Id);
            Resultado r = new Resultado();
            r.Ok = true;
            r.Mensaje = vigente
                ? t.Nombre + ": requisitos SST registrados como vigentes. Ya se le puede asignar o trasladar."
                : t.Nombre + ": queda con requisito SST pendiente.";
            return r;
        }
    }
}
