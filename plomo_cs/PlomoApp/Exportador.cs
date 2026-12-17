using System;
using System.Collections.Generic;
using System.Globalization;
using System.Net;
using System.Text;

namespace PlomoApp
{
    /// <summary>
    /// Genera los textos que se guardan en archivos: CSV compatible con Excel (separador punto y coma, con la línea "sep=;"
    /// y UTF-8 con BOM al guardar) y los desprendibles de nómina en texto y HTML.
    /// </summary>
    public static class Exportador
    {
        const string Sep = ";";

        static string Campo(string s)
        {
            if (s == null) return "";
            if (s.IndexOf(';') >= 0 || s.IndexOf('"') >= 0 || s.IndexOf('\n') >= 0 || s.IndexOf('\r') >= 0)
                return "\"" + s.Replace("\"", "\"\"") + "\"";
            return s;
        }

        static string Num(decimal v)
        {
            return Math.Round(v, 2, MidpointRounding.AwayFromZero).ToString("0.##", CultureInfo.CurrentCulture);
        }

        static string Pct(decimal? v)
        {
            return v.HasValue ? Math.Round(v.Value * 100m, 1, MidpointRounding.AwayFromZero).ToString("0.0", CultureInfo.CurrentCulture) : "";
        }

        static void Linea(StringBuilder sb, params string[] campos)
        {
            for (int i = 0; i < campos.Length; i++)
            {
                if (i > 0) sb.Append(Sep);
                sb.Append(Campo(campos[i]));
            }
            sb.Append("\r\n");
        }

        static void LineaRentabilidad(StringBuilder sb, string obra, FilaRentabilidad f, string periodo)
        {
            Linea(sb, obra, periodo, Num(f.Ingresos), Num(f.ManoObra), Num(f.Incapacidades), Num(f.Fijos), Num(f.Sst),
                Num(f.CostoTotal), Num(f.Ganancia), Pct(f.Margen));
        }

        /// <summary>Informe consolidado de ganancia bruta: una fila por obra y periodo liquidado, totales y comparación con el presupuesto.</summary>
        public static string ConsolidadoCsv(List<InformeObra> informes)
        {
            StringBuilder sb = new StringBuilder();
            sb.Append("sep=;\r\n");
            Linea(sb, "Informe consolidado de costos y ganancia bruta por obra");
            Linea(sb, "Generado", Reloj.Hoy().ToString("dd/MM/yyyy"));
            Linea(sb, "");
            Linea(sb, "Obra", "Periodo", "Ingresos", "Costo de personal", "Incapacidades", "Costos fijos", "Costos SST",
                "Costo total", "Ganancia bruta", "Margen bruto (%)");

            List<FilaRentabilidad> totalesObras = new List<FilaRentabilidad>();
            foreach (InformeObra inf in informes)
            {
                string etiqueta = inf.Obra.Codigo + " - " + inf.Obra.Nombre;
                foreach (FilaRentabilidad f in inf.Periodos) LineaRentabilidad(sb, etiqueta, f, f.PeriodoTexto);
                LineaRentabilidad(sb, etiqueta, inf.Totales, "TOTAL");
                totalesObras.Add(inf.Totales);
            }
            if (informes.Count > 1) LineaRentabilidad(sb, "TOTAL GENERAL", SumarTotales(totalesObras), "");

            FilaRentabilidad suma = SumarTotales(totalesObras);
            Linea(sb, "");
            Linea(sb, "Resumen ejecutivo del periodo liquidado (todas las obras)");
            Linea(sb, "Ingresos", Num(suma.Ingresos));
            Linea(sb, "Egresos - costo de personal", Num(suma.ManoObra));
            Linea(sb, "Egresos - incapacidades", Num(suma.Incapacidades));
            Linea(sb, "Egresos - costos fijos", Num(suma.Fijos));
            Linea(sb, "Egresos - costos SST", Num(suma.Sst));
            Linea(sb, "Egresos totales", Num(suma.CostoTotal));
            Linea(sb, "Ganancia bruta", Num(suma.Ganancia));

            Linea(sb, "");
            Linea(sb, "Comparación con el presupuesto contractual");
            Linea(sb, "Obra", "Presupuesto", "Costo acumulado", "% consumido", "Estado");
            foreach (InformeObra inf in informes)
            {
                string estado = inf.Sobrecosto ? "SOBRECOSTO" : (inf.Alerta ? "ATENCIÓN" : "Dentro del presupuesto");
                Linea(sb, inf.Obra.Codigo + " - " + inf.Obra.Nombre, Num(inf.Presupuesto), Num(inf.CostoAcumulado),
                    Pct(inf.PorcPresupuesto), estado);
            }
            return sb.ToString();
        }

