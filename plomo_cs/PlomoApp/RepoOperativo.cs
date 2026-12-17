using System;
using System.Collections.Generic;
using System.Data;

namespace PlomoApp
{
    /// <summary>Consultas y escrituras del registro operativo: periodos, traslados, horas, novedades, costos y SST.</summary>
    public static partial class Repo
    {
        static decimal MN(IDataRecord r, int i) { return r.IsDBNull(i) ? 0m : Convert.ToDecimal(r.GetValue(i)); }
        static string Obra2(string alias) { return alias + ".Codigo || ' - ' || " + alias + ".Nombre"; }

        // ---------- Periodos ----------

        public static bool PeriodoCerrado(DateTime inicio)
        {
            using (IDbConnection c = Db.Abrir())
            {
                return Convert.ToInt32(Db.Escalar(c, "SELECT COUNT(*) FROM PeriodoCerrado WHERE PeriodoInicio = @p0", Db.Fecha(inicio))) > 0;
            }
        }

        public static void CerrarPeriodo(Periodo p, int usuarioId)
        {
            using (IDbConnection c = Db.Abrir())
            {
                Db.Ejecutar(c, "INSERT INTO PeriodoCerrado (PeriodoInicio, PeriodoFin, CerradoPor, FechaCierre) VALUES (@p0, @p1, @p2, @p3)",
                    Db.Fecha(p.Inicio), Db.Fecha(p.Fin), usuarioId, Db.Ahora());
            }
        }

        // ---------- Asignaciones (consultas para traslados y registro diario) ----------

        const string SelAsig =
            "SELECT a.Id, a.TrabajadorId, t.Nombre, t.Cedula, a.ObraId, o.Codigo || ' - ' || o.Nombre, a.Perfil, a.Tarifa, a.FechaInicio, a.FechaFin, t.SstHabilitado " +
            "FROM Asignacion a JOIN Trabajador t ON t.Id = a.TrabajadorId JOIN Obra o ON o.Id = a.ObraId ";

        static Asignacion LeerAsig(IDataRecord r)
        {
            Asignacion a = new Asignacion();
            a.Id = I(r, 0); a.TrabajadorId = I(r, 1); a.TrabajadorNombre = S(r, 2); a.Cedula = S(r, 3);
            a.ObraId = I(r, 4); a.ObraNombre = S(r, 5); a.Perfil = S(r, 6); a.Tarifa = M(r, 7);
            a.FechaInicio = F(r, 8); a.FechaFin = FN(r, 9); a.SstHabilitado = B(r, 10);
            return a;
        }

        /// <summary>Asignación del trabajador que cubre la fecha (null si no tiene).</summary>
        public static Asignacion AsignacionVigenteEn(int trabajadorId, DateTime fecha)
        {
            using (IDbConnection c = Db.Abrir())
            using (IDbCommand cmd = Db.Comando(c,
                SelAsig + "WHERE a.TrabajadorId = @p0 AND a.FechaInicio <= @p1 AND (a.FechaFin IS NULL OR a.FechaFin >= @p1) LIMIT 1",
                trabajadorId, Db.Fecha(fecha)))
            using (IDataReader r = cmd.ExecuteReader())
            {
                return r.Read() ? LeerAsig(r) : null;
            }
        }

        public static List<Asignacion> AsignacionesEnFecha(int obraId, DateTime fecha)
        {
            List<Asignacion> lista = new List<Asignacion>();
            using (IDbConnection c = Db.Abrir())
            using (IDbCommand cmd = Db.Comando(c,
                SelAsig + "WHERE a.ObraId = @p0 AND a.FechaInicio <= @p1 AND (a.FechaFin IS NULL OR a.FechaFin >= @p1) ORDER BY t.Nombre",
                obraId, Db.Fecha(fecha)))
            using (IDataReader r = cmd.ExecuteReader())
            {
                while (r.Read()) lista.Add(LeerAsig(r));
            }
            return lista;
        }

