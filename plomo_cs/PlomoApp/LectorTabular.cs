using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Text;
using System.Xml.Linq;

namespace PlomoApp
{
    /// <summary>Fila leída del archivo: su número real (la primera, con encabezados, es la 1) y el texto de cada celda.</summary>
    public class FilaCruda
    {
        public int Numero;
        public string[] Celdas;
    }

    /// <summary>
    /// Lee la primera hoja (o el texto) de archivos .csv, .tsv, .xlsx, .xls y .ods y devuelve las filas como texto.
    /// CSV, TSV, XLSX y ODS se leen con código propio; .xls (formato binario antiguo) usa la librería ExcelDataReader.
    /// Las filas completamente en blanco se omiten, pero conservan su numeración.
    /// </summary>
    public static class LectorTabular
    {
        public static readonly string[] Extensiones = new string[] { ".csv", ".tsv", ".xlsx", ".xls", ".ods" };

        public static List<FilaCruda> Leer(string ruta)
        {
            string ext = Path.GetExtension(ruta).ToLowerInvariant();
            switch (ext)
            {
                case ".csv": return LeerTexto(ruta, '\0');
                case ".tsv": return LeerTexto(ruta, '\t');
                case ".xlsx": return LeerXlsx(ruta);
                case ".xls": return LeerXls(ruta);
                case ".ods": return LeerOds(ruta);
            }
            throw new InvalidDataException("Extensión no soportada: " + ext);
        }

        static void AgregarFila(List<FilaCruda> filas, List<string> celdas, int numero)
        {
            while (celdas.Count > 0 && celdas[celdas.Count - 1].Trim().Length == 0) celdas.RemoveAt(celdas.Count - 1);
            if (celdas.Count == 0) return;
            FilaCruda f = new FilaCruda();
            f.Numero = numero;
            f.Celdas = celdas.ToArray();
            filas.Add(f);
        }

        // ---------- CSV y TSV ----------

        static string Decodificar(byte[] b)
        {
            if (b.Length >= 2 && b[0] == 0xFF && b[1] == 0xFE) return Encoding.Unicode.GetString(b, 2, b.Length - 2);
            if (b.Length >= 2 && b[0] == 0xFE && b[1] == 0xFF) return Encoding.BigEndianUnicode.GetString(b, 2, b.Length - 2);
            int inicio = (b.Length >= 3 && b[0] == 0xEF && b[1] == 0xBB && b[2] == 0xBF) ? 3 : 0;
            try
            {
                return new UTF8Encoding(false, true).GetString(b, inicio, b.Length - inicio);
            }
            catch (DecoderFallbackException)
            {
                // CSV guardado por Excel en Windows (ANSI): las tildes se leen como Latin-1.
                return Encoding.Latin1.GetString(b, inicio, b.Length - inicio);
            }
        }

        static char DetectarDelimitador(string t)
        {
            int fin = t.IndexOf('\n');
            string primera = fin >= 0 ? t.Substring(0, fin) : t;
            int comas = 0, puntoYComa = 0, tabs = 0;
            foreach (char ch in primera)
            {
                if (ch == ',') comas++;
                else if (ch == ';') puntoYComa++;
                else if (ch == '\t') tabs++;
            }
            if (tabs > comas && tabs > puntoYComa) return '\t';
            if (puntoYComa > comas) return ';';
            return ',';
        }