        static FilaRentabilidad SumarTotales(List<FilaRentabilidad> filas)
        {
            FilaRentabilidad t = new FilaRentabilidad();
            foreach (FilaRentabilidad f in filas)
            {
                t.Ingresos += f.Ingresos; t.ManoObra += f.ManoObra; t.Incapacidades += f.Incapacidades;
                t.Fijos += f.Fijos; t.Sst += f.Sst;
            }
            return t;
        }

        /// <summary>Liquidación completa: una fila por trabajador y obra, con el total del trabajador en la última fila de cada uno.</summary>
        public static string LiquidacionCsv(Liquidacion liq)
        {
            StringBuilder sb = new StringBuilder();
            sb.Append("sep=;\r\n");
            Linea(sb, "Liquidación de nómina", liq.PeriodoTexto, EstadosLiquidacion.Nombre(liq.Estado));
            Linea(sb, "");
            Linea(sb, "Cédula", "Trabajador", "Obra", "Días", "Horas", "Costo de horas", "Incapacidad", "Devengado", "Salud", "Pensión", "Neto");
            foreach (LiquidacionTrabajador lt in liq.Trabajadores)
            {
                foreach (LiquidacionDetalle d in lt.Detalle)
                    Linea(sb, lt.Cedula, lt.TrabajadorNombre, d.ObraNombre, d.Dias.ToString(CultureInfo.InvariantCulture),
                        Num(d.Horas), Num(d.CostoHoras), Num(d.CostoIncapacidad), Num(d.Total), "", "", "");
                Linea(sb, lt.Cedula, lt.TrabajadorNombre, "TOTAL TRABAJADOR", "", "", "", "", Num(lt.Devengado), Num(lt.Salud), Num(lt.Pension), Num(lt.Neto));
            }
            Linea(sb, "", "TOTAL NÓMINA", "", "", "", "", "", Num(liq.TotalDevengado), "", Num(liq.TotalDeducciones), Num(liq.TotalNeto));
            return sb.ToString();
        }

        /// <summary>Reporte de importación: filas inválidas y duplicadas con su número de fila y el motivo.</summary>
        public static string FilasRechazadasCsv(AnalisisImportacion a)
        {
            StringBuilder sb = new StringBuilder();
            sb.Append("sep=;\r\n");
            Linea(sb, "Reporte de importación", a.Archivo, TiposImportacion.Nombre(a.Tipo));
            Linea(sb, "Filas leídas", a.TotalFilas.ToString(CultureInfo.InvariantCulture));
            Linea(sb, "Válidas", a.Validas.Count.ToString(CultureInfo.InvariantCulture));
            Linea(sb, "Inválidas", a.Invalidas.Count.ToString(CultureInfo.InvariantCulture));
            Linea(sb, "Duplicadas", a.Duplicadas.Count.ToString(CultureInfo.InvariantCulture));
            Linea(sb, "");
            Linea(sb, "Fila", "Resultado", "Motivo", "Contenido");
            foreach (FilaImportada f in a.Invalidas) Linea(sb, f.Numero.ToString(CultureInfo.InvariantCulture), "Inválida", f.Motivo, f.Contenido);
            foreach (FilaImportada f in a.Duplicadas) Linea(sb, f.Numero.ToString(CultureInfo.InvariantCulture), "Duplicada", f.Motivo, f.Contenido);
            return sb.ToString();
        }

        // ---------- Desprendibles ----------

        static string Pesos(decimal v)
        {
            return "$ " + v.ToString("N0", CultureInfo.CurrentCulture);
        }