        /// <summary>Asignaciones de obras activas y trabajadores activos que se cruzan con el rango (encargadoId 0 = todas).</summary>
        public static List<Asignacion> AsignacionesEnRango(DateTime ini, DateTime fin, int encargadoId)
        {
            List<Asignacion> lista = new List<Asignacion>();
            using (IDbConnection c = Db.Abrir())
            using (IDbCommand cmd = Db.Comando(c,
                SelAsig + "WHERE a.FechaInicio <= @p1 AND (a.FechaFin IS NULL OR a.FechaFin >= @p0) " +
                "AND o.Estado = 'ACTIVA' AND t.Activo = 1 AND (@p2 = 0 OR o.EncargadoId = @p2) ORDER BY t.Nombre",
                Db.Fecha(ini), Db.Fecha(fin), encargadoId))
            using (IDataReader r = cmd.ExecuteReader())
            {
                while (r.Read()) lista.Add(LeerAsig(r));
            }
            return lista;
        }

        // ---------- Traslados ----------

        const string SelTraslado =
            "SELECT tr.Id, tr.TrabajadorId, t.Nombre, tr.ObraOrigenId, oo.Codigo || ' - ' || oo.Nombre, " +
            "tr.ObraDestinoId, od.Codigo || ' - ' || od.Nombre, tr.FechaTraslado, tr.Motivo, tr.Estado, " +
            "uc.Nombre, tr.FechaCreacion, ud.Nombre, tr.FechaDecision, tr.MotivoDecision " +
            "FROM Traslado tr JOIN Trabajador t ON t.Id = tr.TrabajadorId " +
            "JOIN Obra oo ON oo.Id = tr.ObraOrigenId JOIN Obra od ON od.Id = tr.ObraDestinoId " +
            "LEFT JOIN Usuario uc ON uc.Id = tr.CreadoPor LEFT JOIN Usuario ud ON ud.Id = tr.DecididoPor ";

        static Traslado LeerTraslado(IDataRecord r)
        {
            Traslado t = new Traslado();
            t.Id = I(r, 0); t.TrabajadorId = I(r, 1); t.TrabajadorNombre = S(r, 2);
            t.ObraOrigenId = I(r, 3); t.ObraOrigenNombre = S(r, 4);
            t.ObraDestinoId = I(r, 5); t.ObraDestinoNombre = S(r, 6);
            t.Fecha = F(r, 7); t.Motivo = S(r, 8); t.Estado = S(r, 9);
            t.SolicitadoPor = S(r, 10); t.FechaSolicitud = S(r, 11);
            t.DecididoPor = S(r, 12); t.FechaDecision = S(r, 13); t.MotivoDecision = S(r, 14);
            return t;
        }

        public static Traslado ObtenerTraslado(int id)
        {
            using (IDbConnection c = Db.Abrir())
            using (IDbCommand cmd = Db.Comando(c, SelTraslado + "WHERE tr.Id = @p0", id))
            using (IDataReader r = cmd.ExecuteReader())
            {
                return r.Read() ? LeerTraslado(r) : null;
            }
        }

        /// <summary>Historial en orden cronológico. trabajadorId 0 = todos; encargadoId 0 = sin filtro de obras.</summary>
        public static List<Traslado> ListarTraslados(int trabajadorId, int encargadoId)
        {
            List<Traslado> lista = new List<Traslado>();
            using (IDbConnection c = Db.Abrir())
            using (IDbCommand cmd = Db.Comando(c,
                SelTraslado + "WHERE (@p0 = 0 OR tr.TrabajadorId = @p0) AND (@p1 = 0 OR oo.EncargadoId = @p1 OR od.EncargadoId = @p1) " +
                "ORDER BY tr.FechaTraslado, tr.Id", trabajadorId, encargadoId))
            using (IDataReader r = cmd.ExecuteReader())
            {
                while (r.Read()) lista.Add(LeerTraslado(r));
            }
            return lista;
        }

        public static bool TienePendiente(int trabajadorId)
        {
            using (IDbConnection c = Db.Abrir())
            {
                return Convert.ToInt32(Db.Escalar(c, "SELECT COUNT(*) FROM Traslado WHERE TrabajadorId = @p0 AND Estado = 'PENDIENTE'", trabajadorId)) > 0;
            }
        }

