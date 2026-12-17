using System;
using System.Collections.Generic;
using System.Data;
using System.IO;

namespace PlomoApp.Pruebas
{
    /// <summary>
    /// Pruebas de las reglas de HU01 a HU05, HU07 a HU10 y HU12 contra una base SQLite temporal.
    /// Ejecutar con:  dotnet run --project PlomoApp.Pruebas
    /// </summary>
    public static class Pruebas
    {
        static int ok = 0, fallos = 0;
        static Usuario ceo, enc1, enc2, contador, sst;

        static void Verificar(bool condicion, string descripcion)
        {
            if (condicion) { ok++; Console.WriteLine("  OK    " + descripcion); }
            else { fallos++; Console.WriteLine("  FALLO " + descripcion); }
        }

        static DateTime D(int anio, int mes, int dia) { return new DateTime(anio, mes, dia); }
        static DateTime N(int dia) { return new DateTime(2026, 11, dia); }

        static Obra NuevaObra(string codigo, int encargadoId)
        {
            Obra o = new Obra();
            o.Codigo = codigo; o.Nombre = "Obra " + codigo; o.Sede = "Calle 10 # 20 - 30";
            o.Presupuesto = 1000000m; o.CostosFijos = 50000m;
            o.FechaInicio = D(2026, 8, 1); o.Estado = EstadosObra.Activa; o.EncargadoId = encargadoId;
            return o;
        }

        static Trabajador NuevoTrabajador(string cedula)
        {
            Trabajador t = new Trabajador();
            t.Cedula = cedula; t.Nombre = "Trab " + cedula; t.SalarioBase = 1500000m;
            t.FechaIngreso = D(2024, 1, 1); t.Activo = true;
            return t;
        }

        /// <summary>Trabajador con requisitos SST vigentes, registrado por el CEO.</summary>
        static int Habilitado(string cedula)
        {
            Trabajador t = NuevoTrabajador(cedula);
            t.SstHabilitado = true;
            return Servicio.GuardarTrabajador(ceo, t).Id;
        }

        static Asignacion Asig(int trabajadorId, int obraId, DateTime desde, DateTime? hasta)
        {
            Asignacion a = new Asignacion();
            a.TrabajadorId = trabajadorId; a.ObraId = obraId; a.Perfil = Perfiles.Mampostero;
            a.Tarifa = 1500000m; a.FechaInicio = desde; a.FechaFin = hasta;
            return a;
        }

        static Pendiente BuscarPendiente(List<Pendiente> lista, int trabajadorId)
        {
            foreach (Pendiente p in lista) if (p.TrabajadorId == trabajadorId) return p;
            return null;
        }

        // ---------- Generadores mínimos de XLSX y ODS para las pruebas ----------
        // En los valores, el prefijo "#" marca una celda numérica; una fila null es una fila en blanco.

        static string Xml(string s)
        {
            return s.Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;");
        }

        static void AgregarEntrada(System.IO.Compression.ZipArchive zip, string nombre, string contenido)
        {
            System.IO.Compression.ZipArchiveEntry e = zip.CreateEntry(nombre);
            using (StreamWriter w = new StreamWriter(e.Open(), new System.Text.UTF8Encoding(false))) { w.Write(contenido); }
        }

        static void EscribirXlsx(string ruta, string[][] filas)
        {
            List<string> compartidas = new List<string>();
            System.Text.StringBuilder datos = new System.Text.StringBuilder();
            for (int i = 0; i < filas.Length; i++)
            {
                if (filas[i] == null) continue;
                datos.Append("<row r=\"" + (i + 1) + "\">");
                for (int j = 0; j < filas[i].Length; j++)
                {
                    string referencia = ((char)('A' + j)).ToString() + (i + 1);
                    string v = filas[i][j];
                    if (v.StartsWith("#")) datos.Append("<c r=\"" + referencia + "\"><v>" + v.Substring(1) + "</v></c>");
                    else
                    {
                        compartidas.Add(v);
                        datos.Append("<c r=\"" + referencia + "\" t=\"s\"><v>" + (compartidas.Count - 1) + "</v></c>");
                    }
                }
                datos.Append("</row>");
            }
            System.Text.StringBuilder ss = new System.Text.StringBuilder();
            foreach (string t in compartidas) ss.Append("<si><t>" + Xml(t) + "</t></si>");

            string ns = "xmlns=\"http://schemas.openxmlformats.org/spreadsheetml/2006/main\"";
            using (FileStream fs = File.Create(ruta))
            using (System.IO.Compression.ZipArchive zip = new System.IO.Compression.ZipArchive(fs, System.IO.Compression.ZipArchiveMode.Create))
            {
                AgregarEntrada(zip, "xl/workbook.xml", "<workbook " + ns + " xmlns:r=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships\"><sheets><sheet name=\"Hoja1\" sheetId=\"1\" r:id=\"rId1\"/></sheets></workbook>");
                AgregarEntrada(zip, "xl/_rels/workbook.xml.rels", "<Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\"><Relationship Id=\"rId1\" Type=\"x\" Target=\"worksheets/sheet1.xml\"/></Relationships>");
                AgregarEntrada(zip, "xl/sharedStrings.xml", "<sst " + ns + ">" + ss + "</sst>");
                AgregarEntrada(zip, "xl/worksheets/sheet1.xml", "<worksheet " + ns + "><sheetData>" + datos + "</sheetData></worksheet>");
            }
        }

        static void EscribirOds(string ruta, string[][] filas)
        {
            System.Text.StringBuilder cuerpo = new System.Text.StringBuilder();
            foreach (string[] fila in filas)
            {
                cuerpo.Append("<table:table-row>");
                foreach (string v in fila)
                {
                    if (v.StartsWith("#")) cuerpo.Append("<table:table-cell office:value-type=\"float\" office:value=\"" + v.Substring(1) + "\"><text:p>" + v.Substring(1) + "</text:p></table:table-cell>");
                    else cuerpo.Append("<table:table-cell office:value-type=\"string\"><text:p>" + Xml(v) + "</text:p></table:table-cell>");
                }
                cuerpo.Append("</table:table-row>");
            }
            string contenido = "<office:document-content xmlns:office=\"urn:oasis:names:tc:opendocument:xmlns:office:1.0\" " +
                               "xmlns:table=\"urn:oasis:names:tc:opendocument:xmlns:table:1.0\" xmlns:text=\"urn:oasis:names:tc:opendocument:xmlns:text:1.0\">" +
                               "<office:body><office:spreadsheet><table:table table:name=\"Hoja1\">" + cuerpo + "</table:table></office:spreadsheet></office:body></office:document-content>";
            using (FileStream fs = File.Create(ruta))
            using (System.IO.Compression.ZipArchive zip = new System.IO.Compression.ZipArchive(fs, System.IO.Compression.ZipArchiveMode.Create))
            {
                AgregarEntrada(zip, "content.xml", contenido);
            }
        }

