using System;
using System.Collections.Generic;
using System.Data;

namespace PlomoApp
{
    /// <summary>Consultas y escrituras a la base de datos (sin reglas de negocio).</summary>
    public static partial class Repo
    {
        static int I(IDataRecord r, int i) { return Convert.ToInt32(r.GetValue(i)); }
        static string S(IDataRecord r, int i) { return r.IsDBNull(i) ? null : Convert.ToString(r.GetValue(i)); }
        static decimal M(IDataRecord r, int i) { return Convert.ToDecimal(r.GetValue(i)); }
        static bool B(IDataRecord r, int i) { return Convert.ToInt32(r.GetValue(i)) != 0; }
        static DateTime F(IDataRecord r, int i) { return Db.LeerFecha(Convert.ToString(r.GetValue(i))); }
        static DateTime? FN(IDataRecord r, int i) { return r.IsDBNull(i) ? (DateTime?)null : Db.LeerFecha(Convert.ToString(r.GetValue(i))); }

        static int UltimoId(IDbConnection c)
        {
            return Convert.ToInt32(Db.Escalar(c, "SELECT last_insert_rowid()"));
        }

        // ---------- Usuarios ----------

        public static Usuario Autenticar(string username, string clave)
        {
            using (IDbConnection c = Db.Abrir())
            using (IDbCommand cmd = Db.Comando(c,
                "SELECT Id, Username, Nombre, Rol FROM Usuario WHERE Username = @p0 COLLATE NOCASE AND PasswordHash = @p1 AND Activo = 1",
                username, Db.Hash(clave)))
            using (IDataReader r = cmd.ExecuteReader())
            {
                if (!r.Read()) return null;
                Usuario u = new Usuario();
                u.Id = I(r, 0); u.Username = S(r, 1); u.Nombre = S(r, 2); u.Rol = S(r, 3);
                return u;
            }
        }

        public static List<Usuario> Encargados()
        {
            List<Usuario> lista = new List<Usuario>();
            using (IDbConnection c = Db.Abrir())
            using (IDbCommand cmd = Db.Comando(c,
                "SELECT Id, Username, Nombre, Rol FROM Usuario WHERE Rol = @p0 AND Activo = 1 ORDER BY Nombre", Roles.Encargado))
            using (IDataReader r = cmd.ExecuteReader())
            {
                while (r.Read())
                {
                    Usuario u = new Usuario();
                    u.Id = I(r, 0); u.Username = S(r, 1); u.Nombre = S(r, 2); u.Rol = S(r, 3);
                    lista.Add(u);
                }
            }
            return lista;
        }

        // ---------- Obras ----------

        const string SelObra =
            "SELECT o.Id, o.Codigo, o.Nombre, o.Sede, o.Presupuesto, o.CostosFijos, o.FechaInicio, o.Estado, o.EncargadoId, u.Nombre, o.Actividad " +
            "FROM Obra o JOIN Usuario u ON u.Id = o.EncargadoId ";

        static Obra LeerObra(IDataRecord r)
        {
            Obra o = new Obra();
            o.Id = I(r, 0); o.Codigo = S(r, 1); o.Nombre = S(r, 2); o.Sede = S(r, 3);
            o.Presupuesto = M(r, 4); o.CostosFijos = M(r, 5); o.FechaInicio = F(r, 6);
            o.Estado = S(r, 7); o.EncargadoId = I(r, 8); o.EncargadoNombre = S(r, 9); o.Actividad = S(r, 10);
            return o;
        }

        /// <summary>Si encargadoId es 0 devuelve todas las obras; si no, solo las de ese encargado.</summary>
        public static List<Obra> ListarObras(int encargadoId)
        {
            List<Obra> lista = new List<Obra>();
            using (IDbConnection c = Db.Abrir())
            using (IDbCommand cmd = Db.Comando(c, SelObra + "WHERE (@p0 = 0 OR o.EncargadoId = @p0) ORDER BY o.Codigo", encargadoId))
            using (IDataReader r = cmd.ExecuteReader())
            {
                while (r.Read()) lista.Add(LeerObra(r));
            }
            return lista;
        }