        public static int CrearTraslado(Traslado t, int usuarioId)
        {
            string ahora = Db.Ahora();
            using (IDbConnection c = Db.Abrir())
            {
                Db.Ejecutar(c,
                    "INSERT INTO Traslado (TrabajadorId, ObraOrigenId, ObraDestinoId, FechaTraslado, Motivo, Estado, CreadoPor, FechaCreacion, ModificadoPor, FechaModificacion) " +
                    "VALUES (@p0, @p1, @p2, @p3, @p4, 'PENDIENTE', @p5, @p6, @p5, @p6)",
                    t.TrabajadorId, t.ObraOrigenId, t.ObraDestinoId, Db.Fecha(t.Fecha), t.Motivo, usuarioId, ahora);
                return UltimoId(c);
            }
        }

        /// <summary>
        /// Aprueba el traslado en una sola transacción: cierra la asignación en la obra origen el día anterior,
        /// abre la de la obra destino desde la fecha del traslado y marca la solicitud como aprobada.
        /// </summary>
        public static void AprobarTraslado(Traslado tr, Asignacion origen, decimal tarifaNueva, int usuarioId)
        {
            string ahora = Db.Ahora();
            using (IDbConnection c = Db.Abrir())
            {
                Db.IniciarTransaccion(c);
                try
                {
                    Db.Ejecutar(c, "UPDATE Asignacion SET FechaFin = @p0, ModificadoPor = @p1, FechaModificacion = @p2 WHERE Id = @p3",
                        Db.Fecha(tr.Fecha.AddDays(-1)), usuarioId, ahora, origen.Id);
                    Db.Ejecutar(c,
                        "INSERT INTO Asignacion (TrabajadorId, ObraId, Perfil, Tarifa, FechaInicio, FechaFin, CreadoPor, FechaCreacion, ModificadoPor, FechaModificacion) " +
                        "VALUES (@p0, @p1, @p2, @p3, @p4, @p5, @p6, @p7, @p6, @p7)",
                        tr.TrabajadorId, tr.ObraDestinoId, origen.Perfil, tarifaNueva, Db.Fecha(tr.Fecha),
                        origen.FechaFin.HasValue ? Db.Fecha(origen.FechaFin.Value) : null, usuarioId, ahora);
                    Db.Ejecutar(c,
                        "UPDATE Traslado SET Estado = 'APROBADO', DecididoPor = @p0, FechaDecision = @p1, ModificadoPor = @p0, FechaModificacion = @p1 WHERE Id = @p2",
                        usuarioId, ahora, tr.Id);
                    Db.ConfirmarTransaccion(c);
                }
                catch (Exception)
                {
                    Db.RevertirTransaccion(c);
                    throw;
                }
            }
        }

        public static void RechazarTraslado(int trasladoId, string motivo, int usuarioId)
        {
            string ahora = Db.Ahora();
            using (IDbConnection c = Db.Abrir())
            {
                Db.Ejecutar(c,
                    "UPDATE Traslado SET Estado = 'RECHAZADO', MotivoDecision = @p0, DecididoPor = @p1, FechaDecision = @p2, ModificadoPor = @p1, FechaModificacion = @p2 WHERE Id = @p3",
                    motivo, usuarioId, ahora, trasladoId);
            }
        }

        // ---------- Horas y asistencia ----------

        static RegistroHoras LeerRegistro(IDataRecord r)
        {
            RegistroHoras h = new RegistroHoras();
            h.Id = I(r, 0); h.TrabajadorId = I(r, 1); h.TrabajadorNombre = S(r, 2); h.ObraId = I(r, 3);
            h.Fecha = F(r, 4); h.Asistio = B(r, 5); h.HorasOrdinarias = M(r, 6); h.HorasExtras = M(r, 7); h.CostoDia = M(r, 8);
            return h;
        }

