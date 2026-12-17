using System;
using System.Collections.Generic;
using System.Data;

namespace PlomoApp
{
    /// <summary>Consultas y escrituras de la liquidación de nómina (HU07/HU10), la rentabilidad (HU08/HU09) y la importación (HU12).</summary>
    public static partial class Repo
    {
        // ---------- Periodos cerrados ----------

        public static DateTime? FechaCierre(DateTime periodoInicio)
        {
            using (IDbConnection c = Db.Abrir())
            {
                object o = Db.Escalar(c, "SELECT FechaCierre FROM PeriodoCerrado WHERE PeriodoInicio = @p0", Db.Fecha(periodoInicio));
                if (o == null || o == DBNull.Value) return null;
                return Db.LeerFecha(Convert.ToString(o));
            }
        }

        /// <summary>Periodos cerrados (del más reciente al más antiguo), con la fecha en que se cerraron.</summary>
        public static List<Periodo> PeriodosCerrados()
        {
            List<Periodo> lista = new List<Periodo>();
            using (IDbConnection c = Db.Abrir())
            using (IDbCommand cmd = Db.Comando(c, "SELECT PeriodoInicio, PeriodoFin, FechaCierre FROM PeriodoCerrado ORDER BY PeriodoInicio DESC"))
            using (IDataReader r = cmd.ExecuteReader())
            {
                while (r.Read())
                {
                    Periodo p = new Periodo();
                    p.Inicio = F(r, 0);
                    p.Fin = F(r, 1);
                    p.Cierre = FN(r, 2);
                    lista.Add(p);
                }
            }
            return lista;
        }

        // ---------- Auditoría ----------

        static void Auditar(IDbConnection c, string entidad, int entidadId, string accion, string detalle, int usuarioId)
        {
            Db.Ejecutar(c,
                "INSERT INTO Auditoria (Entidad, EntidadId, Accion, Detalle, UsuarioId, Fecha) VALUES (@p0, @p1, @p2, @p3, @p4, @p5)",
                entidad, entidadId, accion, detalle, usuarioId, Db.Ahora());
        }

        public static void Auditar(string entidad, int entidadId, string accion, string detalle, int usuarioId)
        {
            using (IDbConnection c = Db.Abrir())
            {
                Auditar(c, entidad, entidadId, accion, detalle, usuarioId);
            }
        }

        /// <summary>Registros de auditoría, del más reciente al más antiguo. entidadId 0 = todos los de esa entidad.</summary>
        public static List<AuditoriaRegistro> ListarAuditoria(string entidad, int entidadId)
        {
            List<AuditoriaRegistro> lista = new List<AuditoriaRegistro>();
            using (IDbConnection c = Db.Abrir())
            using (IDbCommand cmd = Db.Comando(c,
                "SELECT a.Id, a.Entidad, a.EntidadId, a.Accion, a.Detalle, u.Nombre, a.Fecha " +
                "FROM Auditoria a LEFT JOIN Usuario u ON u.Id = a.UsuarioId " +
                "WHERE a.Entidad = @p0 AND (@p1 = 0 OR a.EntidadId = @p1) ORDER BY a.Id DESC", entidad, entidadId))
            using (IDataReader r = cmd.ExecuteReader())
            {
                while (r.Read())
                {
                    AuditoriaRegistro a = new AuditoriaRegistro();
                    a.Id = I(r, 0); a.Entidad = S(r, 1); a.EntidadId = I(r, 2); a.Accion = S(r, 3);
                    a.Detalle = S(r, 4); a.Usuario = S(r, 5); a.Fecha = S(r, 6);
                    lista.Add(a);
                }
            }
            return lista;
        }

        // ---------- Liquidaciones ----------

        const string SelLiq =
            "SELECT l.Id, l.PeriodoInicio, l.PeriodoFin, l.Estado, l.TotalDevengado, l.TotalDeducciones, l.TotalNeto, " +
            "ug.Nombre, l.FechaGeneracion, ud.Nombre, l.FechaDecision, l.MotivoAjuste " +
            "FROM Liquidacion l LEFT JOIN Usuario ug ON ug.Id = l.GeneradaPor LEFT JOIN Usuario ud ON ud.Id = l.DecididaPor ";

        static Liquidacion LeerLiq(IDataRecord r)
        {
            Liquidacion l = new Liquidacion();
            l.Id = I(r, 0); l.PeriodoInicio = F(r, 1); l.PeriodoFin = F(r, 2); l.Estado = S(r, 3);
            l.TotalDevengado = M(r, 4); l.TotalDeducciones = M(r, 5); l.TotalNeto = M(r, 6);
            l.GeneradaPor = S(r, 7); l.FechaGeneracion = S(r, 8); l.DecididaPor = S(r, 9);
            l.FechaDecision = S(r, 10); l.MotivoAjuste = S(r, 11);
            return l;
        }

