using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace PlomoApp
{
    /// <summary>Conversión de los valores de texto de un archivo importado.</summary>
    public static class ConversionImportacion
    {
        static readonly string[] FormatosFecha = new string[]
        {
            "dd/MM/yyyy", "d/M/yyyy", "yyyy-MM-dd", "dd-MM-yyyy", "d-M-yyyy", "yyyy/MM/dd", "dd/MM/yy", "d/M/yy",
            "yyyy-MM-dd HH:mm:ss", "dd/MM/yyyy HH:mm:ss", "dd/MM/yyyy H:mm:ss", "yyyy-MM-dd'T'HH:mm:ss"
        };

        /// <summary>Nombre de columna sin tildes, mayúsculas, espacios ni signos: "Fecha de Ingreso" y "fecha_ingreso" quedan distintos de "fechaingreso" solo por la palabra "de".</summary>
        public static string Normalizar(string s)
        {
            if (s == null) return "";
            string d = s.Trim().ToLowerInvariant().Normalize(NormalizationForm.FormD);
            StringBuilder sb = new StringBuilder();
            foreach (char ch in d)
            {
                if (CharUnicodeInfo.GetUnicodeCategory(ch) == UnicodeCategory.NonSpacingMark) continue;
                if (char.IsLetterOrDigit(ch)) sb.Append(ch);
            }
            return sb.ToString();
        }

        /// <summary>
        /// Lee un monto: "1500000", "1.500.000", "1,500,000.50", "$ 1.750.905,50". Con un solo separador y tres cifras después
        /// se toma como separador de miles ("1.500" = 1500); con otra cantidad de cifras, como decimal ("1,5" = 1,5).
        /// Devuelve null si no es un número.
        /// </summary>
        public static decimal? LeerNumero(string texto)
        {
            if (texto == null) return null;
            string s = texto.Trim().Replace("$", "").Replace(" ", "").Replace("\u00A0", "");
            if (s.Length == 0) return null;

            bool negativo = false;
            if (s.StartsWith("-")) { negativo = true; s = s.Substring(1); }
            if (s.Length == 0) return null;
            foreach (char ch in s)
            {
                if (!(ch >= '0' && ch <= '9') && ch != '.' && ch != ',') return null;
            }

            int ultimoPunto = s.LastIndexOf('.');
            int ultimaComa = s.LastIndexOf(',');
            char decimalSep = '\0';
            if (ultimoPunto >= 0 && ultimaComa >= 0)
            {
                decimalSep = ultimoPunto > ultimaComa ? '.' : ',';
            }
            else if (ultimoPunto >= 0 || ultimaComa >= 0)
            {
                char sep = ultimoPunto >= 0 ? '.' : ',';
                int cuantos = 0;
                foreach (char ch in s) if (ch == sep) cuantos++;
                int digitosDespues = s.Length - s.LastIndexOf(sep) - 1;
                if (cuantos == 1 && digitosDespues != 3) decimalSep = sep;
            }

            StringBuilder sb = new StringBuilder();
            foreach (char ch in s)
            {
                if (ch >= '0' && ch <= '9') sb.Append(ch);
                else if (ch == decimalSep) sb.Append('.');
            }
            decimal valor;
            if (!decimal.TryParse(sb.ToString(), NumberStyles.Number, CultureInfo.InvariantCulture, out valor)) return null;
            return negativo ? -valor : valor;
        }

        /// <summary>Lee una fecha en los formatos habituales (dd/MM/yyyy, yyyy-MM-dd...) o como número de serie de Excel.</summary>
        public static DateTime? LeerFecha(string texto)
        {
            if (texto == null) return null;
            string s = texto.Trim();
            if (s.Length == 0) return null;
            DateTime d;
            if (DateTime.TryParseExact(s, FormatosFecha, CultureInfo.InvariantCulture, DateTimeStyles.None, out d)) return d.Date;
            double serie;
            if (double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out serie) && serie >= 20000 && serie <= 80000)
                return DateTime.FromOADate(Math.Floor(serie)).Date;
            return null;
        }
    }

    /// <summary>HU12: importación de bases de datos externas desde archivos tabulares.</summary>
    public static partial class Servicio
    {
        class ColumnaImportacion
        {
            public string Clave;
            public string Nombre;
            public bool Obligatoria;
            public string[] Alias;
            public int Indice = -1;
        }

        static ColumnaImportacion Col(string clave, string nombre, bool obligatoria, params string[] alias)
        {
            ColumnaImportacion c = new ColumnaImportacion();
            c.Clave = clave; c.Nombre = nombre; c.Obligatoria = obligatoria;
            List<string> normalizados = new List<string>();
            normalizados.Add(ConversionImportacion.Normalizar(nombre));
            foreach (string a in alias) normalizados.Add(ConversionImportacion.Normalizar(a));
            c.Alias = normalizados.ToArray();
            return c;
        }

        static ColumnaImportacion[] ColumnasDe(string tipo)
        {
            if (tipo == TiposImportacion.Trabajadores)
            {
                return new ColumnaImportacion[]
                {
                    Col("cedula", "Cédula", true, "documento", "identificacion", "cc", "numerodocumento"),
                    Col("nombre", "Nombre", true, "nombres", "nombrecompleto", "trabajador"),
                    Col("salario", "Salario base", true, "salario", "tarifa", "sueldo", "salariomensual"),
                    Col("telefono", "Teléfono", false, "celular", "tel"),
                    Col("direccion", "Dirección", false, "domicilio"),
                    Col("ingreso", "Fecha de ingreso", false, "fechaingreso", "ingreso", "fechaingresoempresa")
                };
            }
            if (tipo == TiposImportacion.Obras)
            {
                return new ColumnaImportacion[]
                {
                    Col("codigo", "Código", true, "codigoobra", "codobra"),
                    Col("nombre", "Nombre", true, "proyecto", "nombreobra", "nombredelproyecto"),
                    Col("sede", "Sede", true, "direccion", "ubicacion"),
                    Col("presupuesto", "Presupuesto", true, "presupuestodelcontrato", "valorcontrato"),
                    Col("costos", "Costos fijos", true, "costosfijosbase"),
                    Col("encargado", "Encargado", true, "responsable", "encargadoresponsable", "usuarioencargado"),
                    Col("inicio", "Fecha de inicio", false, "fechainicio", "inicio"),
                    Col("actividad", "Actividad", false, "tipoactividad", "tipodetrabajo")
                };
            }
            return new ColumnaImportacion[]
            {
                Col("obra", "Obra", true, "codigoobra", "codigo", "codobra"),
                Col("tipo", "Tipo", true, "tipomovimiento"),
                Col("concepto", "Concepto", false, "descripcion", "detalle"),
                Col("valor", "Valor", true, "monto", "importe"),
                Col("fecha", "Fecha", true, "fechamovimiento")
            };
        }

        /// <summary>Texto con las columnas que acepta cada tipo de importación (las obligatorias llevan *).</summary>
        public static string DescripcionColumnas(string tipo)
        {
            List<string> partes = new List<string>();
            foreach (ColumnaImportacion c in ColumnasDe(tipo)) partes.Add(c.Nombre + (c.Obligatoria ? " *" : ""));
            string extra = tipo == TiposImportacion.Movimientos ? "  (Tipo: Ingreso o Costo fijo; el costo fijo exige Concepto)" : "";
            return "Columnas: " + string.Join(", ", partes.ToArray()) + extra;
        }

        static string Valor(FilaCruda f, int indice)
        {
            if (indice < 0 || indice >= f.Celdas.Length) return "";
            string v = f.Celdas[indice];
            return v == null ? "" : v.Trim();
        }

        static string Contenido(FilaCruda f)
        {
            string[] t = new string[f.Celdas.Length];
            for (int i = 0; i < t.Length; i++) t[i] = f.Celdas[i] == null ? "" : f.Celdas[i].Trim();
            return string.Join(" | ", t);
        }

        static bool TodoDigitos(string s)
        {
            if (s.Length == 0) return false;
            foreach (char ch in s) if (ch < '0' || ch > '9') return false;
            return true;
        }

        /// <summary>Cédulas escritas como "1.001.234.567" se guardan solo con dígitos, igual que las ya registradas.</summary>
        static string LimpiarCedula(string cedula)
        {
            string sinSeparadores = cedula.Replace(".", "").Replace(",", "").Replace(" ", "");
            return TodoDigitos(sinSeparadores) ? sinSeparadores : cedula;
        }

        static void RechazarArchivo(Usuario u, AnalisisImportacion a, string motivo)
        {
            a.Error = motivo;
            try
            {
                Repo.Auditar("IMPORTACION", 0, "RECHAZADA", "Tipo " + a.Tipo + "; archivo " + a.Archivo + "; motivo: " + motivo, u.Id);
            }
            catch (Exception)
            {
                // la auditoría no debe impedir informar el error al usuario
            }
        }

        static string ErrorPermisoImportacion(Usuario u, string tipo)
        {
            if (u == null || (u.Rol != Roles.CEO && u.Rol != Roles.Contador))
                return "Solo el CEO / Contratista y el contador pueden importar archivos.";
            if (tipo != TiposImportacion.Trabajadores && tipo != TiposImportacion.Movimientos && tipo != TiposImportacion.Obras)
                return "Seleccione qué desea importar.";
            if (tipo == TiposImportacion.Movimientos && u.Rol != Roles.Contador)
                return "Los ingresos y los costos fijos solo los registra el contador; el CEO / Contratista puede importar trabajadores.";
            if (tipo == TiposImportacion.Obras && u.Rol != Roles.CEO)
                return "Las obras solo las registra el CEO / Contratista.";
            return null;
        }

        // ---------- Análisis (no modifica la base de datos) ----------

        /// <summary>
        /// Lee y valida el archivo sin guardar nada. Rechaza todo el archivo si falla el permiso, la extensión, está vacío o faltan
        /// columnas obligatorias. Si no, clasifica cada fila en válida, inválida o duplicada (con su número de fila y el motivo).
        /// </summary>
        public static AnalisisImportacion AnalizarImportacion(Usuario u, string ruta, string tipo)
        {
            AnalisisImportacion a = new AnalisisImportacion();
            a.Tipo = tipo;
            a.Archivo = string.IsNullOrEmpty(ruta) ? "" : Path.GetFileName(ruta);

            string errPermiso = ErrorPermisoImportacion(u, tipo);
            if (errPermiso != null) { a.Error = errPermiso; return a; }
            if (string.IsNullOrWhiteSpace(ruta)) { RechazarArchivo(u, a, "Seleccione el archivo que desea importar."); return a; }

            string ext = Path.GetExtension(ruta).ToLowerInvariant();
            if (Array.IndexOf(LectorTabular.Extensiones, ext) < 0)
            {
                RechazarArchivo(u, a, "Formato no permitido (" + (ext.Length == 0 ? "sin extensión" : ext) + "). Use .csv, .tsv, .xlsx, .xls o .ods.");
                return a;
            }
            if (!File.Exists(ruta)) { RechazarArchivo(u, a, "El archivo no existe o no se puede abrir."); return a; }
            if (new FileInfo(ruta).Length == 0) { RechazarArchivo(u, a, "El archivo está vacío."); return a; }

            List<FilaCruda> filas;
            try
            {
                filas = LectorTabular.Leer(ruta);
            }
            catch (Exception ex)
            {
                RechazarArchivo(u, a, "No se pudo leer el archivo (¿está dañado o abierto en otro programa?): " + ex.Message);
                return a;
            }
            if (filas.Count == 0) { RechazarArchivo(u, a, "El archivo está vacío: no tiene encabezados ni datos."); return a; }

            // Encabezados: la primera fila con contenido.
            FilaCruda encabezado = filas[0];
            ColumnaImportacion[] columnas = ColumnasDe(tipo);
            foreach (ColumnaImportacion c in columnas)
            {
                for (int j = 0; j < encabezado.Celdas.Length && c.Indice < 0; j++)
                {
                    if (Array.IndexOf(c.Alias, ConversionImportacion.Normalizar(encabezado.Celdas[j])) >= 0) c.Indice = j;
                }
            }
            List<string> faltantes = new List<string>();
            foreach (ColumnaImportacion c in columnas) if (c.Obligatoria && c.Indice < 0) faltantes.Add(c.Nombre);
            if (faltantes.Count > 0)
            {
                RechazarArchivo(u, a, "Faltan columnas obligatorias: " + string.Join(", ", faltantes.ToArray()) +
                                      ". Revise los encabezados de la primera fila. " + DescripcionColumnas(tipo));
                return a;
            }
            if (filas.Count == 1) { RechazarArchivo(u, a, "El archivo solo tiene encabezados; no hay filas de datos."); return a; }

            if (tipo == TiposImportacion.Trabajadores) AnalizarTrabajadores(a, filas, columnas);
            else if (tipo == TiposImportacion.Obras) AnalizarObras(a, filas, columnas);
            else AnalizarMovimientos(a, filas, columnas);
            return a;
        }

        static int Idx(ColumnaImportacion[] columnas, string clave)
        {
            foreach (ColumnaImportacion c in columnas) if (c.Clave == clave) return c.Indice;
            return -1;
        }

        static void AnalizarTrabajadores(AnalisisImportacion a, List<FilaCruda> filas, ColumnaImportacion[] columnas)
        {
            int iCedula = Idx(columnas, "cedula"), iNombre = Idx(columnas, "nombre"), iSalario = Idx(columnas, "salario");
            int iTelefono = Idx(columnas, "telefono"), iDireccion = Idx(columnas, "direccion"), iIngreso = Idx(columnas, "ingreso");

            Dictionary<string, int> enArchivo = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            HashSet<string> existentes = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (Trabajador t in Repo.ListarTrabajadores(false)) existentes.Add(t.Cedula);

            for (int k = 1; k < filas.Count; k++)
            {
                FilaCruda fila = filas[k];
                a.TotalFilas++;
                FilaImportada fi = new FilaImportada();
                fi.Numero = fila.Numero;
                fi.Contenido = Contenido(fila);

                string cedula = LimpiarCedula(Valor(fila, iCedula));
                string nombre = Valor(fila, iNombre);
                string salarioTxt = Valor(fila, iSalario);
                string telefono = Valor(fila, iTelefono);
                string direccion = Valor(fila, iDireccion);
                string ingresoTxt = Valor(fila, iIngreso);

                List<string> errores = new List<string>();
                if (cedula.Length == 0) errores.Add("la cédula está vacía");
                else if (cedula.Length > 15) errores.Add("la cédula supera 15 caracteres");
                if (nombre.Length == 0) errores.Add("el nombre está vacío");
                else if (nombre.Length > 100) errores.Add("el nombre supera 100 caracteres");

                decimal? salario = ConversionImportacion.LeerNumero(salarioTxt);
                if (salarioTxt.Length == 0) errores.Add("el salario base está vacío");
                else if (!salario.HasValue) errores.Add("el salario base no es un número (" + salarioTxt + ")");
                else if (salario.Value <= 0m) errores.Add("el salario base debe ser mayor que cero");

                DateTime ingreso = Reloj.Hoy();
                if (ingresoTxt.Length > 0)
                {
                    DateTime? f = ConversionImportacion.LeerFecha(ingresoTxt);
                    if (!f.HasValue) errores.Add("la fecha de ingreso no es válida (" + ingresoTxt + ")");
                    else if (f.Value > Reloj.Hoy()) errores.Add("la fecha de ingreso es futura");
                    else ingreso = f.Value;
                }
                if (telefono.Length > 15) errores.Add("el teléfono supera 15 caracteres");
                string errDir = Direccion.Validar(direccion, false, "dirección");
                if (errDir != null) errores.Add(errDir);

                if (errores.Count > 0)
                {
                    fi.Motivo = string.Join("; ", errores.ToArray());
                    a.Invalidas.Add(fi);
                    continue;
                }

                int primera;
                if (enArchivo.TryGetValue(cedula, out primera))
                {
                    fi.Motivo = "la cédula " + cedula + " está repetida en el archivo (primera aparición en la fila " + primera + ")";
                    a.Duplicadas.Add(fi);
                    continue;
                }
                enArchivo[cedula] = fila.Numero;
                if (existentes.Contains(cedula))
                {
                    fi.Motivo = "ya existe un trabajador con la cédula " + cedula;
                    a.Duplicadas.Add(fi);
                    continue;
                }

                Trabajador nuevo = new Trabajador();
                nuevo.Cedula = cedula; nuevo.Nombre = nombre; nuevo.Telefono = telefono; nuevo.Direccion = direccion;
                nuevo.SalarioBase = salario; nuevo.FechaIngreso = ingreso; nuevo.Activo = true;
                nuevo.SstHabilitado = false;   // SST debe habilitarlo antes de asignarlo a una obra
                fi.Trabajador = nuevo;
                a.Validas.Add(fi);
            }
        }

        static void AnalizarObras(AnalisisImportacion a, List<FilaCruda> filas, ColumnaImportacion[] columnas)
        {
            int iCodigo = Idx(columnas, "codigo"), iNombre = Idx(columnas, "nombre"), iSede = Idx(columnas, "sede");
            int iPres = Idx(columnas, "presupuesto"), iCostos = Idx(columnas, "costos"), iEnc = Idx(columnas, "encargado");
            int iInicio = Idx(columnas, "inicio"), iAct = Idx(columnas, "actividad");

            List<Usuario> encargados = Repo.Encargados();
            Dictionary<string, int> enArchivo = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

            for (int k = 1; k < filas.Count; k++)
            {
                FilaCruda fila = filas[k];
                a.TotalFilas++;
                FilaImportada fi = new FilaImportada();
                fi.Numero = fila.Numero;
                fi.Contenido = Contenido(fila);

                string codigo = Valor(fila, iCodigo), nombre = Valor(fila, iNombre), sede = Valor(fila, iSede);
                string presTxt = Valor(fila, iPres), costosTxt = Valor(fila, iCostos), encTxt = Valor(fila, iEnc);
                string inicioTxt = Valor(fila, iInicio), actTxt = Valor(fila, iAct);

                List<string> errores = new List<string>();
                if (codigo.Length == 0) errores.Add("el código está vacío");
                else if (codigo.Length > 10) errores.Add("el código supera 10 caracteres");
                if (nombre.Length == 0) errores.Add("el nombre está vacío");
                else if (nombre.Length > 100) errores.Add("el nombre supera 100 caracteres");
                string errSede = Direccion.Validar(sede, true, "sede (dirección)");
                if (errSede != null) errores.Add(errSede);

                decimal? presupuesto = ConversionImportacion.LeerNumero(presTxt);
                if (presTxt.Length == 0) errores.Add("el presupuesto está vacío");
                else if (!presupuesto.HasValue) errores.Add("el presupuesto no es un número (" + presTxt + ")");
                else if (presupuesto.Value <= 0m) errores.Add("el presupuesto debe ser mayor que cero");

                decimal? costos = ConversionImportacion.LeerNumero(costosTxt);
                if (costosTxt.Length == 0) errores.Add("los costos fijos están vacíos");
                else if (!costos.HasValue) errores.Add("los costos fijos no son un número (" + costosTxt + ")");
                else if (costos.Value < 0m) errores.Add("los costos fijos no pueden ser negativos");

                Usuario encargado = null;
                if (encTxt.Length == 0) errores.Add("falta el encargado responsable");
                else
                {
                    foreach (Usuario e in encargados)
                        if (string.Equals(e.Username, encTxt, StringComparison.OrdinalIgnoreCase) || string.Equals(e.Nombre, encTxt, StringComparison.OrdinalIgnoreCase)) encargado = e;
                    if (encargado == null) errores.Add("el encargado \"" + encTxt + "\" no existe (use su usuario o su nombre)");
                }

                DateTime inicio = Reloj.Hoy();
                if (inicioTxt.Length > 0)
                {
                    DateTime? f = ConversionImportacion.LeerFecha(inicioTxt);
                    if (!f.HasValue) errores.Add("la fecha de inicio no es válida (" + inicioTxt + ")");
                    else inicio = f.Value;
                }

                string actividad = TiposActividad.Mamposteria;
                if (actTxt.Length > 0)
                {
                    string encontrada = null;
                    string n = ConversionImportacion.Normalizar(actTxt);
                    foreach (string t in TiposActividad.Todos)
                        if (n == ConversionImportacion.Normalizar(t) || n == ConversionImportacion.Normalizar(TiposActividad.Nombre(t))) encontrada = t;
                    if (encontrada == null) errores.Add("la actividad \"" + actTxt + "\" no es válida (mampostería, estructura, revoque u otra)");
                    else actividad = encontrada;
                }

                if (errores.Count > 0)
                {
                    fi.Motivo = string.Join("; ", errores.ToArray());
                    a.Invalidas.Add(fi);
                    continue;
                }

                int primera;
                if (enArchivo.TryGetValue(codigo, out primera))
                {
                    fi.Motivo = "el código " + codigo + " está repetido en el archivo (primera aparición en la fila " + primera + ")";
                    a.Duplicadas.Add(fi);
                    continue;
                }
                enArchivo[codigo] = fila.Numero;
                if (Repo.ExisteCodigoObra(codigo, 0))
                {
                    fi.Motivo = "ya existe una obra con el código " + codigo;
                    a.Duplicadas.Add(fi);
                    continue;
                }

                Obra o = new Obra();
                o.Codigo = codigo; o.Nombre = nombre; o.Sede = sede; o.Presupuesto = presupuesto; o.CostosFijos = costos;
                o.FechaInicio = inicio; o.Estado = EstadosObra.Activa; o.EncargadoId = encargado.Id; o.Actividad = actividad;
                fi.Obra = o;
                a.Validas.Add(fi);
            }
        }

        static string TipoMovimientoDe(string texto)
        {
            string n = ConversionImportacion.Normalizar(texto);
            if (n == "ingreso" || n == "ingresos") return TiposMovimiento.Ingreso;
            if (n == "fijo" || n == "costofijo" || n == "costosfijos" || n == "gastofijo") return TiposMovimiento.Fijo;
            return null;
        }

        static void AnalizarMovimientos(AnalisisImportacion a, List<FilaCruda> filas, ColumnaImportacion[] columnas)
        {
            int iObra = Idx(columnas, "obra"), iTipo = Idx(columnas, "tipo"), iConcepto = Idx(columnas, "concepto");
            int iValor = Idx(columnas, "valor"), iFecha = Idx(columnas, "fecha");

            Dictionary<string, Obra> obras = new Dictionary<string, Obra>(StringComparer.OrdinalIgnoreCase);
            foreach (Obra o in Repo.ListarObras(0)) obras[o.Codigo] = o;
            Dictionary<DateTime, bool> cerrados = new Dictionary<DateTime, bool>();
            Dictionary<string, int> enArchivo = new Dictionary<string, int>();

            for (int k = 1; k < filas.Count; k++)
            {
                FilaCruda fila = filas[k];
                a.TotalFilas++;
                FilaImportada fi = new FilaImportada();
                fi.Numero = fila.Numero;
                fi.Contenido = Contenido(fila);

                string obraTxt = Valor(fila, iObra);
                string tipoTxt = Valor(fila, iTipo);
                string concepto = Valor(fila, iConcepto);
                string valorTxt = Valor(fila, iValor);
                string fechaTxt = Valor(fila, iFecha);

                List<string> errores = new List<string>();
                Obra obra = null;
                if (obraTxt.Length == 0) errores.Add("falta el código de la obra");
                else if (!obras.TryGetValue(obraTxt, out obra)) errores.Add("la obra \"" + obraTxt + "\" no existe");
                else if (obra.Estado != EstadosObra.Activa) errores.Add("la obra " + obra.Codigo + " no está activa");

                string tipoMov = null;
                if (tipoTxt.Length == 0) errores.Add("falta el tipo");
                else
                {
                    tipoMov = TipoMovimientoDe(tipoTxt);
                    if (tipoMov == null)
                    {
                        string n = ConversionImportacion.Normalizar(tipoTxt);
                        if (n == "seguridad" || n == "sst" || n == "costoseguridad")
                            errores.Add("los costos de seguridad los registra el profesional de SST");
                        else
                            errores.Add("el tipo \"" + tipoTxt + "\" no es válido (use Ingreso o Costo fijo)");
                    }
                }

                if (concepto.Length > 100) errores.Add("el concepto supera 100 caracteres");
                if (tipoMov == TiposMovimiento.Fijo && concepto.Length == 0) errores.Add("el costo fijo exige concepto");

                decimal? valor = ConversionImportacion.LeerNumero(valorTxt);
                if (valorTxt.Length == 0) errores.Add("el valor está vacío");
                else if (!valor.HasValue) errores.Add("el valor no es un número (" + valorTxt + ")");
                else if (valor.Value <= 0m) errores.Add("el valor debe ser mayor que cero");

                DateTime? fecha = ConversionImportacion.LeerFecha(fechaTxt);
                Periodo p = null;
                if (fechaTxt.Length == 0) errores.Add("falta la fecha");
                else if (!fecha.HasValue) errores.Add("la fecha no es válida (" + fechaTxt + ")");
                else
                {
                    p = Periodo.De(fecha.Value);
                    bool cerrado;
                    if (!cerrados.TryGetValue(p.Inicio, out cerrado))
                    {
                        cerrado = Repo.PeriodoCerrado(p.Inicio);
                        cerrados[p.Inicio] = cerrado;
                    }
                    if (cerrado) errores.Add("el periodo " + p.Texto + " ya está cerrado");
                }

                if (errores.Count > 0)
                {
                    fi.Motivo = string.Join("; ", errores.ToArray());
                    a.Invalidas.Add(fi);
                    continue;
                }

                string clave = obra.Id + "|" + tipoMov + "|" + concepto.ToLowerInvariant() + "|" +
                               valor.Value.ToString(CultureInfo.InvariantCulture) + "|" + Db.Fecha(fecha.Value);
                int primera;
                if (enArchivo.TryGetValue(clave, out primera))
                {
                    fi.Motivo = "registro repetido en el archivo (misma obra, tipo, concepto, valor y fecha que la fila " + primera + ")";
                    a.Duplicadas.Add(fi);
                    continue;
                }
                enArchivo[clave] = fila.Numero;
                if (Repo.ExisteMovimiento(obra.Id, tipoMov, concepto, valor.Value, fecha.Value))
                {
                    fi.Motivo = "ya existe un registro igual en la obra " + obra.Codigo + " (mismo tipo, concepto, valor y fecha)";
                    a.Duplicadas.Add(fi);
                    continue;
                }

                Movimiento m = new Movimiento();
                m.ObraId = obra.Id; m.Tipo = tipoMov; m.Concepto = concepto; m.Valor = valor.Value;
                m.Fecha = fecha.Value.Date; m.PeriodoInicio = p.Inicio;
                fi.Movimiento = m;
                a.Validas.Add(fi);
            }
        }

        // ---------- Carga selectiva ----------

        /// <summary>Guarda solo las filas válidas del análisis (las inválidas y duplicadas no se cargan) y deja la auditoría.</summary>
        public static Resultado CargarImportacion(Usuario u, AnalisisImportacion a)
        {
            if (a == null || !a.Ok) return Fallo("importacion", "No hay un análisis válido para cargar.");
            if (a.Cargado) return Fallo("importacion", "Este archivo ya fue cargado.");
            string errPermiso = ErrorPermisoImportacion(u, a.Tipo);
            if (errPermiso != null) return Fallo("permiso", errPermiso);
            if (a.Validas.Count == 0) return Fallo("importacion", "No hay filas válidas para cargar.");

            int cargadas;
            if (a.Tipo == TiposImportacion.Trabajadores)
            {
                List<Trabajador> lista = new List<Trabajador>();
                foreach (FilaImportada fi in a.Validas) lista.Add(fi.Trabajador);
                List<Trabajador> omitidos = new List<Trabajador>();
                cargadas = Repo.ImportarTrabajadores(lista, u.Id, omitidos);

                List<FilaImportada> restantes = new List<FilaImportada>();
                foreach (FilaImportada fi in a.Validas)
                {
                    if (omitidos.Contains(fi.Trabajador))
                    {
                        fi.Motivo = "ya existe un trabajador con la cédula " + fi.Trabajador.Cedula + " (registrado después del análisis)";
                        a.Duplicadas.Add(fi);
                    }
                    else restantes.Add(fi);
                }
                a.Validas = restantes;
            }
            else if (a.Tipo == TiposImportacion.Obras)
            {
                cargadas = 0;
                List<FilaImportada> restantes = new List<FilaImportada>();
                foreach (FilaImportada fi in a.Validas)
                {
                    Resultado rg = GuardarObra(u, fi.Obra);
                    if (rg.Ok) { cargadas++; restantes.Add(fi); }
                    else
                    {
                        fi.Motivo = rg.Texto().Replace("\r\n", "; ").Replace("\n", "; ").Replace("• ", "");
                        a.Invalidas.Add(fi);
                    }
                }
                a.Validas = restantes;
            }
            else
            {
                List<Movimiento> lista = new List<Movimiento>();
                List<FilaImportada> restantes = new List<FilaImportada>();
                foreach (FilaImportada fi in a.Validas)
                {
                    if (Repo.PeriodoCerrado(fi.Movimiento.PeriodoInicio))
                    {
                        fi.Motivo = "el periodo " + Periodo.De(fi.Movimiento.PeriodoInicio).Texto + " se cerró después del análisis";
                        a.Invalidas.Add(fi);
                    }
                    else
                    {
                        lista.Add(fi.Movimiento);
                        restantes.Add(fi);
                    }
                }
                a.Validas = restantes;
                cargadas = lista.Count > 0 ? Repo.ImportarMovimientos(lista, u.Id) : 0;
            }

            a.Cargadas = cargadas;
            a.Cargado = true;
            string detalle = "Archivo " + a.Archivo + "; " + TiposImportacion.Nombre(a.Tipo) + "; filas leídas " + a.TotalFilas +
                             "; cargadas " + cargadas + "; inválidas " + a.Invalidas.Count + "; duplicadas " + a.Duplicadas.Count;
            Repo.Auditar("IMPORTACION", 0, "IMPORTADA", detalle, u.Id);

            Resultado r = new Resultado();
            r.Ok = true;
            r.Id = cargadas;
            r.Mensaje = cargadas + " fila(s) cargadas. No se cargaron " + a.Invalidas.Count + " inválida(s) ni " + a.Duplicadas.Count + " duplicada(s).";
            if (a.Tipo == TiposImportacion.Trabajadores && cargadas > 0)
                r.Mensaje += " Los trabajadores quedan con el requisito SST pendiente hasta que el profesional de SST lo habilite.";
            return r;
        }
    }
}