        const string SelRegistro =
            "SELECT h.Id, h.TrabajadorId, t.Nombre, h.ObraId, h.Fecha, h.Asistio, h.HorasOrdinarias, h.HorasExtras, h.CostoDia " +
            "FROM RegistroHoras h JOIN Trabajador t ON t.Id = h.TrabajadorId ";

        public static RegistroHoras ObtenerRegistro(int trabajadorId, DateTime fecha)
        {
            using (IDbConnection c = Db.Abrir())
            using (IDbCommand cmd = Db.Comando(c, SelRegistro + "WHERE h.TrabajadorId = @p0 AND h.Fecha = @p1", trabajadorId, Db.Fecha(fecha)))
            using (IDataReader r = cmd.ExecuteReader())
            {
                return r.Read() ? LeerRegistro(r) : null;
            }
        }

        public static List<RegistroHoras> RegistrosDia(int obraId, DateTime fecha)
        {
            List<RegistroHoras> lista = new List<RegistroHoras>();
            using (IDbConnection c = Db.Abrir())
            using (IDbCommand cmd = Db.Comando(c, SelRegistro + "WHERE h.ObraId = @p0 AND h.Fecha = @p1 ORDER BY t.Nombre", obraId, Db.Fecha(fecha)))
            using (IDataReader r = cmd.ExecuteReader())
            {
                while (r.Read()) lista.Add(LeerRegistro(r));
            }
            return lista;
        }

        public static HashSet<DateTime> FechasRegistradas(int trabajadorId, DateTime ini, DateTime fin)
        {
            HashSet<DateTime> fechas = new HashSet<DateTime>();
            using (IDbConnection c = Db.Abrir())
            using (IDbCommand cmd = Db.Comando(c,
                "SELECT Fecha FROM RegistroHoras WHERE TrabajadorId = @p0 AND Fecha >= @p1 AND Fecha <= @p2",
                trabajadorId, Db.Fecha(ini), Db.Fecha(fin)))
            using (IDataReader r = cmd.ExecuteReader())
            {
                while (r.Read()) fechas.Add(F(r, 0));
            }
            return fechas;
        }

        public static bool HayHorasDesde(int trabajadorId, int obraId, DateTime desde)
        {
            using (IDbConnection c = Db.Abrir())
            {
                return Convert.ToInt32(Db.Escalar(c,
                    "SELECT COUNT(*) FROM RegistroHoras WHERE TrabajadorId = @p0 AND ObraId = @p1 AND Fecha >= @p2",
                    trabajadorId, obraId, Db.Fecha(desde))) > 0;
            }
        }

        public static int ContarRegistros(int trabajadorId, DateTime ini, DateTime fin)
        {
            using (IDbConnection c = Db.Abrir())
            {
                return Convert.ToInt32(Db.Escalar(c,
                    "SELECT COUNT(*) FROM RegistroHoras WHERE TrabajadorId = @p0 AND Fecha >= @p1 AND Fecha <= @p2",
                    trabajadorId, Db.Fecha(ini), Db.Fecha(fin)));
            }
        }

        public static void GuardarRegistro(RegistroHoras h, DateTime periodoInicio, int usuarioId)
        {
            using (IDbConnection c = Db.Abrir())
            {
                Db.Ejecutar(c,
                    "INSERT INTO RegistroHoras (TrabajadorId, ObraId, Fecha, Asistio, HorasOrdinarias, HorasExtras, CostoDia, PeriodoInicio, CreadoPor, FechaCreacion, ModificadoPor, FechaModificacion) " +
                    "VALUES (@p0, @p1, @p2, @p3, @p4, @p5, @p6, @p7, @p8, @p9, @p8, @p9) " +
                    "ON CONFLICT (TrabajadorId, Fecha) DO UPDATE SET ObraId = excluded.ObraId, Asistio = excluded.Asistio, " +
                    "HorasOrdinarias = excluded.HorasOrdinarias, HorasExtras = excluded.HorasExtras, CostoDia = excluded.CostoDia, " +
                    "PeriodoInicio = excluded.PeriodoInicio, ModificadoPor = excluded.ModificadoPor, FechaModificacion = excluded.FechaModificacion",
                    h.TrabajadorId, h.ObraId, Db.Fecha(h.Fecha), h.Asistio, h.HorasOrdinarias, h.HorasExtras, h.CostoDia,
                    Db.Fecha(periodoInicio), usuarioId, Db.Ahora());
            }
        }

