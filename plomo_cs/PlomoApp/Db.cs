using System;
using System.Collections.Generic;
using System.Data;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace PlomoApp
{
    /// <summary>
    /// Acceso a la base de datos. Solo usa interfaces de System.Data; la conexión concreta
    /// (SQLite) se asigna en Program.cs mediante Db.Fabrica.
    /// </summary>
    public static class Db
    {
        public static Func<IDbConnection> Fabrica;

        public static IDbConnection Abrir()
        {
            IDbConnection c = Fabrica();
            c.Open();
            Ejecutar(c, "PRAGMA foreign_keys = ON;");
            return c;
        }

        // Transacciones: Microsoft.Data.Sqlite exige asignar la transacción a cada comando.
        static readonly Dictionary<IDbConnection, IDbTransaction> transacciones = new Dictionary<IDbConnection, IDbTransaction>();

        public static void IniciarTransaccion(IDbConnection c)
        {
            transacciones[c] = c.BeginTransaction();
        }

        public static void ConfirmarTransaccion(IDbConnection c)
        {
            IDbTransaction t;
            if (transacciones.TryGetValue(c, out t)) { t.Commit(); transacciones.Remove(c); }
        }

        public static void RevertirTransaccion(IDbConnection c)
        {
            IDbTransaction t;
            if (transacciones.TryGetValue(c, out t))
            {
                transacciones.Remove(c);
                try { t.Rollback(); } catch (Exception) { }
            }
        }

        public static IDbCommand Comando(IDbConnection c, string sql, params object[] ps)
        {
            IDbCommand cmd = c.CreateCommand();
            cmd.CommandText = sql;
            IDbTransaction tx;
            if (transacciones.TryGetValue(c, out tx)) cmd.Transaction = tx;
            for (int i = 0; i < ps.Length; i++)
            {
                IDbDataParameter p = cmd.CreateParameter();
                p.ParameterName = "@p" + i;
                object v = ps[i];
                if (v == null) v = DBNull.Value;
                else if (v is decimal) v = Convert.ToDouble((decimal)v);
                else if (v is bool) v = ((bool)v) ? 1 : 0;
                p.Value = v;
                cmd.Parameters.Add(p);
            }
            return cmd;
        }

        public static int Ejecutar(IDbConnection c, string sql, params object[] ps)
        {
            using (IDbCommand cmd = Comando(c, sql, ps)) { return cmd.ExecuteNonQuery(); }
        }

        public static object Escalar(IDbConnection c, string sql, params object[] ps)
        {
            using (IDbCommand cmd = Comando(c, sql, ps)) { return cmd.ExecuteScalar(); }
        }

        public static string Hash(string clave)
        {
            using (SHA256 sha = SHA256.Create())
            {
                return Convert.ToBase64String(sha.ComputeHash(Encoding.UTF8.GetBytes(clave)));
            }
        }

        public static string Ahora()
        {
            return Reloj.Ahora().ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);
        }

        public static string Fecha(DateTime d)
        {
            return d.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        }

        public static DateTime LeerFecha(string s)
        {
            return DateTime.ParseExact(s.Substring(0, 10), "yyyy-MM-dd", CultureInfo.InvariantCulture);
        }

        static readonly string[] Esquema = new string[]
        {
            @"CREATE TABLE IF NOT EXISTS Usuario (
                Id INTEGER PRIMARY KEY AUTOINCREMENT,
                Username TEXT NOT NULL UNIQUE,
                PasswordHash TEXT NOT NULL,
                Nombre TEXT NOT NULL,
                Rol TEXT NOT NULL,
                Activo INTEGER NOT NULL DEFAULT 1)",

            @"CREATE TABLE IF NOT EXISTS Obra (
                Id INTEGER PRIMARY KEY AUTOINCREMENT,
                Codigo TEXT NOT NULL UNIQUE,
                Nombre TEXT NOT NULL,
                Sede TEXT NOT NULL,
                Presupuesto REAL NOT NULL CHECK (Presupuesto > 0),
                CostosFijos REAL NOT NULL CHECK (CostosFijos >= 0),
                FechaInicio TEXT NOT NULL,
                Estado TEXT NOT NULL DEFAULT 'ACTIVA',
                EncargadoId INTEGER NOT NULL REFERENCES Usuario(Id),
                Actividad TEXT NOT NULL DEFAULT 'MAMPOSTERIA',
                CreadoPor INTEGER, FechaCreacion TEXT,
                ModificadoPor INTEGER, FechaModificacion TEXT)",

            @"CREATE TABLE IF NOT EXISTS Requerimiento (
                Id INTEGER PRIMARY KEY AUTOINCREMENT,
                ObraId INTEGER NOT NULL REFERENCES Obra(Id),
                Perfil TEXT NOT NULL,
                Cantidad INTEGER NOT NULL CHECK (Cantidad >= 0),
                CreadoPor INTEGER, FechaCreacion TEXT,
                ModificadoPor INTEGER, FechaModificacion TEXT,
                UNIQUE (ObraId, Perfil))",

            @"CREATE TABLE IF NOT EXISTS Trabajador (
                Id INTEGER PRIMARY KEY AUTOINCREMENT,
                Cedula TEXT NOT NULL UNIQUE,
                Nombre TEXT NOT NULL,
                Telefono TEXT,
                Direccion TEXT,
                SalarioBase REAL NOT NULL CHECK (SalarioBase > 0),
                FechaIngreso TEXT NOT NULL,
                Activo INTEGER NOT NULL DEFAULT 1,
                SstHabilitado INTEGER NOT NULL DEFAULT 0,
                CreadoPor INTEGER, FechaCreacion TEXT,
                ModificadoPor INTEGER, FechaModificacion TEXT)",

            @"CREATE TABLE IF NOT EXISTS Asignacion (
                Id INTEGER PRIMARY KEY AUTOINCREMENT,
                TrabajadorId INTEGER NOT NULL REFERENCES Trabajador(Id),
                ObraId INTEGER NOT NULL REFERENCES Obra(Id),
                Perfil TEXT NOT NULL,
                Tarifa REAL NOT NULL,
                FechaInicio TEXT NOT NULL,
                FechaFin TEXT,
                CreadoPor INTEGER, FechaCreacion TEXT,
                ModificadoPor INTEGER, FechaModificacion TEXT)",

            @"CREATE TABLE IF NOT EXISTS Traslado (
                Id INTEGER PRIMARY KEY AUTOINCREMENT,
                TrabajadorId INTEGER NOT NULL REFERENCES Trabajador(Id),
                ObraOrigenId INTEGER NOT NULL REFERENCES Obra(Id),
                ObraDestinoId INTEGER NOT NULL REFERENCES Obra(Id),
                FechaTraslado TEXT NOT NULL,
                Motivo TEXT,
                Estado TEXT NOT NULL DEFAULT 'PENDIENTE',
                DecididoPor INTEGER, FechaDecision TEXT, MotivoDecision TEXT,
                CreadoPor INTEGER, FechaCreacion TEXT,
                ModificadoPor INTEGER, FechaModificacion TEXT)",

            @"CREATE TABLE IF NOT EXISTS RegistroHoras (
                Id INTEGER PRIMARY KEY AUTOINCREMENT,
                TrabajadorId INTEGER NOT NULL REFERENCES Trabajador(Id),
                ObraId INTEGER NOT NULL REFERENCES Obra(Id),
                Fecha TEXT NOT NULL,
                Asistio INTEGER NOT NULL,
                HorasOrdinarias REAL NOT NULL CHECK (HorasOrdinarias >= 0),
                HorasExtras REAL NOT NULL CHECK (HorasExtras >= 0),
                CostoDia REAL NOT NULL,
                PeriodoInicio TEXT NOT NULL,
                CreadoPor INTEGER, FechaCreacion TEXT,
                ModificadoPor INTEGER, FechaModificacion TEXT,
                UNIQUE (TrabajadorId, Fecha))",

            @"CREATE TABLE IF NOT EXISTS Incapacidad (
                Id INTEGER PRIMARY KEY AUTOINCREMENT,
                TrabajadorId INTEGER NOT NULL REFERENCES Trabajador(Id),
                ObraId INTEGER NOT NULL REFERENCES Obra(Id),
                Tipo TEXT NOT NULL,
                FechaInicio TEXT NOT NULL,
                FechaFin TEXT NOT NULL,
                Soporte TEXT NOT NULL,
                ValorDia REAL NOT NULL,
                CreadoPor INTEGER, FechaCreacion TEXT,
                ModificadoPor INTEGER, FechaModificacion TEXT)",

            @"CREATE TABLE IF NOT EXISTS Movimiento (
                Id INTEGER PRIMARY KEY AUTOINCREMENT,
                ObraId INTEGER NOT NULL REFERENCES Obra(Id),
                Tipo TEXT NOT NULL,
                Concepto TEXT,
                Valor REAL NOT NULL CHECK (Valor > 0),
                Fecha TEXT NOT NULL,
                PeriodoInicio TEXT NOT NULL,
                CreadoPor INTEGER, FechaCreacion TEXT,
                ModificadoPor INTEGER, FechaModificacion TEXT)",

            @"CREATE TABLE IF NOT EXISTS RequerimientoSst (
                Id INTEGER PRIMARY KEY AUTOINCREMENT,
                ObraId INTEGER NOT NULL REFERENCES Obra(Id),
                Tipo TEXT NOT NULL,
                Descripcion TEXT NOT NULL,
                CreadoPor INTEGER, FechaCreacion TEXT,
                ModificadoPor INTEGER, FechaModificacion TEXT)",

            @"CREATE TABLE IF NOT EXISTS BloqueoSst (
                Id INTEGER PRIMARY KEY AUTOINCREMENT,
                TrabajadorId INTEGER NOT NULL REFERENCES Trabajador(Id),
                ObraId INTEGER NOT NULL REFERENCES Obra(Id),
                Tipo TEXT NOT NULL,
                Resuelto INTEGER NOT NULL DEFAULT 0,
                CreadoPor INTEGER, FechaCreacion TEXT,
                ModificadoPor INTEGER, FechaModificacion TEXT)",

            @"CREATE TABLE IF NOT EXISTS PeriodoCerrado (
                PeriodoInicio TEXT PRIMARY KEY,
                PeriodoFin TEXT NOT NULL,
                CerradoPor INTEGER,
                FechaCierre TEXT)",

            // HU07 y HU10: liquidación unificada de nómina por periodo quincenal.
            @"CREATE TABLE IF NOT EXISTS Liquidacion (
                Id INTEGER PRIMARY KEY AUTOINCREMENT,
                PeriodoInicio TEXT NOT NULL UNIQUE,
                PeriodoFin TEXT NOT NULL,
                Estado TEXT NOT NULL,
                TotalDevengado REAL NOT NULL,
                TotalDeducciones REAL NOT NULL,
                TotalNeto REAL NOT NULL,
                GeneradaPor INTEGER, FechaGeneracion TEXT,
                DecididaPor INTEGER, FechaDecision TEXT,
                MotivoAjuste TEXT)",

            @"CREATE TABLE IF NOT EXISTS LiquidacionTrabajador (
                Id INTEGER PRIMARY KEY AUTOINCREMENT,
                LiquidacionId INTEGER NOT NULL REFERENCES Liquidacion(Id),
                TrabajadorId INTEGER NOT NULL REFERENCES Trabajador(Id),
                Devengado REAL NOT NULL,
                Salud REAL NOT NULL,
                Pension REAL NOT NULL,
                Neto REAL NOT NULL,
                UNIQUE (LiquidacionId, TrabajadorId))",

            @"CREATE TABLE IF NOT EXISTS LiquidacionDetalle (
                Id INTEGER PRIMARY KEY AUTOINCREMENT,
                LiquidacionId INTEGER NOT NULL REFERENCES Liquidacion(Id),
                TrabajadorId INTEGER NOT NULL REFERENCES Trabajador(Id),
                ObraId INTEGER NOT NULL REFERENCES Obra(Id),
                Dias INTEGER NOT NULL,
                Horas REAL NOT NULL,
                CostoHoras REAL NOT NULL,
                CostoIncapacidad REAL NOT NULL)",

            // Auditoría general (liquidaciones, autorizaciones, importaciones).
            @"CREATE TABLE IF NOT EXISTS Auditoria (
                Id INTEGER PRIMARY KEY AUTOINCREMENT,
                Entidad TEXT NOT NULL,
                EntidadId INTEGER NOT NULL DEFAULT 0,
                Accion TEXT NOT NULL,
                Detalle TEXT,
                UsuarioId INTEGER,
                Fecha TEXT NOT NULL)"
        };

        /// <summary>Crea las tablas y, si la base está vacía, carga datos de ejemplo.</summary>
        public static void Inicializar()
        {
            using (IDbConnection c = Abrir())
            {
                foreach (string sql in Esquema) Ejecutar(c, sql);
                // Bases creadas con versiones anteriores: agrega la actividad de la obra.
                AsegurarColumna(c, "Obra", "Actividad", "TEXT NOT NULL DEFAULT 'MAMPOSTERIA'");

                long usuarios = Convert.ToInt64(Escalar(c, "SELECT COUNT(*) FROM Usuario"));
                string h = Hash("demo12345"); // solo para desarrollo
                string ahora = Ahora();

                if (usuarios == 0) CargarEjemplo(c, h, ahora);

                // Bases creadas con versiones anteriores: asegura el usuario del profesional SST.
                Ejecutar(c, "INSERT OR IGNORE INTO Usuario (Username, PasswordHash, Nombre, Rol) VALUES (@p0, @p1, @p2, @p3)",
                    "sst", h, "Sofía Seguridad", Roles.SST);
            }
        }

        static void AsegurarColumna(IDbConnection c, string tabla, string columna, string definicion)
        {
            bool existe = false;
            using (IDbCommand cmd = Comando(c, "PRAGMA table_info(" + tabla + ")"))
            using (IDataReader r = cmd.ExecuteReader())
            {
                while (r.Read())
                {
                    if (string.Equals(Convert.ToString(r.GetValue(1)), columna, StringComparison.OrdinalIgnoreCase)) existe = true;
                }
            }
            if (!existe) Ejecutar(c, "ALTER TABLE " + tabla + " ADD COLUMN " + columna + " " + definicion);
        }

        static void CargarEjemplo(IDbConnection c, string h, string ahora)
        {
            {
                string insU = "INSERT INTO Usuario (Username, PasswordHash, Nombre, Rol) VALUES (@p0, @p1, @p2, @p3)";
                Ejecutar(c, insU, "ceo", h, "Carlos Plomo", Roles.CEO);
                Ejecutar(c, insU, "contador", h, "Marta Contadora", Roles.Contador);
                Ejecutar(c, insU, "encargado1", h, "Pedro Encargado", Roles.Encargado);
                Ejecutar(c, insU, "encargado2", h, "Luis Encargado", Roles.Encargado);

                string insT = "INSERT INTO Trabajador (Cedula, Nombre, SalarioBase, FechaIngreso, Activo, SstHabilitado, CreadoPor, FechaCreacion, ModificadoPor, FechaModificacion) VALUES (@p0, @p1, @p2, @p3, 1, @p4, 1, @p5, 1, @p5)";
                Ejecutar(c, insT, "2001", "Juan Mampostero", 1750905m, "2024-01-15", true, ahora);
                Ejecutar(c, insT, "2002", "Andrés Mampostero", 1750905m, "2024-03-01", false, ahora);
                Ejecutar(c, insT, "3001", "Sara Ayudante", 1423500m, "2025-02-10", true, ahora);
                Ejecutar(c, insT, "3002", "Tomás Ayudante", 1423500m, "2025-06-20", true, ahora);

                Ejecutar(c, "INSERT INTO Obra (Codigo, Nombre, Sede, Presupuesto, CostosFijos, FechaInicio, Estado, EncargadoId, CreadoPor, FechaCreacion, ModificadoPor, FechaModificacion) VALUES ('OB-001', 'Edificio Laureles', 'Carrera 70 # 44 - 20', 850000000, 12000000, '2026-08-01', 'ACTIVA', 3, 1, @p0, 1, @p0)", ahora);
                Ejecutar(c, "INSERT INTO Requerimiento (ObraId, Perfil, Cantidad, CreadoPor, FechaCreacion, ModificadoPor, FechaModificacion) VALUES (1, 'MAMPOSTERO', 3, 3, @p0, 3, @p0)", ahora);

                Ejecutar(c, "INSERT INTO Obra (Codigo, Nombre, Sede, Presupuesto, CostosFijos, FechaInicio, Estado, EncargadoId, CreadoPor, FechaCreacion, ModificadoPor, FechaModificacion) VALUES ('OB-002', 'Casa Envigado', 'Calle 37 Sur # 43 A - 15', 320000000, 6500000, '2026-09-15', 'ACTIVA', 4, 1, @p0, 1, @p0)", ahora);
                Ejecutar(c, "UPDATE Obra SET Actividad = 'REVOQUE' WHERE Codigo = 'OB-002'");
            }
        }
    }
}