        public static Obra ObtenerObra(int id)
        {
            using (IDbConnection c = Db.Abrir())
            using (IDbCommand cmd = Db.Comando(c, SelObra + "WHERE o.Id = @p0", id))
            using (IDataReader r = cmd.ExecuteReader())
            {
                return r.Read() ? LeerObra(r) : null;
            }
        }

        public static bool ExisteCodigoObra(string codigo, int exceptoId)
        {
            using (IDbConnection c = Db.Abrir())
            {
                return Convert.ToInt32(Db.Escalar(c, "SELECT COUNT(*) FROM Obra WHERE Codigo = @p0 COLLATE NOCASE AND Id <> @p1", codigo, exceptoId)) > 0;
            }
        }

        public static int GuardarObra(Obra o, int usuarioId)
        {
            string ahora = Db.Ahora();
            using (IDbConnection c = Db.Abrir())
            {
                if (o.Id == 0)
                {
                    Db.Ejecutar(c,
                        "INSERT INTO Obra (Codigo, Nombre, Sede, Presupuesto, CostosFijos, FechaInicio, Estado, EncargadoId, CreadoPor, FechaCreacion, ModificadoPor, FechaModificacion, Actividad) " +
                        "VALUES (@p0, @p1, @p2, @p3, @p4, @p5, @p6, @p7, @p8, @p9, @p8, @p9, @p10)",
                        o.Codigo, o.Nombre, o.Sede, o.Presupuesto.Value, o.CostosFijos.Value, Db.Fecha(o.FechaInicio),
                        o.Estado, o.EncargadoId, usuarioId, ahora, o.Actividad);
                    return UltimoId(c);
                }
                Db.Ejecutar(c,
                    "UPDATE Obra SET Codigo = @p0, Nombre = @p1, Sede = @p2, Presupuesto = @p3, CostosFijos = @p4, FechaInicio = @p5, " +
                    "Estado = @p6, EncargadoId = @p7, ModificadoPor = @p8, FechaModificacion = @p9, Actividad = @p10 WHERE Id = @p11",
                    o.Codigo, o.Nombre, o.Sede, o.Presupuesto.Value, o.CostosFijos.Value, Db.Fecha(o.FechaInicio),
                    o.Estado, o.EncargadoId, usuarioId, ahora, o.Actividad, o.Id);
                return o.Id;
            }
        }

        // ---------- Requerimientos ----------

        public static List<Requerimiento> Requerimientos(int obraId, DateTime hoy)
        {
            List<Requerimiento> lista = new List<Requerimiento>();
            using (IDbConnection c = Db.Abrir())
            using (IDbCommand cmd = Db.Comando(c,
                "SELECT q.Perfil, q.Cantidad, " +
                "(SELECT COUNT(*) FROM Asignacion a WHERE a.ObraId = q.ObraId AND a.Perfil = q.Perfil AND (a.FechaFin IS NULL OR a.FechaFin >= @p1)) " +
                "FROM Requerimiento q WHERE q.ObraId = @p0 ORDER BY q.Perfil", obraId, Db.Fecha(hoy)))
            using (IDataReader r = cmd.ExecuteReader())
            {
                while (r.Read())
                {
                    Requerimiento q = new Requerimiento();
                    q.Perfil = S(r, 0); q.Cantidad = I(r, 1); q.Asignados = I(r, 2);
                    lista.Add(q);
                }
            }
            return lista;
        }