        // ---------- Incapacidades y novedades ----------

        const string SelIncap =
            "SELECT i.Id, i.TrabajadorId, t.Nombre, i.ObraId, o.Codigo || ' - ' || o.Nombre, i.Tipo, i.FechaInicio, i.FechaFin, i.Soporte, i.ValorDia " +
            "FROM Incapacidad i JOIN Trabajador t ON t.Id = i.TrabajadorId JOIN Obra o ON o.Id = i.ObraId ";

        static Incapacidad LeerIncap(IDataRecord r)
        {
            Incapacidad i = new Incapacidad();
            i.Id = I(r, 0); i.TrabajadorId = I(r, 1); i.TrabajadorNombre = S(r, 2); i.ObraId = I(r, 3); i.ObraNombre = S(r, 4);
            i.Tipo = S(r, 5); i.FechaInicio = F(r, 6); i.FechaFin = F(r, 7); i.Soporte = S(r, 8); i.ValorDia = M(r, 9);
            return i;
        }

        /// <summary>Incapacidades del trabajador que se cruzan con el rango.</summary>
        public static List<Incapacidad> IncapacidadesDe(int trabajadorId, DateTime ini, DateTime fin)
        {
            List<Incapacidad> lista = new List<Incapacidad>();
            using (IDbConnection c = Db.Abrir())
            using (IDbCommand cmd = Db.Comando(c, SelIncap + "WHERE i.TrabajadorId = @p0 AND i.FechaInicio <= @p2 AND i.FechaFin >= @p1 ORDER BY i.FechaInicio",
                trabajadorId, Db.Fecha(ini), Db.Fecha(fin)))
            using (IDataReader r = cmd.ExecuteReader())
            {
                while (r.Read()) lista.Add(LeerIncap(r));
            }
            return lista;
        }

        public static List<Incapacidad> IncapacidadesObra(int obraId)
        {
            List<Incapacidad> lista = new List<Incapacidad>();
            using (IDbConnection c = Db.Abrir())
            using (IDbCommand cmd = Db.Comando(c, SelIncap + "WHERE i.ObraId = @p0 ORDER BY i.FechaInicio DESC, i.Id DESC", obraId))
            using (IDataReader r = cmd.ExecuteReader())
            {
                while (r.Read()) lista.Add(LeerIncap(r));
            }
            return lista;
        }

        /// <summary>Incapacidades de todas las obras visibles que se cruzan con el rango (encargadoId 0 = todas).</summary>
        public static List<Incapacidad> IncapacidadesEnRango(DateTime ini, DateTime fin, int encargadoId)
        {
            List<Incapacidad> lista = new List<Incapacidad>();
            using (IDbConnection c = Db.Abrir())
            using (IDbCommand cmd = Db.Comando(c,
                SelIncap + "WHERE i.FechaInicio <= @p1 AND i.FechaFin >= @p0 AND (@p2 = 0 OR o.EncargadoId = @p2)",
                Db.Fecha(ini), Db.Fecha(fin), encargadoId))
            using (IDataReader r = cmd.ExecuteReader())
            {
                while (r.Read()) lista.Add(LeerIncap(r));
            }
            return lista;
        }