        static List<FilaCruda> LeerTexto(string ruta, char delimitador)
        {
            string t = Decodificar(File.ReadAllBytes(ruta));

            // Excel puede escribir una primera línea "sep=;" que indica el separador.
            if (t.StartsWith("sep=", StringComparison.OrdinalIgnoreCase))
            {
                int salto = t.IndexOf('\n');
                if (salto > 0 && t.Substring(0, salto).TrimEnd('\r').Length == 5)
                {
                    if (delimitador == '\0') delimitador = t[4];
                    t = t.Substring(salto + 1);
                }
            }
            if (delimitador == '\0') delimitador = DetectarDelimitador(t);

            List<FilaCruda> filas = new List<FilaCruda>();
            List<string> campos = new List<string>();
            StringBuilder campo = new StringBuilder();
            bool entreComillas = false;
            int numero = 1;

            for (int i = 0; i < t.Length; i++)
            {
                char ch = t[i];
                if (entreComillas)
                {
                    if (ch == '"')
                    {
                        if (i + 1 < t.Length && t[i + 1] == '"') { campo.Append('"'); i++; }
                        else entreComillas = false;
                    }
                    else campo.Append(ch);
                }
                else if (ch == '"' && campo.Length == 0)
                {
                    entreComillas = true;
                }
                else if (ch == delimitador)
                {
                    campos.Add(campo.ToString());
                    campo.Length = 0;
                }
                else if (ch == '\r' || ch == '\n')
                {
                    if (ch == '\r' && i + 1 < t.Length && t[i + 1] == '\n') i++;
                    campos.Add(campo.ToString());
                    campo.Length = 0;
                    AgregarFila(filas, campos, numero);
                    numero++;
                    campos = new List<string>();
                }
                else campo.Append(ch);
            }
            if (campo.Length > 0 || campos.Count > 0)
            {
                campos.Add(campo.ToString());
                AgregarFila(filas, campos, numero);
            }
            return filas;
        }

        // ---------- Números ----------

        /// <summary>Entero sin separadores o decimal con hasta 2 cifras, siempre con punto (así no se confunde con miles).</summary>
        static string FormatoNumero(double d)
        {
            if (Math.Abs(d) < 1e15 && Math.Abs(d - Math.Round(d)) < 1e-9)
                return Math.Round(d).ToString("0", CultureInfo.InvariantCulture);
            return Math.Round(d, 2).ToString("0.##", CultureInfo.InvariantCulture);
        }

        static string FormatoNumero(string valor)
        {
            double d;
            if (!double.TryParse(valor, NumberStyles.Float, CultureInfo.InvariantCulture, out d)) return valor;
            return FormatoNumero(d);
        }

        // ---------- XLSX ----------

        static readonly XNamespace NsMain = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
        static readonly XNamespace NsRel = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";
        static readonly XNamespace NsPkgRel = "http://schemas.openxmlformats.org/package/2006/relationships";

        static XDocument CargarXml(ZipArchive zip, string nombre)
        {
            ZipArchiveEntry e = zip.GetEntry(nombre);
            if (e == null) return null;
            using (Stream s = e.Open())
            {
                return XDocument.Load(s);
            }
        }

        static string TextoSi(XElement si)
        {
            StringBuilder sb = new StringBuilder();
            foreach (XElement t in si.Descendants(NsMain + "t"))
            {
                if (t.Parent != null && t.Parent.Name == NsMain + "rPh") continue;   // lectura fonética: no es parte del texto
                sb.Append(t.Value);
            }
            return sb.ToString();
        }

        static int IndiceColumna(string referencia)
        {
            int n = 0;
            foreach (char ch in referencia)
            {
                if (ch >= 'A' && ch <= 'Z') n = n * 26 + (ch - 'A' + 1);
                else if (ch >= 'a' && ch <= 'z') n = n * 26 + (ch - 'a' + 1);
                else break;
            }
            return n - 1;
        }

        static string ValorCeldaXlsx(XElement c, List<string> compartidas)
        {
            string tipo = (string)c.Attribute("t");
            if (tipo == "inlineStr")
            {
                XElement texto = c.Element(NsMain + "is");
                return texto == null ? "" : TextoSi(texto);
            }
            XElement v = c.Element(NsMain + "v");
            if (v == null) return "";
            string valor = v.Value;
            if (tipo == "s")
            {
                int indice;
                if (int.TryParse(valor, out indice) && indice >= 0 && indice < compartidas.Count) return compartidas[indice];
                return "";
            }
            if (tipo == "b") return valor == "1" ? "VERDADERO" : "FALSO";
            if (tipo == "str" || tipo == "e" || tipo == "d") return valor;
            return FormatoNumero(valor);
        }