        /// <summary>Liquidaciones sin sus trabajadores (para listados), del periodo más reciente al más antiguo.</summary>
        public static List<Liquidacion> ListarLiquidaciones()
        {
            List<Liquidacion> lista = new List<Liquidacion>();
            using (IDbConnection c = Db.Abrir())
            using (IDbCommand cmd = Db.Comando(c, SelLiq + "ORDER BY l.PeriodoInicio DESC"))
            using (IDataReader r = cmd.ExecuteReader())
            {
                while (r.Read()) lista.Add(LeerLiq(r));
            }
            return lista;
        }

        /// <summary>Liquidación con todos sus trabajadores y el desglose por obra (null si no existe).</summary>
        public static Liquidacion ObtenerLiquidacion(int id)
        {
            using (IDbConnection c = Db.Abrir())
            {
                Liquidacion l = null;
                using (IDbCommand cmd = Db.Comando(c, SelLiq + "WHERE l.Id = @p0", id))
                using (IDataReader r = cmd.ExecuteReader())
                {
                    if (r.Read()) l = LeerLiq(r);
                }
                if (l != null) CargarHijos(c, l);
                return l;
            }
        }

        /// <summary>Liquidación del periodo (sin trabajadores); null si el periodo aún no se ha liquidado.</summary>
        public static Liquidacion LiquidacionDePeriodo(DateTime periodoInicio)
        {
            using (IDbConnection c = Db.Abrir())
            using (IDbCommand cmd = Db.Comando(c, SelLiq + "WHERE l.PeriodoInicio = @p0", Db.Fecha(periodoInicio)))
            using (IDataReader r = cmd.ExecuteReader())
            {
                return r.Read() ? LeerLiq(r) : null;
            }
        }

        static void CargarHijos(IDbConnection c, Liquidacion liq)
        {
            Dictionary<int, LiquidacionTrabajador> mapa = new Dictionary<int, LiquidacionTrabajador>();
            using (IDbCommand cmd = Db.Comando(c,
                "SELECT lt.Id, lt.TrabajadorId, t.Nombre, t.Cedula, lt.Devengado, lt.Salud, lt.Pension, lt.Neto " +
                "FROM LiquidacionTrabajador lt JOIN Trabajador t ON t.Id = lt.TrabajadorId " +
                "WHERE lt.LiquidacionId = @p0 ORDER BY t.Nombre, t.Id", liq.Id))
            using (IDataReader r = cmd.ExecuteReader())
            {
                while (r.Read())
                {
                    LiquidacionTrabajador lt = new LiquidacionTrabajador();
                    lt.Id = I(r, 0); lt.TrabajadorId = I(r, 1); lt.TrabajadorNombre = S(r, 2); lt.Cedula = S(r, 3);
                    lt.Devengado = M(r, 4); lt.Salud = M(r, 5); lt.Pension = M(r, 6); lt.Neto = M(r, 7);
                    liq.Trabajadores.Add(lt);
                    mapa[lt.TrabajadorId] = lt;
                }
            }
            using (IDbCommand cmd = Db.Comando(c,
                "SELECT d.TrabajadorId, d.ObraId, o.Codigo || ' - ' || o.Nombre, d.Dias, d.Horas, d.CostoHoras, d.CostoIncapacidad " +
                "FROM LiquidacionDetalle d JOIN Obra o ON o.Id = d.ObraId " +
                "WHERE d.LiquidacionId = @p0 ORDER BY o.Codigo", liq.Id))
            using (IDataReader r = cmd.ExecuteReader())
            {
                while (r.Read())
                {
                    LiquidacionTrabajador lt;
                    if (!mapa.TryGetValue(I(r, 0), out lt)) continue;
                    LiquidacionDetalle d = new LiquidacionDetalle();
                    d.TrabajadorId = I(r, 0); d.ObraId = I(r, 1); d.ObraNombre = S(r, 2); d.Dias = I(r, 3);
                    d.Horas = M(r, 4); d.CostoHoras = M(r, 5); d.CostoIncapacidad = M(r, 6);
                    lt.Detalle.Add(d);
                }
            }
        }