        /// <summary>Crea la incapacidad; si borrarHoras es true, elimina antes los registros de horas de esos días (misma transacción).</summary>
        public static int CrearIncapacidad(Incapacidad i, bool borrarHoras, int usuarioId)
        {
            string ahora = Db.Ahora();
            using (IDbConnection c = Db.Abrir())
            {
                Db.IniciarTransaccion(c);
                try
                {
                    if (borrarHoras)
                    {
                        Db.Ejecutar(c, "DELETE FROM RegistroHoras WHERE TrabajadorId = @p0 AND Fecha >= @p1 AND Fecha <= @p2",
                            i.TrabajadorId, Db.Fecha(i.FechaInicio), Db.Fecha(i.FechaFin));
                    }
                    Db.Ejecutar(c,
                        "INSERT INTO Incapacidad (TrabajadorId, ObraId, Tipo, FechaInicio, FechaFin, Soporte, ValorDia, CreadoPor, FechaCreacion, ModificadoPor, FechaModificacion) " +
                        "VALUES (@p0, @p1, @p2, @p3, @p4, @p5, @p6, @p7, @p8, @p7, @p8)",
                        i.TrabajadorId, i.ObraId, i.Tipo, Db.Fecha(i.FechaInicio), Db.Fecha(i.FechaFin), i.Soporte, i.ValorDia, usuarioId, ahora);
                    int id = UltimoId(c);
                    Db.ConfirmarTransaccion(c);
                    return id;
                }
                catch (Exception)
                {
                    Db.RevertirTransaccion(c);
                    throw;
                }
            }
        }

        // ---------- Ingresos y costos (fijos y de seguridad) ----------

        public static int CrearMovimiento(Movimiento m, int usuarioId)
        {
            using (IDbConnection c = Db.Abrir())
            {
                Db.Ejecutar(c,
                    "INSERT INTO Movimiento (ObraId, Tipo, Concepto, Valor, Fecha, PeriodoInicio, CreadoPor, FechaCreacion, ModificadoPor, FechaModificacion) " +
                    "VALUES (@p0, @p1, @p2, @p3, @p4, @p5, @p6, @p7, @p6, @p7)",
                    m.ObraId, m.Tipo, m.Concepto, m.Valor, Db.Fecha(m.Fecha), Db.Fecha(m.PeriodoInicio), usuarioId, Db.Ahora());
                return UltimoId(c);
            }
        }

        public static List<Movimiento> Movimientos(int obraId)
        {
            List<Movimiento> lista = new List<Movimiento>();
            using (IDbConnection c = Db.Abrir())
            using (IDbCommand cmd = Db.Comando(c,
                "SELECT m.Id, m.ObraId, m.Tipo, m.Concepto, m.Valor, m.Fecha, m.PeriodoInicio, u.Nombre " +
                "FROM Movimiento m LEFT JOIN Usuario u ON u.Id = m.CreadoPor WHERE m.ObraId = @p0 ORDER BY m.Fecha DESC, m.Id DESC", obraId))
            using (IDataReader r = cmd.ExecuteReader())
            {
                while (r.Read())
                {
                    Movimiento m = new Movimiento();
                    m.Id = I(r, 0); m.ObraId = I(r, 1); m.Tipo = S(r, 2); m.Concepto = S(r, 3); m.Valor = M(r, 4);
                    m.Fecha = F(r, 5); m.PeriodoInicio = F(r, 6); m.RegistradoPor = S(r, 7);
                    lista.Add(m);
                }
            }
            return lista;
        }

        // ---------- SST ----------

        public static int CrearRequerimientoSst(RequerimientoSst q, int usuarioId)
        {
            using (IDbConnection c = Db.Abrir())
            {
                Db.Ejecutar(c,
                    "INSERT INTO RequerimientoSst (ObraId, Tipo, Descripcion, CreadoPor, FechaCreacion, ModificadoPor, FechaModificacion) " +
                    "VALUES (@p0, @p1, @p2, @p3, @p4, @p3, @p4)", q.ObraId, q.Tipo, q.Descripcion, usuarioId, Db.Ahora());
                return UltimoId(c);
            }
        }