        public static void GuardarRequerimiento(int obraId, string perfil, int cantidad, int usuarioId)
        {
            using (IDbConnection c = Db.Abrir())
            {
                Db.Ejecutar(c,
                    "INSERT INTO Requerimiento (ObraId, Perfil, Cantidad, CreadoPor, FechaCreacion, ModificadoPor, FechaModificacion) " +
                    "VALUES (@p0, @p1, @p2, @p3, @p4, @p3, @p4) " +
                    "ON CONFLICT (ObraId, Perfil) DO UPDATE SET Cantidad = excluded.Cantidad, " +
                    "ModificadoPor = excluded.ModificadoPor, FechaModificacion = excluded.FechaModificacion",
                    obraId, perfil, cantidad, usuarioId, Db.Ahora());
            }
        }

        // ---------- Trabajadores ----------

        const string SelTrab = "SELECT Id, Cedula, Nombre, Telefono, Direccion, SalarioBase, FechaIngreso, Activo, SstHabilitado FROM Trabajador ";

        static Trabajador LeerTrabajador(IDataRecord r)
        {
            Trabajador t = new Trabajador();
            t.Id = I(r, 0); t.Cedula = S(r, 1); t.Nombre = S(r, 2); t.Telefono = S(r, 3); t.Direccion = S(r, 4);
            t.SalarioBase = M(r, 5); t.FechaIngreso = F(r, 6); t.Activo = B(r, 7); t.SstHabilitado = B(r, 8);
            return t;
        }

        public static List<Trabajador> ListarTrabajadores(bool soloActivos)
        {
            List<Trabajador> lista = new List<Trabajador>();
            using (IDbConnection c = Db.Abrir())
            using (IDbCommand cmd = Db.Comando(c, SelTrab + "WHERE (@p0 = 0 OR Activo = 1) ORDER BY Nombre", soloActivos ? 1 : 0))
            using (IDataReader r = cmd.ExecuteReader())
            {
                while (r.Read()) lista.Add(LeerTrabajador(r));
            }
            return lista;
        }

        public static Trabajador ObtenerTrabajador(int id)
        {
            using (IDbConnection c = Db.Abrir())
            using (IDbCommand cmd = Db.Comando(c, SelTrab + "WHERE Id = @p0", id))
            using (IDataReader r = cmd.ExecuteReader())
            {
                return r.Read() ? LeerTrabajador(r) : null;
            }
        }

        public static bool ExisteCedula(string cedula, int exceptoId)
        {
            using (IDbConnection c = Db.Abrir())
            {
                return Convert.ToInt32(Db.Escalar(c, "SELECT COUNT(*) FROM Trabajador WHERE Cedula = @p0 AND Id <> @p1", cedula, exceptoId)) > 0;
            }
        }

        public static int GuardarTrabajador(Trabajador t, int usuarioId)
        {
            string ahora = Db.Ahora();
            using (IDbConnection c = Db.Abrir())
            {
                if (t.Id == 0)
                {
                    Db.Ejecutar(c,
                        "INSERT INTO Trabajador (Cedula, Nombre, Telefono, Direccion, SalarioBase, FechaIngreso, Activo, SstHabilitado, CreadoPor, FechaCreacion, ModificadoPor, FechaModificacion) " +
                        "VALUES (@p0, @p1, @p2, @p3, @p4, @p5, @p6, @p7, @p8, @p9, @p8, @p9)",
                        t.Cedula, t.Nombre, t.Telefono, t.Direccion, t.SalarioBase.Value, Db.Fecha(t.FechaIngreso),
                        t.Activo, t.SstHabilitado, usuarioId, ahora);
                    return UltimoId(c);
                }
                Db.Ejecutar(c,
                    "UPDATE Trabajador SET Cedula = @p0, Nombre = @p1, Telefono = @p2, Direccion = @p3, SalarioBase = @p4, FechaIngreso = @p5, " +
                    "Activo = @p6, SstHabilitado = @p7, ModificadoPor = @p8, FechaModificacion = @p9 WHERE Id = @p10",
                    t.Cedula, t.Nombre, t.Telefono, t.Direccion, t.SalarioBase.Value, Db.Fecha(t.FechaIngreso),
                    t.Activo, t.SstHabilitado, usuarioId, ahora, t.Id);
                return t.Id;
            }
        }