        /// <summary>
        /// Crea la liquidación (liq.Id = 0) o, si ya existe, reemplaza su contenido y la deja en el estado indicado,
        /// todo en una transacción y con su registro de auditoría.
        /// </summary>
        public static int GuardarLiquidacion(Liquidacion liq, int usuarioId, string accion, string detalleAuditoria)
        {
            string ahora = Db.Ahora();
            using (IDbConnection c = Db.Abrir())
            {
                Db.IniciarTransaccion(c);
                try
                {
                    int id = liq.Id;
                    if (id == 0)
                    {
                        Db.Ejecutar(c,
                            "INSERT INTO Liquidacion (PeriodoInicio, PeriodoFin, Estado, TotalDevengado, TotalDeducciones, TotalNeto, GeneradaPor, FechaGeneracion) " +
                            "VALUES (@p0, @p1, @p2, @p3, @p4, @p5, @p6, @p7)",
                            Db.Fecha(liq.PeriodoInicio), Db.Fecha(liq.PeriodoFin), liq.Estado, liq.TotalDevengado,
                            liq.TotalDeducciones, liq.TotalNeto, usuarioId, ahora);
                        id = UltimoId(c);
                    }
                    else
                    {
                        Db.Ejecutar(c, "DELETE FROM LiquidacionDetalle WHERE LiquidacionId = @p0", id);
                        Db.Ejecutar(c, "DELETE FROM LiquidacionTrabajador WHERE LiquidacionId = @p0", id);
                        Db.Ejecutar(c,
                            "UPDATE Liquidacion SET Estado = @p0, TotalDevengado = @p1, TotalDeducciones = @p2, TotalNeto = @p3, " +
                            "GeneradaPor = @p4, FechaGeneracion = @p5, DecididaPor = NULL, FechaDecision = NULL, MotivoAjuste = NULL WHERE Id = @p6",
                            liq.Estado, liq.TotalDevengado, liq.TotalDeducciones, liq.TotalNeto, usuarioId, ahora, id);
                    }

                    foreach (LiquidacionTrabajador lt in liq.Trabajadores)
                    {
                        Db.Ejecutar(c,
                            "INSERT INTO LiquidacionTrabajador (LiquidacionId, TrabajadorId, Devengado, Salud, Pension, Neto) VALUES (@p0, @p1, @p2, @p3, @p4, @p5)",
                            id, lt.TrabajadorId, lt.Devengado, lt.Salud, lt.Pension, lt.Neto);
                        foreach (LiquidacionDetalle d in lt.Detalle)
                        {
                            Db.Ejecutar(c,
                                "INSERT INTO LiquidacionDetalle (LiquidacionId, TrabajadorId, ObraId, Dias, Horas, CostoHoras, CostoIncapacidad) VALUES (@p0, @p1, @p2, @p3, @p4, @p5, @p6)",
                                id, lt.TrabajadorId, d.ObraId, d.Dias, d.Horas, d.CostoHoras, d.CostoIncapacidad);
                        }
                    }

                    Auditar(c, "LIQUIDACION", id, accion, detalleAuditoria, usuarioId);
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

        /// <summary>Cambia el estado (autorizada o en ajuste) dejando fecha, usuario, motivo y auditoría, en una transacción.</summary>
        public static void CambiarEstadoLiquidacion(int id, string estado, string motivo, int usuarioId, string accion, string detalleAuditoria)
        {
            using (IDbConnection c = Db.Abrir())
            {
                Db.IniciarTransaccion(c);
                try
                {
                    Db.Ejecutar(c,
                        "UPDATE Liquidacion SET Estado = @p0, DecididaPor = @p1, FechaDecision = @p2, MotivoAjuste = @p3 WHERE Id = @p4",
                        estado, usuarioId, Db.Ahora(), motivo, id);
                    Auditar(c, "LIQUIDACION", id, accion, detalleAuditoria, usuarioId);
                    Db.ConfirmarTransaccion(c);
                }
                catch (Exception)
                {
                    Db.RevertirTransaccion(c);
                    throw;
                }
            }
        }

        /// <summary>
        /// Inconsistencias que impiden liquidar el periodo: traslados sin fecha y trabajadores asignados sin tarifa.
        /// Devuelve una lista de mensajes (vacía si todo está en orden).
        /// </summary>
        public static List<string> InconsistenciasLiquidacion(DateTime ini, DateTime fin)
        {
            List<string> lista = new List<string>();
            using (IDbConnection c = Db.Abrir())
            {
                using (IDbCommand cmd = Db.Comando(c,
                    "SELECT tr.Id, t.Nombre FROM Traslado tr JOIN Trabajador t ON t.Id = tr.TrabajadorId " +
                    "WHERE tr.Estado <> 'RECHAZADO' AND (tr.FechaTraslado IS NULL OR TRIM(tr.FechaTraslado) = '') ORDER BY tr.Id"))
                using (IDataReader r = cmd.ExecuteReader())
                {
                    while (r.Read())
                        lista.Add("El traslado #" + I(r, 0) + " de " + S(r, 1) + " no tiene fecha: no se puede repartir su costo entre las obras.");
                }

                using (IDbCommand cmd = Db.Comando(c,
                    "SELECT DISTINCT t.Id, t.Nombre FROM Asignacion a JOIN Trabajador t ON t.Id = a.TrabajadorId " +
                    "WHERE a.FechaInicio <= @p1 AND (a.FechaFin IS NULL OR a.FechaFin >= @p0) " +
                    "AND (a.Tarifa IS NULL OR a.Tarifa <= 0 OR t.SalarioBase IS NULL OR t.SalarioBase <= 0) ORDER BY t.Nombre",
                    Db.Fecha(ini), Db.Fecha(fin)))
                using (IDataReader r = cmd.ExecuteReader())
                {
                    while (r.Read())
                        lista.Add(S(r, 1) + " no tiene tarifa (salario base) válida en una asignación del periodo.");
                }
            }
            return lista;
        }

        // ---------- Rentabilidad por obra y periodo liquidado ----------

        static FilaRentabilidad FilaDe(Dictionary<string, FilaRentabilidad> mapa, List<FilaRentabilidad> lista,
            Dictionary<int, Obra> obras, int obraId, DateTime periodo)
        {
            string clave = obraId + "|" + Db.Fecha(periodo);
            FilaRentabilidad f;
            if (!mapa.TryGetValue(clave, out f))
            {
                f = new FilaRentabilidad();
                f.ObraId = obraId;
                f.PeriodoInicio = periodo;
                f.Periodos = 1;
                Obra o;
                if (obras.TryGetValue(obraId, out o))
                {
                    f.Codigo = o.Codigo; f.Nombre = o.Nombre; f.Actividad = o.Actividad;
                    f.Presupuesto = o.Presupuesto.HasValue ? o.Presupuesto.Value : 0m;
                }
                mapa[clave] = f;
                lista.Add(f);
            }
            return f;
        }

        /// <summary>
        /// Ingresos y costos por obra y periodo, solo de periodos que ya tienen liquidación, hasta el periodo que comienza en "hasta"
        /// (null = sin tope). obraId 0 = todas las obras. El costo de personal sale de la liquidación; ingresos, costos fijos y
        /// de seguridad salen de los movimientos registrados en esos periodos.
        /// </summary>
        public static List<FilaRentabilidad> Rentabilidad(DateTime? hasta, int obraId)
        {
            Dictionary<string, FilaRentabilidad> mapa = new Dictionary<string, FilaRentabilidad>();
            List<FilaRentabilidad> lista = new List<FilaRentabilidad>();
            Dictionary<int, Obra> obras = new Dictionary<int, Obra>();
            foreach (Obra o in ListarObras(0)) obras[o.Id] = o;
            string tope = hasta.HasValue ? Db.Fecha(hasta.Value) : null;

            using (IDbConnection c = Db.Abrir())
            {
                using (IDbCommand cmd = Db.Comando(c,
                    "SELECT d.ObraId, l.PeriodoInicio, SUM(d.CostoHoras), SUM(d.CostoIncapacidad), " +
                    "COUNT(DISTINCT CASE WHEN d.Dias > 0 THEN d.TrabajadorId END), SUM(d.Dias) " +
                    "FROM LiquidacionDetalle d JOIN Liquidacion l ON l.Id = d.LiquidacionId " +
                    "WHERE (@p0 IS NULL OR l.PeriodoInicio <= @p0) AND (@p1 = 0 OR d.ObraId = @p1) " +
                    "GROUP BY d.ObraId, l.PeriodoInicio", tope, obraId))
                using (IDataReader r = cmd.ExecuteReader())
                {
                    while (r.Read())
                    {
                        FilaRentabilidad f = FilaDe(mapa, lista, obras, I(r, 0), F(r, 1));
                        f.ManoObra += MN(r, 2);
                        f.Incapacidades += MN(r, 3);
                        f.TrabajadoresPeriodo += I(r, 4);
                        f.DiasTrabajados += (int)MN(r, 5);
                    }
                }

                using (IDbCommand cmd = Db.Comando(c,
                    "SELECT m.ObraId, m.PeriodoInicio, m.Tipo, SUM(m.Valor) FROM Movimiento m " +
                    "WHERE m.PeriodoInicio IN (SELECT PeriodoInicio FROM Liquidacion) " +
                    "AND (@p0 IS NULL OR m.PeriodoInicio <= @p0) AND (@p1 = 0 OR m.ObraId = @p1) " +
                    "GROUP BY m.ObraId, m.PeriodoInicio, m.Tipo", tope, obraId))
                using (IDataReader r = cmd.ExecuteReader())
                {
                    while (r.Read())
                    {
                        FilaRentabilidad f = FilaDe(mapa, lista, obras, I(r, 0), F(r, 1));
                        string tipo = S(r, 2);
                        decimal valor = MN(r, 3);
                        if (tipo == TiposMovimiento.Ingreso) f.Ingresos += valor;
                        else if (tipo == TiposMovimiento.Fijo) f.Fijos += valor;
                        else if (tipo == TiposMovimiento.Seguridad) f.Sst += valor;
                    }
                }
            }

            lista.Sort(delegate (FilaRentabilidad x, FilaRentabilidad y)
            {
                int cmp = string.Compare(x.Codigo, y.Codigo, StringComparison.OrdinalIgnoreCase);
                return cmp != 0 ? cmp : x.PeriodoInicio.CompareTo(y.PeriodoInicio);
            });
            return lista;
        }

        // ---------- Importación ----------

        public static bool ExisteMovimiento(int obraId, string tipo, string concepto, decimal valor, DateTime fecha)
        {
            using (IDbConnection c = Db.Abrir())
            {
                return Convert.ToInt32(Db.Escalar(c,
                    "SELECT COUNT(*) FROM Movimiento WHERE ObraId = @p0 AND Tipo = @p1 AND COALESCE(Concepto, '') = @p2 " +
                    "AND ABS(Valor - @p3) < 0.005 AND Fecha = @p4",
                    obraId, tipo, concepto == null ? "" : concepto, valor, Db.Fecha(fecha))) > 0;
            }
        }

        /// <summary>Inserta los trabajadores en una sola transacción; los que ya existen (misma cédula) se omiten y se devuelven en "omitidos".</summary>
        public static int ImportarTrabajadores(List<Trabajador> lista, int usuarioId, List<Trabajador> omitidos)
        {
            string ahora = Db.Ahora();
            int cargados = 0;
            using (IDbConnection c = Db.Abrir())
            {
                Db.IniciarTransaccion(c);
                try
                {
                    foreach (Trabajador t in lista)
                    {
                        long ya = Convert.ToInt64(Db.Escalar(c, "SELECT COUNT(*) FROM Trabajador WHERE Cedula = @p0", t.Cedula));
                        if (ya > 0) { omitidos.Add(t); continue; }
                        Db.Ejecutar(c,
                            "INSERT INTO Trabajador (Cedula, Nombre, Telefono, Direccion, SalarioBase, FechaIngreso, Activo, SstHabilitado, CreadoPor, FechaCreacion, ModificadoPor, FechaModificacion) " +
                            "VALUES (@p0, @p1, @p2, @p3, @p4, @p5, @p6, @p7, @p8, @p9, @p8, @p9)",
                            t.Cedula, t.Nombre, t.Telefono, t.Direccion, t.SalarioBase.Value, Db.Fecha(t.FechaIngreso),
                            t.Activo, t.SstHabilitado, usuarioId, ahora);
                        cargados++;
                    }
                    Db.ConfirmarTransaccion(c);
                    return cargados;
                }
                catch (Exception)
                {
                    Db.RevertirTransaccion(c);
                    throw;
                }
            }
        }

        /// <summary>Inserta los movimientos en una sola transacción.</summary>
        public static int ImportarMovimientos(List<Movimiento> lista, int usuarioId)
        {
            string ahora = Db.Ahora();
            using (IDbConnection c = Db.Abrir())
            {
                Db.IniciarTransaccion(c);
                try
                {
                    foreach (Movimiento m in lista)
                    {
                        Db.Ejecutar(c,
                            "INSERT INTO Movimiento (ObraId, Tipo, Concepto, Valor, Fecha, PeriodoInicio, CreadoPor, FechaCreacion, ModificadoPor, FechaModificacion) " +
                            "VALUES (@p0, @p1, @p2, @p3, @p4, @p5, @p6, @p7, @p6, @p7)",
                            m.ObraId, m.Tipo, m.Concepto, m.Valor, Db.Fecha(m.Fecha), Db.Fecha(m.PeriodoInicio), usuarioId, ahora);
                    }
                    Db.ConfirmarTransaccion(c);
                    return lista.Count;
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