        public static List<RequerimientoSst> RequerimientosSst(int obraId)
        {
            List<RequerimientoSst> lista = new List<RequerimientoSst>();
            using (IDbConnection c = Db.Abrir())
            using (IDbCommand cmd = Db.Comando(c,
                "SELECT q.Id, q.ObraId, q.Tipo, q.Descripcion, u.Nombre, q.FechaCreacion " +
                "FROM RequerimientoSst q LEFT JOIN Usuario u ON u.Id = q.CreadoPor WHERE q.ObraId = @p0 ORDER BY q.Id DESC", obraId))
            using (IDataReader r = cmd.ExecuteReader())
            {
                while (r.Read())
                {
                    RequerimientoSst q = new RequerimientoSst();
                    q.Id = I(r, 0); q.ObraId = I(r, 1); q.Tipo = S(r, 2); q.Descripcion = S(r, 3);
                    q.RegistradoPor = S(r, 4); q.FechaRegistro = S(r, 5);
                    lista.Add(q);
                }
            }
            return lista;
        }

        /// <summary>Deja constancia de un bloqueo por requisito SST pendiente (sin repetir uno ya abierto).</summary>
        public static void RegistrarBloqueoSst(int trabajadorId, int obraId, string tipo, int usuarioId)
        {
            using (IDbConnection c = Db.Abrir())
            {
                int abiertos = Convert.ToInt32(Db.Escalar(c,
                    "SELECT COUNT(*) FROM BloqueoSst WHERE TrabajadorId = @p0 AND ObraId = @p1 AND Tipo = @p2 AND Resuelto = 0",
                    trabajadorId, obraId, tipo));
                if (abiertos > 0) return;
                Db.Ejecutar(c,
                    "INSERT INTO BloqueoSst (TrabajadorId, ObraId, Tipo, Resuelto, CreadoPor, FechaCreacion, ModificadoPor, FechaModificacion) " +
                    "VALUES (@p0, @p1, @p2, 0, @p3, @p4, @p3, @p4)", trabajadorId, obraId, tipo, usuarioId, Db.Ahora());
            }
        }

        public static List<EstadoSstTrabajador> EstadosSst(bool soloConAlertas)
        {
            List<EstadoSstTrabajador> lista = new List<EstadoSstTrabajador>();
            using (IDbConnection c = Db.Abrir())
            using (IDbCommand cmd = Db.Comando(c,
                "SELECT t.Id, t.Nombre, t.Cedula, t.SstHabilitado, " +
                "(SELECT COUNT(*) FROM BloqueoSst b WHERE b.TrabajadorId = t.Id AND b.Resuelto = 0) AS Alertas " +
                "FROM Trabajador t WHERE t.Activo = 1 AND (@p0 = 0 OR EXISTS (SELECT 1 FROM BloqueoSst b WHERE b.TrabajadorId = t.Id AND b.Resuelto = 0)) " +
                "ORDER BY Alertas DESC, t.Nombre", soloConAlertas ? 1 : 0))
            using (IDataReader r = cmd.ExecuteReader())
            {
                while (r.Read())
                {
                    EstadoSstTrabajador e = new EstadoSstTrabajador();
                    e.TrabajadorId = I(r, 0); e.Nombre = S(r, 1); e.Cedula = S(r, 2); e.SstHabilitado = B(r, 3); e.Alertas = I(r, 4);
                    lista.Add(e);
                }
            }
            return lista;
        }

        public static void CambiarSst(int trabajadorId, bool vigente, int usuarioId)
        {
            string ahora = Db.Ahora();
            using (IDbConnection c = Db.Abrir())
            {
                Db.IniciarTransaccion(c);
                try
                {
                    Db.Ejecutar(c, "UPDATE Trabajador SET SstHabilitado = @p0, ModificadoPor = @p1, FechaModificacion = @p2 WHERE Id = @p3",
                        vigente, usuarioId, ahora, trabajadorId);
                    if (vigente)
                    {
                        Db.Ejecutar(c, "UPDATE BloqueoSst SET Resuelto = 1, ModificadoPor = @p0, FechaModificacion = @p1 WHERE TrabajadorId = @p2 AND Resuelto = 0",
                            usuarioId, ahora, trabajadorId);
                    }
                    Db.ConfirmarTransaccion(c);
                }
                catch (Exception)
                {
                    Db.RevertirTransaccion(c);
                    throw;
                }
            }
        }

        // ---------- Costo de personal por trabajador y obra ----------