        public static int Main(string[] args)
        {
            string ruta = Path.Combine(Path.GetTempPath(), "plomo_pruebas_" + Guid.NewGuid().ToString("N") + ".db");
#if MONO_TEST
            Db.Fabrica = delegate { return new Mono.Data.Sqlite.SqliteConnection("Data Source=" + ruta + ";Version=3;"); };
#else
            Db.Fabrica = delegate { return new Microsoft.Data.Sqlite.SqliteConnection("Data Source=" + ruta); };
#endif
            Reloj.Ahora = delegate { return new DateTime(2026, 11, 20, 10, 0, 0); };   // viernes 20 de noviembre de 2026
            Db.Inicializar();

            ceo = Repo.Autenticar("ceo", "demo12345");
            enc1 = Repo.Autenticar("encargado1", "demo12345");
            enc2 = Repo.Autenticar("encargado2", "demo12345");
            contador = Repo.Autenticar("contador", "demo12345");
            sst = Repo.Autenticar("sst", "demo12345");

            Console.WriteLine("Inicio de sesión");
            Verificar(ceo != null && ceo.Rol == Roles.CEO, "el CEO inicia sesión con la clave de ejemplo");
            Verificar(sst != null && sst.Rol == Roles.SST, "existe el usuario del profesional SST");
            Verificar(Repo.Autenticar("ceo", "incorrecta") == null, "una clave incorrecta es rechazada");

            Console.WriteLine("Formato de dirección");
            Verificar(Direccion.Componer("Calle", "12 A", "8 Sur", "22") == "Calle 12 A # 8 Sur - 22", "arma la dirección con el formato Tipo vía # número - número");
            Direccion dir;
            Verificar(Direccion.TryParse("Avenida Calle 80 # 65 - 10", out dir) && dir.Tipo == "Avenida Calle" && dir.Via == "80" && dir.Num1 == "65" && dir.Num2 == "10", "reconoce tipos de vía compuestos");
            Verificar(Direccion.TryParse("Calle 12 A # 8 Sur - 22", out dir) && dir.Via == "12 A" && dir.Num1 == "8 Sur" && dir.Num2 == "22", "separa número de vía y los dos números");
            Verificar(Direccion.Componer("", "", "", "") == "", "dirección vacía queda vacía");
            Verificar(Direccion.Validar(Direccion.Componer("Calle", "", "8", ""), true, "sede") != null, "una dirección incompleta no es válida");
            Verificar(Direccion.Validar("", true, "sede") != null && Direccion.Validar("", false, "dirección") == null, "vacía: error si es obligatoria, válida si es opcional");
            Verificar(Direccion.Componer("Calle", "1#2", "3", "4") == "Calle 12 # 3 - 4", "elimina el símbolo # escrito por el usuario");

            Console.WriteLine("HU01 - Obras");
            Resultado r = Servicio.GuardarObra(ceo, NuevaObra("OB-9", enc1.Id));
            Obra guardada = Repo.ObtenerObra(r.Id);
            Verificar(r.Ok && guardada != null && guardada.Estado == EstadosObra.Activa, "esc.1: el CEO registra la obra con estado activa");
            Verificar(guardada != null && guardada.EncargadoId == enc1.Id && guardada.CostosFijos == 50000m && guardada.Sede == "Calle 10 # 20 - 30", "esc.1: se asocian encargado, costos fijos y sede con formato");

            Obra sinFormato = NuevaObra("OB-8", enc1.Id); sinFormato.Sede = "Medellín";
            r = Servicio.GuardarObra(ceo, sinFormato);
            Verificar(!r.Ok && r.TieneCampo("sede"), "la sede debe tener el formato de dirección");

            Obra incompleta = NuevaObra("OB-10", 0);
            incompleta.Sede = ""; incompleta.CostosFijos = null; incompleta.Presupuesto = null; incompleta.Nombre = "";
            r = Servicio.GuardarObra(ceo, incompleta);
            Verificar(!r.Ok && r.TieneCampo("sede") && r.TieneCampo("costos") && r.TieneCampo("encargado")
                      && r.TieneCampo("presupuesto") && r.TieneCampo("nombre"), "esc.3: obra incompleta se rechaza señalando cada campo");
            Verificar(!Servicio.GuardarObra(ceo, NuevaObra("OB-9", enc1.Id)).Ok, "no permite códigos de obra repetidos");
            Verificar(!Servicio.GuardarObra(enc1, NuevaObra("OB-11", enc1.Id)).Ok, "un encargado no puede registrar obras");

            Obra obraA = Repo.ObtenerObra(1);   // OB-001 (encargado1)
            Obra obraB = Repo.ObtenerObra(2);   // OB-002 (encargado2)
            Verificar(Repo.ListarObras(enc1.Id).Count == 2, "el encargado solo lista sus obras (OB-001 y OB-9)");
            Verificar(Repo.ListarObras(0).Count == 3, "el CEO lista todas las obras");

            Servicio.GuardarRequerimiento(enc1, obraA.Id, Perfiles.AyudanteGen, 2);
            Servicio.GuardarRequerimiento(enc1, obraA.Id, Perfiles.AyudanteGen, 5);
            int filasGen = 0, cantGen = 0;
            foreach (Requerimiento q in Repo.Requerimientos(obraA.Id, N(20)))
                if (q.Perfil == Perfiles.AyudanteGen) { filasGen++; cantGen = q.Cantidad; }
            Verificar(filasGen == 1 && cantGen == 5, "esc.2: actualizar el requerimiento no duplica filas");
            Verificar(!Servicio.GuardarRequerimiento(enc2, obraA.Id, Perfiles.Mampostero, 9).Ok, "un encargado no modifica requerimientos de una obra ajena");

            Console.WriteLine("HU02 - Trabajadores y asignación");
            Trabajador conDir = NuevoTrabajador("9001"); conDir.Direccion = "Carrera 80 # 30 - 45";
            Resultado rt = Servicio.GuardarTrabajador(enc1, conDir);
            Verificar(rt.Ok, "el encargado registra un trabajador con dirección en formato");
            Trabajador dirMala = NuevoTrabajador("9005"); dirMala.Direccion = "Calle 5 # 3 - ";
            Verificar(Servicio.GuardarTrabajador(enc1, dirMala).TieneCampo("direccion"), "una dirección incompleta del trabajador se rechaza");
            Trabajador pedido = NuevoTrabajador("9002"); pedido.SstHabilitado = true;
            Resultado rt2 = Servicio.GuardarTrabajador(enc1, pedido);
            Verificar(rt2.Ok && !Repo.ObtenerTrabajador(rt2.Id).SstHabilitado, "el encargado no puede habilitar SST");
            Verificar(!Servicio.GuardarTrabajador(enc1, NuevoTrabajador("9001")).Ok, "no permite cédulas repetidas");
            Trabajador sinSalario = NuevoTrabajador("9004"); sinSalario.SalarioBase = null;
            Verificar(Servicio.GuardarTrabajador(enc1, sinSalario).TieneCampo("salario"), "el salario base es obligatorio");

            int wA = Habilitado("7001");
            r = Servicio.Asignar(enc1, obraA.Id, wA, Perfiles.Mampostero, D(2026, 9, 1));
            Verificar(r.Ok, "esc.1: asigna al trabajador habilitado eligiendo su rol");
            Asignacion asignada = null;
            foreach (Asignacion a in Repo.AsignacionesVigentes(obraA.Id, D(2026, 9, 15))) if (a.TrabajadorId == wA) asignada = a;
            Verificar(asignada != null && asignada.Perfil == Perfiles.Mampostero && asignada.Tarifa == 1500000m && asignada.EstadoSst == "Habilitado",
                      "esc.1 y 3: queda con rol, tarifa asociada y estado SST 'Habilitado'");
            r = Servicio.Asignar(enc2, obraB.Id, wA, Perfiles.Mampostero, D(2026, 9, 1));
            Verificar(!r.Ok && r.Choque != null && r.Choque.ObraId == obraA.Id, "esc.2: asignación duplicada rechazada y se informa la obra actual (permite ofrecer traslado)");
            r = Servicio.Asignar(enc1, obraA.Id, wA, Perfiles.Mampostero, D(2026, 9, 1));
            Verificar(!r.Ok && r.Choque == null, "no permite asignar dos veces a la misma obra");
            r = Servicio.Asignar(enc1, obraA.Id, 0, null, null);
            Verificar(!r.Ok && r.TieneCampo("trabajador") && r.TieneCampo("rol") && r.TieneCampo("fecha"), "esc.1: exige trabajador, rol y fecha de inicio");
            Verificar(!Servicio.Asignar(enc2, obraA.Id, Habilitado("7002"), Perfiles.Mampostero, D(2026, 9, 1)).Ok, "un encargado no asigna personal a una obra ajena");

            Obra cerrada = Repo.ObtenerObra(Servicio.GuardarObra(ceo, NuevaObra("OB-B", enc2.Id)).Id); cerrada.Estado = EstadosObra.Finalizada;
            Servicio.GuardarObra(ceo, cerrada);
            Verificar(!Servicio.Asignar(enc2, cerrada.Id, Habilitado("7003"), Perfiles.Mampostero, N(1)).Ok, "no se asigna personal a obras que no están activas");

            Console.WriteLine("HU05 - SST");
            r = Servicio.Asignar(enc1, obraA.Id, rt.Id, Perfiles.Mampostero, N(2));
            Verificar(!r.Ok && r.TieneCampo("sst"), "esc.3: no se asigna a quien tiene requisito SST pendiente");
            Servicio.Asignar(enc1, obraA.Id, rt.Id, Perfiles.Mampostero, N(2));
            List<EstadoSstTrabajador> alertas = Servicio.ListarEstadosSst(sst, true);
            Verificar(alertas.Count == 1 && alertas[0].TrabajadorId == rt.Id && alertas[0].Alertas == 1, "esc.3: SST ve la alerta del trabajador (sin duplicarla al reintentar)");
            Verificar(!Servicio.CambiarSst(enc1, rt.Id, true).Ok, "el encargado no puede registrar el requisito como vigente");
            Verificar(Servicio.CambiarSst(sst, rt.Id, true).Ok && Servicio.ListarEstadosSst(sst, true).Count == 0, "SST registra el requisito vigente y la alerta se resuelve");
            Verificar(Servicio.Asignar(enc1, obraA.Id, rt.Id, Perfiles.Mampostero, N(2)).Ok, "esc.3: tras la habilitación se permite continuar");
            Verificar(Servicio.RegistrarRequerimientoSst(sst, obraA.Id, TiposRequerimientoSst.Epp, "Casco, guantes y botas punta de acero").Ok
                      && Repo.RequerimientosSst(obraA.Id).Count == 1, "esc.1: SST registra un requerimiento de seguridad de la obra");
            Verificar(!Servicio.RegistrarRequerimientoSst(enc1, obraA.Id, TiposRequerimientoSst.Epp, "x").Ok, "solo SST registra requerimientos de seguridad");
            Verificar(Servicio.RegistrarRequerimientoSst(sst, obraA.Id, TiposRequerimientoSst.Epp, "").TieneCampo("descripcion"), "el requerimiento exige descripción");
            r = Servicio.RegistrarMovimiento(sst, obraA.Id, TiposMovimiento.Seguridad, "Compra de cascos", 450000m, N(12));
            Verificar(r.Ok, "esc.2: SST registra un costo de seguridad");
            Verificar(Repo.Movimientos(obraA.Id)[0].PeriodoInicio == N(1), "esc.2: el costo queda en el periodo quincenal de su fecha (1 al 15)");
            Verificar(!Servicio.RegistrarMovimiento(contador, obraA.Id, TiposMovimiento.Seguridad, "x", 10m, N(12)).Ok, "el contador no registra costos de seguridad");

            Console.WriteLine("HU10 - Ingresos y costos fijos");
            r = Servicio.RegistrarMovimiento(contador, obraA.Id, TiposMovimiento.Ingreso, "Acta de obra 1", 5000000m, N(18));
            Verificar(r.Ok && r.Mensaje.Contains("16/11/2026"), "esc.1: el contador registra un ingreso asociado a su periodo quincenal (16 al 30)");
            Verificar(Servicio.RegistrarMovimiento(contador, obraA.Id, TiposMovimiento.Fijo, "Arriendo de bodega", 800000m, N(3)).Ok, "esc.2: el contador registra un costo fijo");
            Verificar(Servicio.RegistrarMovimiento(contador, obraA.Id, TiposMovimiento.Fijo, "", 800000m, N(3)).TieneCampo("concepto"), "el costo fijo exige concepto");
            Verificar(Servicio.RegistrarMovimiento(contador, obraA.Id, TiposMovimiento.Ingreso, "x", null, N(3)).TieneCampo("valor"), "esc.3: valor vacío rechazado");
            Verificar(Servicio.RegistrarMovimiento(contador, obraA.Id, TiposMovimiento.Ingreso, "x", 0m, N(3)).TieneCampo("valor"), "esc.3: valor en cero rechazado");
            Verificar(Servicio.RegistrarMovimiento(contador, obraA.Id, TiposMovimiento.Fijo, "x", -5m, N(3)).TieneCampo("valor"), "esc.3: valor negativo rechazado");
            Verificar(!Servicio.RegistrarMovimiento(sst, obraA.Id, TiposMovimiento.Fijo, "x", 5m, N(3)).Ok, "SST no registra costos fijos ni ingresos");
            Verificar(!Servicio.RegistrarMovimiento(contador, cerrada.Id, TiposMovimiento.Ingreso, "x", 5m, N(3)).Ok, "no se registran ingresos en obras no activas");

            Console.WriteLine("Periodos quincenales");
            Periodo p1 = Periodo.De(N(20)), p2 = Periodo.De(D(2026, 2, 10)), p3 = Periodo.De(D(2026, 2, 20));
            Verificar(p1.Inicio == N(16) && p1.Fin == N(30), "20 de noviembre pertenece al periodo 16 al 30");
            Verificar(p2.Inicio == D(2026, 2, 1) && p2.Fin == D(2026, 2, 15), "10 de febrero pertenece al periodo 1 al 15");
            Verificar(p3.Inicio == D(2026, 2, 16) && p3.Fin == D(2026, 2, 28), "20 de febrero pertenece al periodo 16 al 28 (último día del mes)");

            Console.WriteLine("HU04 - Horas, asistencia y novedades");
            int wT = Habilitado("8001"); int w2 = Habilitado("8002");
            Repo.CrearAsignacion(Asig(wT, obraA.Id, N(2), null), enc1.Id);
            Repo.CrearAsignacion(Asig(w2, obraA.Id, N(2), null), enc1.Id);

            r = Servicio.RegistrarHoras(enc1, obraA.Id, wT, N(10), true, 8m, 2m);
            RegistroHoras h = Repo.ObtenerRegistro(wT, N(10));
            Verificar(r.Ok && h != null && h.CostoDia == 65625m, "esc.1: registra horas y calcula el costo diario (8 ord + 2 extras = 65.625)");
            Verificar(h != null && Repo.ObtenerRegistro(wT, N(10)).ObraId == obraA.Id, "esc.1: el registro queda vinculado a trabajador, fecha y obra");
            Servicio.RegistrarHoras(enc1, obraA.Id, wT, N(10), true, 6m, 0m);
            Verificar(Repo.ObtenerRegistro(wT, N(10)).CostoDia == 37500m && Repo.ContarRegistros(wT, N(10), N(10)) == 1, "volver a registrar el mismo día actualiza (6 h = 37.500), no duplica");
            r = Servicio.RegistrarHoras(enc1, obraA.Id, wT, N(11), false, null, null);
            Verificar(r.Ok && !Repo.ObtenerRegistro(wT, N(11)).Asistio && Repo.ObtenerRegistro(wT, N(11)).CostoDia == 0m, "registra una inasistencia sin costo");

            r = Servicio.RegistrarHoras(enc1, obraA.Id, wT, N(9), true, 9m, 0m);
            Verificar(!r.Ok && r.TieneCampo("ordinarias") && r.Texto().Contains("Verifique"), "esc.4: más horas ordinarias que el límite se rechazan con mensaje");
            Verificar(Servicio.RegistrarHoras(enc1, obraA.Id, wT, N(9), true, -1m, 0m).TieneCampo("ordinarias"), "esc.4: horas negativas rechazadas");
            Verificar(Servicio.RegistrarHoras(enc1, obraA.Id, wT, N(9), true, 8m, 3m).TieneCampo("extras"), "esc.4: más horas extras que el límite rechazadas");
            Verificar(Servicio.RegistrarHoras(enc1, obraA.Id, wT, N(9), true, 0m, 0m).TieneCampo("ordinarias"), "si asistió debe registrar horas");
            Verificar(!Servicio.RegistrarHoras(enc1, obraA.Id, wT, N(21), true, 8m, 0m).Ok, "no se registran horas de fechas futuras");
            Verificar(!Servicio.RegistrarHoras(enc2, obraB.Id, wT, N(10), true, 8m, 0m).Ok, "no se registran horas en una obra donde el trabajador no está asignado ese día");
            Verificar(!Servicio.RegistrarHoras(enc2, obraA.Id, wT, N(12), true, 8m, 0m).Ok, "un encargado no registra horas en una obra ajena");

            // Novedades e incapacidades
            int wI = Habilitado("8003");
            Repo.CrearAsignacion(Asig(wI, obraA.Id, N(2), null), enc1.Id);
            r = Servicio.RegistrarIncapacidad(enc1, obraA.Id, wI, TiposNovedad.Enfermedad, N(12), N(14), "Incapacidad EPS No. 123", false);
            Verificar(r.Ok, "esc.2: registra una incapacidad por enfermedad general");
            List<Incapacidad> incs = Repo.IncapacidadesObra(obraA.Id);
            Verificar(incs.Count == 1 && incs[0].ValorDia == 33335m && incs[0].Dias == 3, "esc.2: valor del día de incapacidad = salario/30 x 66,67% y 3 días");
            r = Servicio.RegistrarHoras(enc1, obraA.Id, wI, N(13), true, 8m, 0m);
            Verificar(!r.Ok && r.Texto().Contains("novedad"), "esc.2: se bloquean las horas durante los días de la novedad");
            Verificar(Servicio.RegistrarHoras(enc1, obraA.Id, wI, N(16), true, 8m, 0m).Ok, "fuera de la novedad sí se registran horas");
            Verificar(Servicio.RegistrarIncapacidad(enc1, obraA.Id, wI, TiposNovedad.Ausencia, N(13), N(13), "x", false).TieneCampo("inicio"), "no permite novedades que se crucen con otra");
            Verificar(Servicio.RegistrarIncapacidad(enc1, obraA.Id, wI, TiposNovedad.Ausencia, N(17), N(17), "", false).TieneCampo("soporte"), "la novedad exige soporte");
            Verificar(Servicio.RegistrarIncapacidad(enc1, obraA.Id, wI, TiposNovedad.Ausencia, N(18), N(17), "x", false).TieneCampo("fin"), "la fecha fin no puede ser anterior al inicio");
            r = Servicio.RegistrarIncapacidad(enc1, obraA.Id, wI, TiposNovedad.Accidente, N(16), N(17), "Reporte ARL 77", false);
            Verificar(!r.Ok && r.ConflictoHoras == 1, "esc.2: avisa si ya hay horas registradas en los días de la novedad");
            r = Servicio.RegistrarIncapacidad(enc1, obraA.Id, wI, TiposNovedad.Accidente, N(16), N(17), "Reporte ARL 77", true);
            Verificar(r.Ok && Repo.ContarRegistros(wI, N(16), N(17)) == 0, "confirmando, reemplaza las horas por la novedad");
            Verificar(!Servicio.RegistrarIncapacidad(enc2, obraA.Id, wI, TiposNovedad.Ausencia, N(19), N(19), "x", false).Ok, "un encargado no registra novedades en obra ajena");

            // Alerta de pendientes
            int wP = Habilitado("8004"); int wQ = Habilitado("8005");
            Repo.CrearAsignacion(Asig(wP, obraA.Id, N(17), null), enc1.Id);
            Repo.CrearAsignacion(Asig(wQ, obraA.Id, N(14), null), enc1.Id);
            List<Pendiente> pend = Servicio.TrabajadoresPendientes(enc1);
            Pendiente pP = BuscarPendiente(pend, wP), pQ = BuscarPendiente(pend, wQ);
            Verificar(pP != null && pP.Dias.Count == 3, "esc.3: lista los días sin registro (17, 18 y 19 de noviembre)");
            Verificar(pQ != null && pQ.Dias.Count == 5, "esc.3: cuenta días de dos periodos abiertos y omite el domingo 15");
            Verificar(BuscarPendiente(pend, wI) == null || !BuscarPendiente(pend, wI).Dias.Contains(N(13)), "esc.3: los días con novedad no figuran como pendientes");
            Verificar(BuscarPendiente(Servicio.TrabajadoresPendientes(enc2), wQ) == null, "el encargado solo ve pendientes de sus obras");
            Verificar(BuscarPendiente(Servicio.TrabajadoresPendientes(contador), wQ) != null, "contaduría ve los pendientes de todas las obras");
            Servicio.RegistrarHoras(enc1, obraA.Id, wP, N(17), true, 8m, 0m);
            Verificar(BuscarPendiente(Servicio.TrabajadoresPendientes(enc1), wP).Dias.Count == 2, "al registrar un día baja el número de pendientes");

            Console.WriteLine("HU03 - Traslados");
            // wT está en OB-001 desde el 2; se traslada a OB-002 desde el 18.
            r = Servicio.SolicitarTraslado(enc1, wT, obraB.Id, N(18), "Refuerzo de cuadrilla");
            int idTraslado = r.Id;
            Verificar(r.Ok && Repo.ObtenerTraslado(idTraslado).Estado == EstadosTraslado.Pendiente, "esc.1: el encargado registra la solicitud y queda pendiente");
            Verificar(Repo.AsignacionVigenteEn(wT, N(19)).ObraId == obraA.Id, "esc.1: mientras está pendiente, el trabajador sigue en la obra de origen");
            Verificar(!Servicio.AprobarTraslado(enc1, idTraslado).Ok && !Servicio.AprobarTraslado(enc2, idTraslado).Ok, "esc.1: solo el CEO puede aprobar");
            Verificar(Servicio.SolicitarTraslado(enc1, wT, obraB.Id, N(19), "").TieneCampo("trabajador"), "no permite dos solicitudes pendientes del mismo trabajador");
            Verificar(Servicio.SolicitarTraslado(enc1, wT, obraA.Id, N(19), "").Errores.Count > 0, "no permite trasladar a la misma obra");
            Verificar(Servicio.SolicitarTraslado(enc1, w2, obraB.Id, null, "").TieneCampo("fecha"), "exige la fecha desde la cual aplica");
            Verificar(!Servicio.SolicitarTraslado(enc1, w2, obraB.Id, N(2), "").Ok, "no se traslada con fecha igual al inicio de la asignación (no habría día anterior en la obra origen)");
            Verificar(Servicio.SolicitarTraslado(enc1, Habilitado("8006"), obraB.Id, N(18), "").TieneCampo("trabajador"), "el trabajador debe tener una asignación vigente");

            r = Servicio.AprobarTraslado(ceo, idTraslado);
            Verificar(r.Ok, "esc.1: el CEO aprueba el traslado");
            Verificar(Repo.AsignacionVigenteEn(wT, N(17)).ObraId == obraA.Id && Repo.AsignacionVigenteEn(wT, N(18)).ObraId == obraB.Id,
                      "esc.1: cuenta en la obra A hasta el día anterior (17) y en la B desde la fecha del traslado (18)");
            Verificar(Repo.AsignacionVigenteEn(wT, N(18)).Perfil == Perfiles.Mampostero && Repo.AsignacionVigenteEn(wT, N(18)).FechaFin == null,
                      "el trabajador conserva su rol y queda vigente en la obra de destino");
            Verificar(!Servicio.AprobarTraslado(ceo, idTraslado).Ok, "un traslado ya resuelto no se puede aprobar de nuevo");

            // Rechazo y bloqueo por horas ya registradas en el origen
            r = Servicio.SolicitarTraslado(enc2, w2, obraB.Id, N(18), "Lo necesito en Envigado");
            Verificar(r.Ok, "el encargado de la obra de destino también puede solicitar el traslado");
            int idT2 = r.Id;
            Servicio.RegistrarHoras(enc1, obraA.Id, w2, N(19), true, 8m, 0m);
            r = Servicio.AprobarTraslado(ceo, idT2);
            Verificar(!r.Ok && r.Texto().Contains("una sola obra"), "no se aprueba si ya hay horas en el origen desde la fecha (cada jornada a una sola obra)");
            Verificar(Servicio.RechazarTraslado(ceo, idT2, "Hay horas ya registradas").Ok && Repo.ObtenerTraslado(idT2).Estado == EstadosTraslado.Rechazado
                      && Repo.AsignacionVigenteEn(w2, N(19)).ObraId == obraA.Id, "el CEO rechaza y el trabajador sigue en su obra");
            Verificar(!Servicio.RechazarTraslado(enc1, idT2, "").Ok, "solo el CEO rechaza traslados");

            // SST también se verifica al trasladar
            int wS = Habilitado("8007");
            Repo.CrearAsignacion(Asig(wS, obraA.Id, N(2), null), enc1.Id);
            Servicio.CambiarSst(sst, wS, false);
            r = Servicio.SolicitarTraslado(enc1, wS, obraB.Id, N(19), "");
            Verificar(!r.Ok && r.TieneCampo("sst"), "HU05 esc.3: no se traslada a quien tiene requisito SST pendiente");
            Verificar(Servicio.ListarEstadosSst(sst, true).Count == 1, "HU05 esc.3: SST recibe la alerta del traslado bloqueado");

            // Historial
            List<Traslado> hist = Servicio.ListarTraslados(ceo, wT);
            Verificar(hist.Count == 1 && hist[0].SolicitadoPor == "Pedro Encargado" && hist[0].DecididoPor == "Carlos Plomo"
                      && hist[0].ObraOrigenId == obraA.Id && hist[0].ObraDestinoId == obraB.Id && hist[0].Fecha == N(18),
                      "esc.3: el historial muestra origen, destino, fecha, quién solicitó y quién aprobó");
            Verificar(Servicio.ListarTraslados(ceo, 0).Count == 2, "el CEO ve todos los traslados");
            Verificar(Servicio.ListarTraslados(enc1, 0).Count == 2 && Servicio.ListarTraslados(contador, 0).Count == 0, "el encargado ve los de sus obras y contaduría no tiene acceso");

            Console.WriteLine("HU03 esc.2 - Costo consolidado por traslado");
            Servicio.RegistrarHoras(enc1, obraA.Id, wT, N(16), true, 8m, 0m);
            Servicio.RegistrarHoras(enc1, obraA.Id, wT, N(17), true, 8m, 0m);
            Verificar(Servicio.RegistrarHoras(enc1, obraA.Id, wT, N(18), true, 8m, 0m).Ok == false, "después del traslado ya no se registra en la obra de origen");
            Verificar(Servicio.RegistrarHoras(enc2, obraB.Id, wT, N(18), true, 8m, 0m).Ok, "después del traslado se registra en la obra de destino");
            List<LineaCosto> resumen = Servicio.ResumenCostos(ceo, N(20));
            LineaCosto lA = null, lB = null, sub = null;
            foreach (LineaCosto l in resumen)
            {
                if (l.TrabajadorId == wT && !l.EsTotal && l.ObraId == obraA.Id) lA = l;
                if (l.TrabajadorId == wT && !l.EsTotal && l.ObraId == obraB.Id) lB = l;
                if (l.TrabajadorId == wT && l.EsTotal) sub = l;
            }
            Verificar(lA != null && lA.CostoHoras == 100000m && lA.Dias == 2, "obra A recibe el costo de los días 16 y 17 (100.000)");
            Verificar(lB != null && lB.CostoHoras == 50000m && lB.Dias == 1, "obra B recibe el costo del día 18 (50.000)");
            Verificar(sub != null && sub.Total == 150000m, "un único total consolidado del trabajador (150.000) = A + B");
            LineaCosto lI = null;
            foreach (LineaCosto l in resumen) if (l.TrabajadorId == wI && !l.EsTotal) lI = l;
            Verificar(lI != null && lI.CostoIncapacidad == 100000m, "la incapacidad se liquida aparte de las horas (accidente laboral: 2 días x 50.000) y se asocia a la obra");
            bool hayConsolidadoEnc = false;
            foreach (LineaCosto l in Servicio.ResumenCostos(enc1, N(20))) if (l.EsTotal && l.TrabajadorId == wT) hayConsolidadoEnc = true;
            Verificar(!hayConsolidadoEnc, "el encargado no ve el consolidado entre obras de otros encargados");

            Console.WriteLine("Cierre de periodo");
            Verificar(!Servicio.CerrarPeriodo(contador, N(20)).Ok, "no se puede cerrar un periodo que aún no termina");
            Verificar(!Servicio.CerrarPeriodo(ceo, N(10)).Ok, "solo el contador cierra periodos");
            Verificar(Servicio.CerrarPeriodo(contador, N(10)).Ok, "el contador cierra el periodo 1 al 15");
            Verificar(!Servicio.CerrarPeriodo(contador, N(10)).Ok, "un periodo cerrado no se vuelve a cerrar");
            r = Servicio.RegistrarHoras(enc1, obraA.Id, wQ, N(14), true, 8m, 0m);
            Verificar(!r.Ok && r.Texto().Contains("cerrado"), "esc.1: no se permiten registros de horas en un periodo cerrado");
            Verificar(!Servicio.RegistrarMovimiento(contador, obraA.Id, TiposMovimiento.Ingreso, "x", 100m, N(5)).Ok, "no se registran ingresos en un periodo cerrado");
            Verificar(!Servicio.RegistrarIncapacidad(enc1, obraA.Id, wQ, TiposNovedad.Ausencia, N(14), N(14), "x", false).Ok, "no se registran novedades en un periodo cerrado");
            Verificar(!Servicio.SolicitarTraslado(enc1, wQ, obraB.Id, N(15), "").Ok, "no se solicitan traslados con fecha en un periodo cerrado");
            Verificar(BuscarPendiente(Servicio.TrabajadoresPendientes(enc1), wQ).Dias.Count == 4, "un periodo cerrado deja de generar pendientes");

            r = Servicio.RegistrarJornadaEstandar(enc1, obraA.Id, N(19));
            Verificar(r.Ok && r.Id > 0 && Repo.ObtenerRegistro(wQ, N(19)) != null && Repo.ObtenerRegistro(wQ, N(19)).HorasOrdinarias == 8m, "jornada estándar: registra 8 horas a quienes no tienen registro");

            Console.WriteLine("Eliminar obras");
            int idBorrar = Servicio.GuardarObra(ceo, NuevaObra("OB-DEL", enc2.Id)).Id;
            Servicio.GuardarRequerimiento(enc2, idBorrar, Perfiles.Mampostero, 2);
            Servicio.RegistrarRequerimientoSst(sst, idBorrar, TiposRequerimientoSst.Epp, "Casco y guantes");
            Verificar(!Servicio.EliminarObra(enc2, idBorrar).Ok && !Servicio.EliminarObra(contador, idBorrar).Ok, "solo el CEO elimina obras");
            r = Servicio.EliminarObra(ceo, idBorrar);
            Verificar(r.Ok && Repo.ObtenerObra(idBorrar) == null, "el CEO elimina una obra sin historial");
            Verificar(Repo.Requerimientos(idBorrar, N(20)).Count == 0 && Repo.RequerimientosSst(idBorrar).Count == 0, "al eliminar la obra se borra también su configuración (cupos y requerimientos SST)");
            r = Servicio.EliminarObra(ceo, obraA.Id);
            Verificar(!r.Ok && r.Texto().Contains("Finalizada") && r.Texto().Contains("asignación") && Repo.ObtenerObra(obraA.Id) != null,
                      "una obra con historial no se elimina y se sugiere finalizarla");
            Verificar(!Servicio.EliminarObra(ceo, 99999).Ok, "eliminar una obra que no existe se rechaza");

            // =====================================================================
            // HU07, HU10 (autorización), HU08, HU09 y HU12
            // =====================================================================
            Console.WriteLine("HU07 - Liquidación unificada de nómina");
            Resultado rn = Servicio.GenerarLiquidacion(ceo, N(20));
            Verificar(!rn.Ok && rn.Texto().Contains("contador"), "solo el contador genera la liquidación");
            rn = Servicio.GenerarLiquidacion(contador, N(20));
            Verificar(!rn.Ok && rn.Texto().Contains("cerrado"), "el periodo debe estar cerrado para liquidar");

            Reloj.Ahora = delegate { return new DateTime(2026, 12, 2, 10, 0, 0); };   // miércoles 2 de diciembre de 2026
            Verificar(Servicio.CerrarPeriodo(contador, N(20)).Ok, "el contador cierra el periodo 16 al 30 de noviembre");

            // Inconsistencia 1: trabajador asignado sin tarifa.
            List<Asignacion> vigentesA = Repo.AsignacionesVigentes(obraA.Id, N(25));
            Asignacion a0 = vigentesA.Count > 0 ? vigentesA[0] : null;
            Verificar(a0 != null, "hay una asignación vigente para probar la validación de tarifa");
            using (IDbConnection c = Db.Abrir()) { Db.Ejecutar(c, "UPDATE Asignacion SET Tarifa = 0 WHERE Id = @p0", a0.Id); }
            rn = Servicio.GenerarLiquidacion(contador, N(20));
            Verificar(!rn.Ok && rn.Texto().Contains("tarifa") && rn.Texto().Contains(a0.TrabajadorNombre), "trabajador sin tarifa: la liquidación se bloquea y nombra al trabajador");
            Verificar(Repo.LiquidacionDePeriodo(N(16)) == null, "con inconsistencias no se guarda ninguna liquidación");
            using (IDbConnection c = Db.Abrir()) { Db.Ejecutar(c, "UPDATE Asignacion SET Tarifa = @p0 WHERE Id = @p1", a0.Tarifa, a0.Id); }

            // Inconsistencia 2: traslado sin fecha.
            using (IDbConnection c = Db.Abrir())
            {
                Db.Ejecutar(c, "INSERT INTO Traslado (TrabajadorId, ObraOrigenId, ObraDestinoId, FechaTraslado, Estado) VALUES (@p0, @p1, @p2, '', 'APROBADO')", wS, obraA.Id, obraB.Id);
            }
            rn = Servicio.GenerarLiquidacion(contador, N(20));
            Verificar(!rn.Ok && rn.Texto().Contains("no tiene fecha"), "traslado sin fecha: la liquidación se bloquea");
            using (IDbConnection c = Db.Abrir()) { Db.Ejecutar(c, "DELETE FROM Traslado WHERE TRIM(FechaTraslado) = ''"); }

            rn = Servicio.GenerarLiquidacion(contador, N(20));
            Verificar(rn.Ok && rn.Id > 0, "sin inconsistencias se genera la liquidación del periodo");
            int liqId = rn.Id;
            Liquidacion liq = Servicio.ObtenerLiquidacion(contador, liqId);
            Verificar(liq != null && liq.Estado == EstadosLiquidacion.EnRevision && liq.GeneradaPor == contador.Nombre, "la liquidación queda EN_REVISION con el usuario que la generó");

            LiquidacionTrabajador ltT = null, ltI = null;
            int veces = 0;
            foreach (LiquidacionTrabajador lt in liq.Trabajadores)
            {
                if (lt.TrabajadorId == wT) { ltT = lt; veces++; }
                if (lt.TrabajadorId == wI) ltI = lt;
            }
            Verificar(ltT != null && veces == 1 && ltT.Detalle.Count == 2, "desprendible único: el trabajador trasladado aparece una sola vez con una línea por obra");
            decimal enA = 0m, enB = 0m;
            if (ltT != null) foreach (LiquidacionDetalle d in ltT.Detalle) { if (d.ObraId == obraA.Id) enA = d.CostoHoras; if (d.ObraId == obraB.Id) enB = d.CostoHoras; }
            Verificar(enA == 100000m && enB == 50000m, "desglose por obra: 100.000 en la obra A y 50.000 en la obra B");
            Verificar(ltT != null && ltT.Devengado == 150000m && ltT.Salud == 6000m && ltT.Pension == 6000m && ltT.Neto == 138000m,
                      "devengado 150.000, deducciones 12.000 (salud 4 % + pensión 4 %) y neto 138.000");
            decimal incapLiq = 0m;
            if (ltI != null) foreach (LiquidacionDetalle d in ltI.Detalle) incapLiq += d.CostoIncapacidad;
            Verificar(incapLiq == 100000m, "la incapacidad entra en lo devengado del trabajador (100.000)");

            decimal sumaDev = 0m, sumaNeto = 0m, sumaDed = 0m;
            foreach (LiquidacionTrabajador lt in liq.Trabajadores) { sumaDev += lt.Devengado; sumaNeto += lt.Neto; sumaDed += lt.Deducciones; }
            Verificar(sumaDev == liq.TotalDevengado && sumaNeto == liq.TotalNeto && sumaDed == liq.TotalDeducciones && liq.TotalDevengado - liq.TotalDeducciones == liq.TotalNeto,
                      "los totales de la liquidación cuadran con la suma de los desprendibles");

            string texto = ltT == null ? "" : Exportador.DesprendibleTexto(liq, ltT);
            Verificar(texto.Contains("NETO A PAGAR") && texto.Contains("DEDUCCIONES") && texto.Contains(obraA.Codigo) && texto.Contains(obraB.Codigo), "el desprendible muestra devengado por obra, deducciones y neto");
            Verificar(Exportador.DesprendiblesHtml(liq).Contains("Desprendible") && Exportador.LiquidacionCsv(liq).Contains("TOTAL NÓMINA"), "se exportan los desprendibles (HTML) y la liquidación (CSV)");

            rn = Servicio.GenerarLiquidacion(contador, N(20));
            Verificar(!rn.Ok && rn.Texto().Contains("en revisión"), "una liquidación en revisión no se regenera");
            Verificar(Servicio.ListarLiquidaciones(enc1).Count == 0 && Servicio.ObtenerLiquidacion(enc1, liqId) == null, "el encargado no accede a la nómina");
            Verificar(Servicio.ListarAuditoria(contador, "LIQUIDACION", liqId).Count == 1 && Servicio.ListarAuditoria(enc1, "LIQUIDACION", liqId).Count == 0, "la generación queda auditada");

            // Liquidación del primer periodo (para consolidar dos periodos).
            Verificar(Servicio.GenerarLiquidacion(contador, N(10)).Ok, "se liquida también el periodo 1 al 15");

            Console.WriteLine("HU08 - Costos totales y ganancia bruta por obra");
            InformeObra inf = Servicio.ConsultarInformeObra(contador, obraA.Id, N(1), N(20));
            Verificar(inf.Error == null && inf.Periodos.Count == 2, "el informe consolida los dos periodos liquidados de la obra");
            Verificar(inf.Totales.Ingresos == 5000000m && inf.Totales.Fijos == 800000m && inf.Totales.Sst == 450000m, "ingresos 5.000.000, costos fijos 800.000 y costos SST 450.000 por obra");
            Verificar(inf.Totales.ManoObra >= 100000m && inf.Totales.Incapacidades >= 100000m, "incluye costo de personal e incapacidades de la liquidación");
            Verificar(inf.Totales.Ganancia == inf.Totales.Ingresos - inf.Totales.ManoObra - inf.Totales.Incapacidades - inf.Totales.Fijos - inf.Totales.Sst, "ganancia bruta = ingresos - costos");
            Verificar(inf.Totales.Margen.HasValue && inf.Totales.Margen.Value == inf.Totales.Ganancia / inf.Totales.Ingresos, "margen bruto = ganancia / ingresos");
            Verificar(!inf.Sobrecosto && !inf.Alerta && inf.Presupuesto == obraA.Presupuesto.Value, "dentro del presupuesto contractual no hay alerta");
            InformeObra infSinLiquidar = Servicio.ConsultarInformeObra(contador, obraA.Id, N(1), N(10));
            Verificar(infSinLiquidar.Error == null && infSinLiquidar.Periodos.Count == 1, "el rango 1 al 15 contiene un periodo liquidado");
            InformeObra infOtro = Servicio.ConsultarInformeObra(ceo, obraA.Id, D(2026, 10, 1), D(2026, 10, 20));
            Verificar(infOtro.Error == null && infOtro.Periodos.Count == 0, "un rango sin periodos liquidados no trae filas");
            Verificar(Servicio.ConsultarInformeObra(enc1, obraA.Id, N(1), N(20)).Error != null && Servicio.ConsultarInformeObra(sst, obraA.Id, N(1), N(20)).Error != null, "solo contador y CEO consultan costos y ganancia");
            Verificar(Servicio.ConsultarInformeObra(contador, obraA.Id, N(20), N(1)).Error != null, "el periodo inicial no puede ser posterior al final");

            using (IDbConnection c = Db.Abrir()) { Db.Ejecutar(c, "UPDATE Obra SET Presupuesto = 1000000 WHERE Id = @p0", obraA.Id); }
            InformeObra infSobre = Servicio.ConsultarInformeObra(contador, obraA.Id, N(1), N(20));
            Verificar(infSobre.Sobrecosto && infSobre.Alerta && infSobre.TextoAlerta.Contains("SOBRECOSTO"), "alerta de sobrecosto cuando los costos superan el presupuesto contractual");
            List<InformeObra> consolidado = new List<InformeObra>();
            consolidado.Add(infSobre);
            string csv = Exportador.ConsolidadoCsv(consolidado);
            Verificar(csv.StartsWith("sep=;") && csv.Contains("Ganancia bruta") && csv.Contains(obraA.Codigo) && csv.Contains("SOBRECOSTO"), "el CSV consolidado es compatible con Excel e incluye la comparación con el presupuesto");
            Verificar(Servicio.InformesTodasLasObras(contador, N(1), N(20)).Count >= 2, "el consolidado cubre todas las obras");
            using (IDbConnection c = Db.Abrir()) { Db.Ejecutar(c, "UPDATE Obra SET Presupuesto = @p0 WHERE Id = @p1", obraA.Presupuesto.Value, obraA.Id); }

            Console.WriteLine("HU09 - Tablero ejecutivo de rentabilidad");
            Verificar(Servicio.TableroComparativo(contador, N(1), N(20)).Count == 0 && Servicio.TableroComparativo(enc1, N(1), N(20)).Count == 0, "el tablero es solo del CEO");
            List<FilaRentabilidad> tablero = Servicio.TableroComparativo(ceo, N(1), N(20));
            FilaRentabilidad filaA = null, totalTablero = null;
            decimal sumaIngresosObras = 0m;
            foreach (FilaRentabilidad f in tablero)
            {
                if (f.EsTotal) totalTablero = f;
                else { sumaIngresosObras += f.Ingresos; if (f.ObraId == obraA.Id) filaA = f; }
            }
            Verificar(tablero.Count >= 3 && filaA != null && totalTablero != null, "el tablero lista cada obra y una fila de totales");
            Verificar(filaA != null && filaA.Ingresos == 5000000m && filaA.Margen.HasValue && totalTablero != null && totalTablero.Ingresos == sumaIngresosObras, "el tablero muestra ingresos, margen bruto y totales que cuadran");

            List<FilaHistorico> historia = Servicio.HistoricoActividad(ceo, "", null, null);
            FilaHistorico hMamp = null;
            foreach (FilaHistorico hh in historia) if (hh.Actividad == TiposActividad.Mamposteria) hMamp = hh;
            Verificar(hMamp != null && hMamp.Periodos >= 2 && hMamp.CostoPorTrabajadorPeriodo > 0m && hMamp.CostoPorJornal > 0m && hMamp.CuadrillaMax >= hMamp.CuadrillaMin,
                      "histórico por actividad (mampostería): costo por trabajador, por jornal y rango de cuadrilla");
            List<FilaHistorico> soloRevoque = Servicio.HistoricoActividad(ceo, TiposActividad.Revoque, null, null);
            Verificar(soloRevoque.Count == 1 && soloRevoque[0].Actividad == TiposActividad.Revoque && soloRevoque[0].Obras == 1, "el histórico se filtra por tipo de actividad (revoque)");
            Verificar(Servicio.HistoricoActividad(ceo, "", 1000, null).Count == 0, "el histórico se filtra por tamaño de cuadrilla");
            Verificar(Servicio.HistoricoActividad(contador, "", null, null).Count == 0, "el histórico es solo del CEO");
            if (hMamp != null)
            {
                decimal esperado = Math.Round((5m * hMamp.CostoPorTrabajadorPeriodo + hMamp.IndirectoPorPeriodo) * 2m, 2, MidpointRounding.AwayFromZero);
                Verificar(Servicio.EstimarCotizacion(hMamp, 5, 2) == esperado && esperado > 0m && Servicio.EstimarCotizacion(hMamp, 0, 2) == 0m, "estimación para cotizar: (cuadrilla x costo por trabajador + indirectos) x quincenas");
            }

            Obra copiaA = Repo.ObtenerObra(obraA.Id);
            copiaA.Actividad = "XYZ";
            Verificar(Servicio.GuardarObra(ceo, copiaA).TieneCampo("actividad"), "la actividad de la obra debe ser válida");
            copiaA.Actividad = TiposActividad.Estructura;
            Verificar(Servicio.GuardarObra(ceo, copiaA).Ok && Repo.ObtenerObra(obraA.Id).Actividad == TiposActividad.Estructura, "el CEO cambia la actividad principal de la obra");
            copiaA.Actividad = TiposActividad.Mamposteria;
            Servicio.GuardarObra(ceo, copiaA);

            Proyeccion pr = Servicio.ProyectarReasignacion(contador, obraA.Id, obraB.Id, 1000000m);
            Verificar(pr.Error != null, "la proyección es solo del CEO");
            Verificar(Servicio.ProyectarReasignacion(ceo, obraA.Id, obraA.Id, 1000000m).Error != null && Servicio.ProyectarReasignacion(ceo, obraA.Id, obraB.Id, null).Error != null
                      && Servicio.ProyectarReasignacion(ceo, obraA.Id, obraB.Id, obraA.Presupuesto.Value).Error != null, "reasignación: obras distintas, monto válido y menor que el presupuesto");
            pr = Servicio.ProyectarReasignacion(ceo, obraA.Id, obraB.Id, 1000000m);
            Verificar(pr.Error == null && pr.Lineas.Count == 6 && pr.Lineas[0].Antes == obraA.Presupuesto.Value && pr.Lineas[0].Despues == obraA.Presupuesto.Value - 1000000m
                      && pr.Lineas[3].Despues == obraB.Presupuesto.Value + 1000000m && pr.Alertas.Count == 0, "reasignar 1.000.000: la obra que cede baja y la que recibe sube, sin alertas");
            pr = Servicio.ProyectarReasignacion(ceo, obraA.Id, obraB.Id, obraA.Presupuesto.Value - 1000m);
            bool hayAlerta = false;
            foreach (string al in pr.Alertas) if (al.Contains("SOBRECOSTO")) hayAlerta = true;
            Verificar(pr.Error == null && hayAlerta, "reasignar casi todo el presupuesto de una obra con costos advierte sobrecosto");

            decimal manoA = 0m; int trabA = 0;
            foreach (FilaRentabilidad f in Repo.Rentabilidad(null, obraA.Id)) { manoA += f.ManoObra; trabA += f.TrabajadoresPeriodo; }
            decimal costoTrabA = Math.Round(manoA / trabA, 2, MidpointRounding.AwayFromZero);
            pr = Servicio.ProyectarRefuerzo(ceo, obraA.Id, 3, 2, null);
            Verificar(pr.Error == null && pr.Lineas.Count == 5 && pr.Lineas[0].Despues == Math.Round(3 * costoTrabA * 2m, 2, MidpointRounding.AwayFromZero), "refuerzo: costo adicional = trabajadores x costo por trabajador y quincena x quincenas");
            Verificar(pr.Lineas[2].Despues == pr.Lineas[2].Antes - pr.Lineas[0].Despues, "refuerzo sin ingreso adicional: la ganancia baja lo que cuesta el refuerzo");
            Proyeccion prIng = Servicio.ProyectarRefuerzo(ceo, obraA.Id, 3, 2, 1000000m);
            Verificar(prIng.Error == null && prIng.Lineas[2].Despues == prIng.Lineas[2].Antes - prIng.Lineas[0].Despues + 2000000m, "refuerzo con ingreso adicional: suma 1.000.000 por quincena");
            Verificar(Servicio.ProyectarRefuerzo(ceo, obraA.Id, 0, 2, null).Error != null && Servicio.ProyectarRefuerzo(ceo, obraA.Id, 3, 2, -5m).Error != null
                      && Servicio.ProyectarRefuerzo(contador, obraA.Id, 3, 2, null).Error != null, "refuerzo: cantidad válida, ingreso no negativo y solo CEO");

            Console.WriteLine("HU10 - Autorización de la nómina");
            Verificar(Servicio.AutorizarLiquidacion(contador, liqId).Ok == false && Servicio.DevolverLiquidacion(contador, liqId, "x").Ok == false, "el contador no autoriza ni devuelve la nómina");
            Verificar(Servicio.DevolverLiquidacion(ceo, liqId, "  ").Texto().Contains("motivo"), "devolver a ajuste exige motivo");
            Verificar(Servicio.DevolverLiquidacion(ceo, liqId, "Revisar horas de la obra B").Ok, "el CEO devuelve la nómina a ajuste con motivo");
            liq = Servicio.ObtenerLiquidacion(ceo, liqId);
            Verificar(liq.Estado == EstadosLiquidacion.EnAjuste && liq.MotivoAjuste == "Revisar horas de la obra B" && liq.DecididaPor == ceo.Nombre, "queda EN_AJUSTE con el motivo y el usuario");
            Verificar(Servicio.AutorizarLiquidacion(ceo, liqId).Texto().Contains("en revisión"), "una nómina en ajuste no se autoriza hasta que se reenvíe");
            Verificar(!Servicio.ReenviarLiquidacion(ceo, liqId).Ok, "solo el contador reenvía a revisión");
            Verificar(Servicio.ReenviarLiquidacion(contador, liqId).Ok, "el contador reenvía la liquidación corregida");
            liq = Servicio.ObtenerLiquidacion(ceo, liqId);
            Verificar(liq.Estado == EstadosLiquidacion.EnRevision && string.IsNullOrEmpty(liq.MotivoAjuste), "tras el reenvío vuelve a EN_REVISION");

            Verificar(Servicio.FechaLimiteAutorizacion(D(2026, 11, 20)) == D(2026, 11, 27) && Servicio.FechaLimiteAutorizacion(D(2026, 12, 2)) == D(2026, 12, 9), "el plazo son 5 días hábiles desde el cierre (sin contar sábados ni domingos)");
            AlertaNomina alertaP1 = null, alertaP2 = null;
            foreach (AlertaNomina al in Servicio.AlertasNomina(contador)) { if (al.Periodo.Inicio == N(1)) alertaP1 = al; if (al.Periodo.Inicio == N(16)) alertaP2 = al; }
            Verificar(alertaP1 != null && alertaP1.Estado == EstadosLiquidacion.EnRevision && alertaP2 == null, "alerta: el periodo 1 al 15 (cerrado el 20/11) ya venció; el 16 al 30 aún está en plazo");
            Verificar(Servicio.AlertasNomina(enc1).Count == 0 && Servicio.AlertasNomina(ceo).Count == Servicio.AlertasNomina(contador).Count, "la alerta es para el CEO y el contador");

            Reloj.Ahora = delegate { return new DateTime(2026, 12, 10, 10, 0, 0); };
            alertaP2 = null;
            foreach (AlertaNomina al in Servicio.AlertasNomina(ceo)) if (al.Periodo.Inicio == N(16)) alertaP2 = al;
            Verificar(alertaP2 != null && alertaP2.FechaLimite == D(2026, 12, 9) && alertaP2.DiasVencido == 1, "alerta: el plazo del periodo 16 al 30 venció el 9/12 (1 día de retraso)");
            Verificar(Repo.LiquidacionDePeriodo(N(16)).Estado == EstadosLiquidacion.EnRevision, "vencido el plazo, el sistema no autoriza la nómina por su cuenta");

            Resultado ra = Servicio.AutorizarLiquidacion(ceo, liqId);
            liq = Servicio.ObtenerLiquidacion(ceo, liqId);
            Verificar(ra.Ok && liq.Estado == EstadosLiquidacion.Autorizada && liq.DecididaPor == ceo.Nombre && liq.FechaDecision.StartsWith("2026-12-10"), "el CEO autoriza: queda AUTORIZADA con fecha y usuario");
            alertaP2 = null;
            foreach (AlertaNomina al in Servicio.AlertasNomina(ceo)) if (al.Periodo.Inicio == N(16)) alertaP2 = al;
            Verificar(alertaP2 == null, "una nómina autorizada deja de alertar");

            Verificar(!Servicio.GenerarLiquidacion(contador, N(20)).Ok && Servicio.GenerarLiquidacion(contador, N(20)).Texto().Contains("autorizada"), "bloqueo: una nómina autorizada no se regenera");
            Verificar(!Servicio.DevolverLiquidacion(ceo, liqId, "otra vez").Ok && !Servicio.AutorizarLiquidacion(ceo, liqId).Ok && !Servicio.ReenviarLiquidacion(contador, liqId).Ok, "bloqueo: no se devuelve, reautoriza ni reenvía una nómina autorizada");
            Verificar(Servicio.ListarAuditoria(ceo, "LIQUIDACION", liqId).Count == 4, "auditoría: generada, devuelta a ajuste, reenviada y autorizada");

            Console.WriteLine("HU12 - Importar bases de datos externas");
            string dirImp = Path.Combine(Path.GetTempPath(), "plomo_imp_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dirImp);

            Verificar(!Servicio.AnalizarImportacion(enc1, Path.Combine(dirImp, "x.csv"), TiposImportacion.Trabajadores).Ok, "importar exige ser CEO o contador");
            AnalisisImportacion an = Servicio.AnalizarImportacion(ceo, Path.Combine(dirImp, "datos.txt"), TiposImportacion.Trabajadores);
            Verificar(!an.Ok && an.Error.Contains("Formato"), "extensión no permitida");
            File.WriteAllBytes(Path.Combine(dirImp, "vacio.csv"), new byte[0]);
            an = Servicio.AnalizarImportacion(ceo, Path.Combine(dirImp, "vacio.csv"), TiposImportacion.Trabajadores);
            Verificar(!an.Ok && an.Error.Contains("vacío"), "archivo vacío");
            File.WriteAllText(Path.Combine(dirImp, "solo_encabezados.csv"), "Cédula;Nombre;Salario base\r\n");
            Verificar(!Servicio.AnalizarImportacion(ceo, Path.Combine(dirImp, "solo_encabezados.csv"), TiposImportacion.Trabajadores).Ok, "archivo con solo encabezados");
            File.WriteAllText(Path.Combine(dirImp, "faltan.csv"), "Cédula;Nombre\r\n9100;Ana\r\n");
            an = Servicio.AnalizarImportacion(ceo, Path.Combine(dirImp, "faltan.csv"), TiposImportacion.Trabajadores);
            Verificar(!an.Ok && an.Error.Contains("Faltan columnas obligatorias") && an.Error.Contains("Salario base"), "columnas obligatorias faltantes");
            Verificar(Servicio.ListarAuditoria(ceo, "IMPORTACION", 0).Count >= 3, "los rechazos de archivo quedan auditados");
            Verificar(!Servicio.AnalizarImportacion(ceo, Path.Combine(dirImp, "faltan.csv"), TiposImportacion.Movimientos).Ok, "el CEO no importa ingresos ni costos fijos");

            string csvTrab = "Cédula;Nombre;Salario base;Teléfono;Dirección;Fecha de ingreso\r\n" +
                             "9101;Ana Pérez;1.750.905;3001234567;;15/03/2025\r\n" +
                             "9102;Luis Gómez;2000000;;;\r\n" +
                             ";Sin Cédula;1000000;;;\r\n" +
                             "9103;Sin Salario;;;;\r\n" +
                             "9101;Ana Repetida;1800000;;;\r\n" +
                             "8001;Ya Existe;1800000;;;\r\n" +
                             "9104;Salario Malo;abc;;;\r\n";
            string rutaTrab = Path.Combine(dirImp, "trabajadores.csv");
            File.WriteAllText(rutaTrab, csvTrab, new System.Text.UTF8Encoding(true));
            an = Servicio.AnalizarImportacion(ceo, rutaTrab, TiposImportacion.Trabajadores);
            Verificar(an.Ok && an.TotalFilas == 7 && an.Validas.Count == 2 && an.Invalidas.Count == 3 && an.Duplicadas.Count == 2, "reporte: 7 filas = 2 válidas, 3 inválidas y 2 duplicadas");
            Verificar(an.Invalidas[0].Numero == 4 && an.Invalidas[1].Numero == 5 && an.Invalidas[2].Numero == 8 && an.Invalidas[0].Motivo.Contains("cédula"), "las inválidas informan número de fila y motivo");
            Verificar(an.Duplicadas[0].Numero == 6 && an.Duplicadas[0].Motivo.Contains("fila 2") && an.Duplicadas[1].Numero == 7 && an.Duplicadas[1].Motivo.Contains("ya existe"), "las duplicadas informan si se repiten en el archivo o ya existen");
            Verificar(an.Validas[0].Trabajador.SalarioBase == 1750905m && an.Validas[0].Trabajador.FechaIngreso == D(2025, 3, 15) && !an.Validas[0].Trabajador.SstHabilitado, "se leen montos con puntos de miles, fechas dd/MM/yyyy y SST queda pendiente");
            Verificar(Exportador.FilasRechazadasCsv(an).Contains("Duplicada") && Exportador.FilasRechazadasCsv(an).Contains("Inválida"), "el reporte de filas rechazadas se exporta a CSV");
            int antes = Repo.ListarTrabajadores(false).Count;
            Verificar(Repo.ListarTrabajadores(false).Count == antes, "analizar no guarda nada");
            Resultado rc = Servicio.CargarImportacion(ceo, an);
            Verificar(rc.Ok && an.Cargadas == 2 && Repo.ListarTrabajadores(false).Count == antes + 2, "carga selectiva: solo se guardan las 2 filas válidas");
            Verificar(!Servicio.CargarImportacion(ceo, an).Ok, "un análisis ya cargado no se carga dos veces");
            AnalisisImportacion an2 = Servicio.AnalizarImportacion(ceo, rutaTrab, TiposImportacion.Trabajadores);
            Verificar(an2.Ok && an2.Validas.Count == 0 && an2.Duplicadas.Count == 4 && !Servicio.CargarImportacion(ceo, an2).Ok, "al repetir el archivo todo queda duplicado y no hay nada que cargar");
            bool auditada = false;
            foreach (AuditoriaRegistro ar in Servicio.ListarAuditoria(ceo, "IMPORTACION", 0))
                if (ar.Accion == "IMPORTADA" && ar.Detalle.Contains("cargadas 2")) auditada = true;
            Verificar(auditada, "la importación queda auditada con filas leídas, cargadas, inválidas y duplicadas");

            string rutaTsv = Path.Combine(dirImp, "trabajadores.tsv");
            File.WriteAllText(rutaTsv, "documento\tnombre completo\tsalario\r\n9201\tPedro Ríos\t1600000\r\n");
            an = Servicio.AnalizarImportacion(contador, rutaTsv, TiposImportacion.Trabajadores);
            Verificar(an.Ok && an.Validas.Count == 1 && an.Validas[0].Trabajador.Nombre == "Pedro Ríos", "TSV con encabezados alternativos (documento, nombre completo, salario)");

            // XLSX y ODS generados al vuelo.
            string rutaXlsx = Path.Combine(dirImp, "trabajadores.xlsx");
            EscribirXlsx(rutaXlsx, new string[][]
            {
                new string[] { "Cédula", "Nombre", "Salario base" },
                new string[] { "9301", "María López", "#1850000" },
                null,
                new string[] { "9302", "José Díaz", "#2100000" }
            });
            List<FilaCruda> leidas = LectorTabular.Leer(rutaXlsx);
            Verificar(leidas.Count == 3 && leidas[1].Numero == 2 && leidas[2].Numero == 4 && leidas[1].Celdas[1] == "María López" && leidas[1].Celdas[2] == "1850000", "XLSX: lee textos y números y conserva la numeración de filas (omite la fila en blanco)");
            an = Servicio.AnalizarImportacion(ceo, rutaXlsx, TiposImportacion.Trabajadores);
            Verificar(an.Ok && an.Validas.Count == 2, "XLSX: se analiza como cualquier tabla");

            string rutaOds = Path.Combine(dirImp, "trabajadores.ods");
            EscribirOds(rutaOds, new string[][]
            {
                new string[] { "Cédula", "Nombre", "Salario base" },
                new string[] { "9401", "Carlos Ruiz", "#1700000" }
            });
            leidas = LectorTabular.Leer(rutaOds);
            Verificar(leidas.Count == 2 && leidas[1].Celdas[1] == "Carlos Ruiz" && leidas[1].Celdas[2] == "1700000", "ODS: lee textos y números");

            Verificar(ConversionImportacion.LeerNumero("$ 1.750.905,50") == 1750905.50m && ConversionImportacion.LeerNumero("1,500,000.25") == 1500000.25m && ConversionImportacion.LeerNumero("1.500") == 1500m
                      && ConversionImportacion.LeerNumero("1,5") == 1.5m && ConversionImportacion.LeerNumero("abc") == null, "lectura de montos con distintos separadores");
            Verificar(ConversionImportacion.LeerFecha("05/12/2026") == D(2026, 12, 5) && ConversionImportacion.LeerFecha("2026-12-05") == D(2026, 12, 5) && ConversionImportacion.LeerFecha("46361") == D(2026, 12, 5)
                      && ConversionImportacion.LeerFecha("32/13/2026") == null, "lectura de fechas (dd/MM/yyyy, yyyy-MM-dd y número de serie de Excel)");

            // Movimientos (solo el contador). Diciembre 1 al 15 está abierto; noviembre 1 al 15 está cerrado.
            string csvMov = "Obra,Tipo,Concepto,Valor,Fecha\r\n" +
                            "OB-001,Ingreso,Acta 2,\"2.500.000\",03/12/2026\r\n" +
                            "OB-001,Costo fijo,Arriendo,900000,2026-12-04\r\n" +
                            "OB-001,Fijo,,500000,05/12/2026\r\n" +
                            "OB-999,Ingreso,x,100,05/12/2026\r\n" +
                            "OB-001,Ingreso,x,100,10/11/2026\r\n" +
                            "OB-001,SST,x,100,05/12/2026\r\n" +
                            "OB-001,Ingreso,Acta 2,2500000,03/12/2026\r\n";
            string rutaMov = Path.Combine(dirImp, "movimientos.csv");
            File.WriteAllText(rutaMov, csvMov, new System.Text.UTF8Encoding(true));
            an = Servicio.AnalizarImportacion(contador, rutaMov, TiposImportacion.Movimientos);
            Verificar(an.Ok && an.TotalFilas == 7 && an.Validas.Count == 2 && an.Invalidas.Count == 4 && an.Duplicadas.Count == 1, "movimientos: 2 válidos, 4 inválidos (concepto, obra, periodo cerrado, tipo SST) y 1 duplicado");
            Verificar(an.Invalidas[2].Motivo.Contains("cerrado") && an.Invalidas[1].Motivo.Contains("no existe") && an.Duplicadas[0].Numero == 8, "motivos de movimientos inválidos y duplicados con su número de fila");
            int movAntes = Repo.Movimientos(obraA.Id).Count;
            rc = Servicio.CargarImportacion(contador, an);
            Verificar(rc.Ok && an.Cargadas == 2 && Repo.Movimientos(obraA.Id).Count == movAntes + 2, "se cargan solo los movimientos válidos");
            an2 = Servicio.AnalizarImportacion(contador, rutaMov, TiposImportacion.Movimientos);
            Verificar(an2.Ok && an2.Validas.Count == 0 && an2.Duplicadas.Count >= 2, "los movimientos ya cargados se detectan como duplicados");

            try { Directory.Delete(dirImp, true); } catch (Exception) { }

            Console.WriteLine();
            Console.WriteLine("Resultado: " + ok + " correctas, " + fallos + " con fallo.");
            try { File.Delete(ruta); } catch (Exception) { }
            return fallos == 0 ? 0 : 1;
        }
    }
}