        // ---------- Asignaciones ----------

        public static List<Asignacion> AsignacionesVigentes(int obraId, DateTime hoy)
        {
            List<Asignacion> lista = new List<Asignacion>();
            using (IDbConnection c = Db.Abrir())
            using (IDbCommand cmd = Db.Comando(c,
                "SELECT a.Id, a.TrabajadorId, t.Nombre, t.Cedula, a.ObraId, a.Perfil, a.Tarifa, a.FechaInicio, a.FechaFin, t.SstHabilitado " +
                "FROM Asignacion a JOIN Trabajador t ON t.Id = a.TrabajadorId " +
                "WHERE a.ObraId = @p0 AND (a.FechaFin IS NULL OR a.FechaFin >= @p1) ORDER BY a.Perfil, t.Nombre",
                obraId, Db.Fecha(hoy)))
            using (IDataReader r = cmd.ExecuteReader())
            {
                while (r.Read())
                {
                    Asignacion a = new Asignacion();
                    a.Id = I(r, 0); a.TrabajadorId = I(r, 1); a.TrabajadorNombre = S(r, 2); a.Cedula = S(r, 3);
                    a.ObraId = I(r, 4); a.Perfil = S(r, 5); a.Tarifa = M(r, 6);
                    a.FechaInicio = F(r, 7); a.FechaFin = FN(r, 8); a.SstHabilitado = B(r, 9);
                    lista.Add(a);
                }
            }
            return lista;
        }

        /// <summary>Busca una asignación del trabajador que se cruce con el rango [inicio, fin] (fin null = abierto).</summary>
        public static Asignacion BuscarChoque(int trabajadorId, DateTime inicio, DateTime? fin)
        {
            return BuscarChoque(trabajadorId, inicio, fin, 0);
        }

        /// <summary>Igual que la anterior, pero ignorando la asignación excluirId (0 = no excluir ninguna).</summary>
        public static Asignacion BuscarChoque(int trabajadorId, DateTime inicio, DateTime? fin, int excluirId)
        {
            using (IDbConnection c = Db.Abrir())
            using (IDbCommand cmd = Db.Comando(c,
                "SELECT a.Id, a.ObraId, o.Codigo, o.Nombre FROM Asignacion a JOIN Obra o ON o.Id = a.ObraId " +
                "WHERE a.TrabajadorId = @p0 AND a.Id <> @p3 AND (a.FechaFin IS NULL OR a.FechaFin >= @p1) " +
                "AND (@p2 IS NULL OR a.FechaInicio <= @p2) LIMIT 1",
                trabajadorId, Db.Fecha(inicio), fin.HasValue ? Db.Fecha(fin.Value) : null, excluirId))
            using (IDataReader r = cmd.ExecuteReader())
            {
                if (!r.Read()) return null;
                Asignacion a = new Asignacion();
                a.Id = I(r, 0); a.ObraId = I(r, 1); a.ObraNombre = S(r, 2) + " - " + S(r, 3);
                a.TrabajadorId = trabajadorId;
                return a;
            }
        }

        public static int CrearAsignacion(Asignacion a, int usuarioId)
        {
            string ahora = Db.Ahora();
            using (IDbConnection c = Db.Abrir())
            {
                Db.Ejecutar(c,
                    "INSERT INTO Asignacion (TrabajadorId, ObraId, Perfil, Tarifa, FechaInicio, FechaFin, CreadoPor, FechaCreacion, ModificadoPor, FechaModificacion) " +
                    "VALUES (@p0, @p1, @p2, @p3, @p4, @p5, @p6, @p7, @p6, @p7)",
                    a.TrabajadorId, a.ObraId, a.Perfil, a.Tarifa, Db.Fecha(a.FechaInicio),
                    a.FechaFin.HasValue ? Db.Fecha(a.FechaFin.Value) : null, usuarioId, ahora);
                return UltimoId(c);
            }
        }
    }
}