        /// <summary>Horas trabajadas y su costo por trabajador y obra en el rango (encargadoId 0 = todas las obras).</summary>
        public static List<LineaCosto> CostosHoras(DateTime ini, DateTime fin, int encargadoId)
        {
            List<LineaCosto> lista = new List<LineaCosto>();
            using (IDbConnection c = Db.Abrir())
            using (IDbCommand cmd = Db.Comando(c,
                "SELECT h.TrabajadorId, t.Nombre, h.ObraId, o.Codigo || ' - ' || o.Nombre, COUNT(*), SUM(h.HorasOrdinarias + h.HorasExtras), SUM(h.CostoDia) " +
                "FROM RegistroHoras h JOIN Trabajador t ON t.Id = h.TrabajadorId JOIN Obra o ON o.Id = h.ObraId " +
                "WHERE h.Fecha >= @p0 AND h.Fecha <= @p1 AND h.Asistio = 1 AND (@p2 = 0 OR o.EncargadoId = @p2) " +
                "GROUP BY h.TrabajadorId, t.Nombre, h.ObraId, o.Codigo, o.Nombre",
                Db.Fecha(ini), Db.Fecha(fin), encargadoId))
            using (IDataReader r = cmd.ExecuteReader())
            {
                while (r.Read())
                {
                    LineaCosto l = new LineaCosto();
                    l.TrabajadorId = I(r, 0); l.TrabajadorNombre = S(r, 1); l.ObraId = I(r, 2); l.ObraNombre = S(r, 3);
                    l.Dias = I(r, 4); l.Horas = MN(r, 5); l.CostoHoras = MN(r, 6);
                    lista.Add(l);
                }
            }
            return lista;
        }

        // ---------- Eliminar obras ----------

        static void ContarDependencia(List<string> partes, IDbConnection c, string etiqueta, string sql, int obraId)
        {
            int n = Convert.ToInt32(Db.Escalar(c, sql, obraId));
            if (n > 0) partes.Add(n + " " + etiqueta);
        }

        /// <summary>Texto con los registros históricos que impiden eliminar la obra ("" si no tiene ninguno).</summary>
        public static string DependenciasObra(int obraId)
        {
            List<string> partes = new List<string>();
            using (IDbConnection c = Db.Abrir())
            {
                ContarDependencia(partes, c, "asignación(es) de personal", "SELECT COUNT(*) FROM Asignacion WHERE ObraId = @p0", obraId);
                ContarDependencia(partes, c, "registro(s) de horas", "SELECT COUNT(*) FROM RegistroHoras WHERE ObraId = @p0", obraId);
                ContarDependencia(partes, c, "novedad(es) o incapacidad(es)", "SELECT COUNT(*) FROM Incapacidad WHERE ObraId = @p0", obraId);
                ContarDependencia(partes, c, "ingreso(s) o costo(s)", "SELECT COUNT(*) FROM Movimiento WHERE ObraId = @p0", obraId);
                ContarDependencia(partes, c, "traslado(s)", "SELECT COUNT(*) FROM Traslado WHERE ObraOrigenId = @p0 OR ObraDestinoId = @p0", obraId);
            }
            return string.Join(", ", partes.ToArray());
        }

        /// <summary>Elimina la obra y su configuración (cupos, requerimientos de seguridad y alertas) en una transacción.</summary>
        public static void EliminarObra(int obraId)
        {
            using (IDbConnection c = Db.Abrir())
            {
                Db.IniciarTransaccion(c);
                try
                {
                    Db.Ejecutar(c, "DELETE FROM Requerimiento WHERE ObraId = @p0", obraId);
                    Db.Ejecutar(c, "DELETE FROM RequerimientoSst WHERE ObraId = @p0", obraId);
                    Db.Ejecutar(c, "DELETE FROM BloqueoSst WHERE ObraId = @p0", obraId);
                    Db.Ejecutar(c, "DELETE FROM Obra WHERE Id = @p0", obraId);
                    Db.ConfirmarTransaccion(c);
                }
                catch (Exception)
                {
                    Db.RevertirTransaccion(c);
                    throw;
                }
            }
        }
    }
}