        static List<FilaCruda> LeerXlsx(string ruta)
        {
            using (FileStream fs = File.Open(ruta, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
            using (ZipArchive zip = new ZipArchive(fs, ZipArchiveMode.Read))
            {
                List<string> compartidas = new List<string>();
                XDocument ss = CargarXml(zip, "xl/sharedStrings.xml");
                if (ss != null && ss.Root != null)
                {
                    foreach (XElement si in ss.Root.Elements(NsMain + "si")) compartidas.Add(TextoSi(si));
                }

                // La primera hoja según el libro; si no se puede resolver, se usa sheet1.xml.
                string hoja = "xl/worksheets/sheet1.xml";
                XDocument libro = CargarXml(zip, "xl/workbook.xml");
                XDocument rels = CargarXml(zip, "xl/_rels/workbook.xml.rels");
                if (libro != null && libro.Root != null && rels != null && rels.Root != null)
                {
                    XElement hojas = libro.Root.Element(NsMain + "sheets");
                    XElement primera = hojas == null ? null : hojas.Element(NsMain + "sheet");
                    XAttribute rid = primera == null ? null : primera.Attribute(NsRel + "id");
                    if (rid != null)
                    {
                        foreach (XElement rel in rels.Root.Elements(NsPkgRel + "Relationship"))
                        {
                            if ((string)rel.Attribute("Id") != rid.Value) continue;
                            string destino = (string)rel.Attribute("Target");
                            if (!string.IsNullOrEmpty(destino))
                                hoja = destino.StartsWith("/") ? destino.Substring(1) : "xl/" + destino;
                        }
                    }
                }

                XDocument sh = CargarXml(zip, hoja);
                if (sh == null || sh.Root == null) throw new InvalidDataException("No se encontró la hoja de cálculo dentro del archivo.");

                List<FilaCruda> filas = new List<FilaCruda>();
                XElement datos = sh.Root.Element(NsMain + "sheetData");
                if (datos == null) return filas;

                int numeroAnterior = 0;
                foreach (XElement fila in datos.Elements(NsMain + "row"))
                {
                    int numero;
                    XAttribute ra = fila.Attribute("r");
                    if (ra == null || !int.TryParse(ra.Value, out numero)) numero = numeroAnterior + 1;
                    numeroAnterior = numero;

                    List<string> celdas = new List<string>();
                    foreach (XElement c in fila.Elements(NsMain + "c"))
                    {
                        XAttribute rc = c.Attribute("r");
                        int indice = rc != null ? IndiceColumna(rc.Value) : celdas.Count;
                        while (celdas.Count < indice) celdas.Add("");
                        celdas.Add(ValorCeldaXlsx(c, compartidas));
                    }
                    AgregarFila(filas, celdas, numero);
                }
                return filas;
            }
        }

        // ---------- ODS (OpenDocument) ----------

        static readonly XNamespace NsOffice = "urn:oasis:names:tc:opendocument:xmlns:office:1.0";
        static readonly XNamespace NsTable = "urn:oasis:names:tc:opendocument:xmlns:table:1.0";
        static readonly XNamespace NsText = "urn:oasis:names:tc:opendocument:xmlns:text:1.0";

        static int Repeticiones(XElement e, string atributo)
        {
            string s = (string)e.Attribute(NsTable + atributo);
            int n;
            if (s != null && int.TryParse(s, out n) && n > 1) return n;
            return 1;
        }

        static string ValorCeldaOds(XElement c)
        {
            string tipo = (string)c.Attribute(NsOffice + "value-type");
            if (tipo == "float" || tipo == "percentage" || tipo == "currency")
            {
                string numero = (string)c.Attribute(NsOffice + "value");
                return numero == null ? "" : FormatoNumero(numero);
            }
            if (tipo == "date")
            {
                string fecha = (string)c.Attribute(NsOffice + "date-value");
                if (fecha == null) return "";
                return fecha.Length >= 10 ? fecha.Substring(0, 10) : fecha;
            }
            if (tipo == "boolean")
            {
                string logico = (string)c.Attribute(NsOffice + "boolean-value");
                return logico == "true" ? "VERDADERO" : "FALSO";
            }

            StringBuilder sb = new StringBuilder();
            bool primero = true;
            foreach (XElement p in c.Elements(NsText + "p"))
            {
                if (!primero) sb.Append('\n');
                sb.Append(p.Value);
                primero = false;
            }
            return sb.ToString();
        }

        static List<FilaCruda> LeerOds(string ruta)
        {
            using (FileStream fs = File.Open(ruta, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
            using (ZipArchive zip = new ZipArchive(fs, ZipArchiveMode.Read))
            {
                XDocument doc = CargarXml(zip, "content.xml");
                if (doc == null || doc.Root == null) throw new InvalidDataException("El archivo ODS no tiene contenido.");

                XElement tabla = null;
                foreach (XElement t in doc.Descendants(NsTable + "table")) { tabla = t; break; }

                List<FilaCruda> filas = new List<FilaCruda>();
                if (tabla == null) return filas;

                int numero = 0;
                foreach (XElement fila in tabla.Descendants(NsTable + "table-row"))
                {
                    int repetidas = Repeticiones(fila, "number-rows-repeated");
                    List<string> celdas = new List<string>();
                    foreach (XElement c in fila.Elements())
                    {
                        if (c.Name != NsTable + "table-cell" && c.Name != NsTable + "covered-table-cell") continue;
                        int veces = Repeticiones(c, "number-columns-repeated");
                        if (veces > 1024) veces = 1024;
                        string valor = ValorCeldaOds(c);
                        for (int k = 0; k < veces; k++) celdas.Add(valor);
                    }
                    while (celdas.Count > 0 && celdas[celdas.Count - 1].Trim().Length == 0) celdas.RemoveAt(celdas.Count - 1);

                    if (celdas.Count == 0) { numero += repetidas; continue; }
                    for (int k = 0; k < repetidas && k < 5000; k++)
                    {
                        numero++;
                        AgregarFila(filas, new List<string>(celdas), numero);
                    }
                }
                return filas;
            }
        }

        // ---------- XLS (formato binario antiguo) ----------

        static string ValorObjeto(object v)
        {
            if (v == null) return "";
            if (v is DateTime) return ((DateTime)v).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            if (v is bool) return ((bool)v) ? "VERDADERO" : "FALSO";
            if (v is double || v is float || v is decimal || v is int || v is long || v is short)
                return FormatoNumero(Convert.ToDouble(v, CultureInfo.InvariantCulture));
            return Convert.ToString(v, CultureInfo.InvariantCulture);
        }

        static List<FilaCruda> LeerXls(string ruta)
        {
            // Los .xls antiguos usan páginas de códigos que .NET solo conoce si se registra este proveedor.
            Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);

            List<FilaCruda> filas = new List<FilaCruda>();
            using (FileStream fs = File.Open(ruta, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
            using (ExcelDataReader.IExcelDataReader lector = ExcelDataReader.ExcelReaderFactory.CreateBinaryReader(fs))
            {
                int numero = 0;
                while (lector.Read())
                {
                    numero++;
                    List<string> celdas = new List<string>();
                    for (int i = 0; i < lector.FieldCount; i++) celdas.Add(ValorObjeto(lector.GetValue(i)));
                    AgregarFila(filas, celdas, numero);
                }
            }
            return filas;
        }
    }
}