        /// <summary>Desprendible único del trabajador: devengado por obra, deducciones y neto a pagar.</summary>
        public static string DesprendibleTexto(Liquidacion liq, LiquidacionTrabajador lt)
        {
            StringBuilder sb = new StringBuilder();
            string linea = new string('=', 78);
            sb.AppendLine(linea);
            sb.AppendLine("CONSTRUCCIONES A PLOMO - DESPRENDIBLE DE NÓMINA");
            sb.AppendLine(linea);
            sb.AppendLine("Periodo:    " + liq.PeriodoTexto + "    Estado: " + EstadosLiquidacion.Nombre(liq.Estado));
            sb.AppendLine("Trabajador: " + lt.TrabajadorNombre);
            sb.AppendLine("Cédula:     " + lt.Cedula);
            sb.AppendLine();
            sb.AppendLine("DEVENGADO POR OBRA");
            sb.AppendLine("-".PadRight(78, '-'));
            sb.AppendLine("Obra".PadRight(34) + "Días".PadLeft(5) + "Horas".PadLeft(8) + "Horas $".PadLeft(14) + "Incap. $".PadLeft(13));
            foreach (LiquidacionDetalle d in lt.Detalle)
            {
                string obra = d.ObraNombre.Length > 33 ? d.ObraNombre.Substring(0, 33) : d.ObraNombre;
                sb.AppendLine(obra.PadRight(34) + d.Dias.ToString().PadLeft(5) + d.Horas.ToString("0.##").PadLeft(8) +
                              d.CostoHoras.ToString("N0").PadLeft(14) + d.CostoIncapacidad.ToString("N0").PadLeft(13));
            }
            sb.AppendLine("-".PadRight(78, '-'));
            sb.AppendLine("TOTAL DEVENGADO".PadRight(50) + Pesos(lt.Devengado).PadLeft(28));
            sb.AppendLine();
            sb.AppendLine("DEDUCCIONES");
            sb.AppendLine(("Salud (" + (Parametros.PorcSalud * 100m).ToString("0.##") + " %)").PadRight(50) + Pesos(lt.Salud).PadLeft(28));
            sb.AppendLine(("Pensión (" + (Parametros.PorcPension * 100m).ToString("0.##") + " %)").PadRight(50) + Pesos(lt.Pension).PadLeft(28));
            sb.AppendLine("TOTAL DEDUCCIONES".PadRight(50) + Pesos(lt.Deducciones).PadLeft(28));
            sb.AppendLine(linea);
            sb.AppendLine("NETO A PAGAR".PadRight(50) + Pesos(lt.Neto).PadLeft(28));
            sb.AppendLine(linea);
            return sb.ToString();
        }

        static string H(string s)
        {
            return WebUtility.HtmlEncode(s == null ? "" : s);
        }

        /// <summary>Todos los desprendibles del periodo en un solo archivo HTML (uno por página al imprimir).</summary>
        public static string DesprendiblesHtml(Liquidacion liq)
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("<!DOCTYPE html><html lang=\"es\"><head><meta charset=\"utf-8\">");
            sb.AppendLine("<title>Desprendibles " + H(liq.PeriodoTexto) + "</title>");
            sb.AppendLine("<style>body{font-family:Segoe UI,Arial,sans-serif;color:#222}.d{max-width:720px;margin:24px auto;padding:20px;border:2px solid #222;page-break-after:always}" +
                          "h1{font-size:18px;margin:0 0 4px}table{width:100%;border-collapse:collapse;margin:10px 0}th,td{padding:4px 6px;border-bottom:1px solid #ccc;text-align:right}" +
                          "th:first-child,td:first-child{text-align:left}.t td{font-weight:bold}.n td{font-size:16px;font-weight:bold;border-top:2px solid #222}</style></head><body>");
            foreach (LiquidacionTrabajador lt in liq.Trabajadores)
            {
                sb.AppendLine("<div class=\"d\"><h1>Construcciones a Plomo - Desprendible de nómina</h1>");
                sb.AppendLine("<div>Periodo: " + H(liq.PeriodoTexto) + " &middot; Estado: " + H(EstadosLiquidacion.Nombre(liq.Estado)) + "</div>");
                sb.AppendLine("<div>Trabajador: <b>" + H(lt.TrabajadorNombre) + "</b> &middot; Cédula: " + H(lt.Cedula) + "</div>");
                sb.AppendLine("<table><tr><th>Obra</th><th>Días</th><th>Horas</th><th>Costo de horas</th><th>Incapacidad</th></tr>");
                foreach (LiquidacionDetalle d in lt.Detalle)
                    sb.AppendLine("<tr><td>" + H(d.ObraNombre) + "</td><td>" + d.Dias + "</td><td>" + d.Horas.ToString("0.##") + "</td><td>" +
                                  d.CostoHoras.ToString("N0") + "</td><td>" + d.CostoIncapacidad.ToString("N0") + "</td></tr>");
                sb.AppendLine("<tr class=\"t\"><td colspan=\"4\">Total devengado</td><td>" + Pesos(lt.Devengado) + "</td></tr>");
                sb.AppendLine("<tr><td colspan=\"4\">Salud (" + (Parametros.PorcSalud * 100m).ToString("0.##") + " %)</td><td>" + Pesos(lt.Salud) + "</td></tr>");
                sb.AppendLine("<tr><td colspan=\"4\">Pensión (" + (Parametros.PorcPension * 100m).ToString("0.##") + " %)</td><td>" + Pesos(lt.Pension) + "</td></tr>");
                sb.AppendLine("<tr class=\"t\"><td colspan=\"4\">Total deducciones</td><td>" + Pesos(lt.Deducciones) + "</td></tr>");
                sb.AppendLine("<tr class=\"n\"><td colspan=\"4\">NETO A PAGAR</td><td>" + Pesos(lt.Neto) + "</td></tr></table></div>");
            }
            sb.AppendLine("</body></html>");
            return sb.ToString();
        }
    }
}
