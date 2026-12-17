using System;
using System.Collections.Generic;

namespace PlomoApp
{
    /// <summary>HU08: costos y ganancia bruta por obra. HU09: tablero ejecutivo, histórico para cotizar y proyecciones.</summary>
    public static partial class Servicio
    {
        static decimal Redondear(decimal v)
        {
            return Math.Round(v, 2, MidpointRounding.AwayFromZero);
        }

        static FilaRentabilidad Sumar(IEnumerable<FilaRentabilidad> filas)
        {
            FilaRentabilidad t = new FilaRentabilidad();
            t.EsTotal = true;
            t.Codigo = "TOTAL";
            t.Nombre = "";
            foreach (FilaRentabilidad f in filas)
            {
                t.Ingresos += f.Ingresos; t.ManoObra += f.ManoObra; t.Incapacidades += f.Incapacidades;
                t.Fijos += f.Fijos; t.Sst += f.Sst; t.Periodos += f.Periodos;
                t.TrabajadoresPeriodo += f.TrabajadoresPeriodo; t.DiasTrabajados += f.DiasTrabajados;
                t.Presupuesto += f.Presupuesto; t.CostoAcumulado += f.CostoAcumulado;
                t.PersonalAsignado += f.PersonalAsignado; t.PersonalRequerido += f.PersonalRequerido;
            }
            return t;
        }

        static DateTime? InicioDePeriodo(DateTime? fecha)
        {
            if (!fecha.HasValue) return null;
            return Periodo.De(fecha.Value.Date).Inicio;
        }

        // ---------- HU08: costos totales y ganancia bruta por obra ----------

        /// <summary>
        /// Consolida una obra por periodo liquidado dentro del rango (los periodos se eligen con cualquier fecha que los contenga)
        /// y la compara con su presupuesto contractual usando los costos acumulados de todos los periodos liquidados hasta el final del rango.
        /// </summary>
        public static InformeObra ConsultarInformeObra(Usuario u, int obraId, DateTime? desde, DateTime? hasta)
        {
            InformeObra inf = new InformeObra();
            if (!EsContadorOCeo(u))
            {
                inf.Error = "Solo el contador y el CEO / Contratista consultan los costos y la ganancia por obra.";
                return inf;
            }
            Obra obra = obraId > 0 ? Repo.ObtenerObra(obraId) : null;
            if (obra == null) { inf.Error = "Seleccione la obra."; return inf; }

            DateTime? ini = InicioDePeriodo(desde);
            DateTime? fin = InicioDePeriodo(hasta);
            if (ini.HasValue && fin.HasValue && ini.Value > fin.Value)
            {
                inf.Error = "El periodo inicial no puede ser posterior al final.";
                return inf;
            }

            inf.Obra = obra;
            List<FilaRentabilidad> todas = Repo.Rentabilidad(fin, obra.Id);
            foreach (FilaRentabilidad f in todas)
            {
                inf.CostoAcumulado += f.CostoTotal;
                if (!ini.HasValue || f.PeriodoInicio >= ini.Value) inf.Periodos.Add(f);
            }
            inf.Totales = Sumar(inf.Periodos);
            inf.Totales.Codigo = "TOTAL";

            if (obra.CostosFijos.HasValue && obra.CostosFijos.Value > 0m)
            {
                List<string> excesos = new List<string>();
                foreach (FilaRentabilidad f in inf.Periodos)
                    if (f.Fijos > obra.CostosFijos.Value) excesos.Add(f.PeriodoTexto);
                if (excesos.Count > 0)
                    inf.TextoAlertaFijos = "Costos fijos por encima de los previstos (" + obra.CostosFijos.Value.ToString("N0") + ") en: " + string.Join(", ", excesos.ToArray()) + ".";
            }

            inf.Presupuesto = obra.Presupuesto.HasValue ? obra.Presupuesto.Value : 0m;
            inf.PorcPresupuesto = inf.Presupuesto > 0m ? inf.CostoAcumulado / inf.Presupuesto : 0m;
            inf.Sobrecosto = inf.Presupuesto > 0m && inf.CostoAcumulado > inf.Presupuesto;
            inf.Alerta = inf.Sobrecosto || inf.PorcPresupuesto >= Parametros.UmbralAlertaPresupuesto;
            if (inf.Sobrecosto)
                inf.TextoAlerta = "SOBRECOSTO: los costos acumulados superan el presupuesto contractual en " +
                                  (inf.CostoAcumulado - inf.Presupuesto).ToString("N0") + ".";
            else if (inf.Alerta)
                inf.TextoAlerta = "Atención: ya se consumió el " + (inf.PorcPresupuesto * 100m).ToString("0.0") + " % del presupuesto contractual.";
            else
                inf.TextoAlerta = "Dentro del presupuesto (" + (inf.PorcPresupuesto * 100m).ToString("0.0") + " % consumido).";
            return inf;
        }

        /// <summary>Informe de todas las obras (una por una, con el mismo rango) para el consolidado exportable.</summary>
        public static List<InformeObra> InformesTodasLasObras(Usuario u, DateTime? desde, DateTime? hasta)
        {
            List<InformeObra> lista = new List<InformeObra>();
            if (!EsContadorOCeo(u)) return lista;
            foreach (Obra o in Repo.ListarObras(0))
            {
                InformeObra inf = ConsultarInformeObra(u, o.Id, desde, hasta);
                if (inf.Error == null) lista.Add(inf);
            }
            return lista;
        }

        // ---------- HU09: tablero ejecutivo ----------

        /// <summary>Una fila por obra (con ceros si no tiene periodos liquidados en el rango) y una fila final de totales. Solo el CEO.</summary>
        public static List<FilaRentabilidad> TableroComparativo(Usuario u, DateTime? desde, DateTime? hasta)
        {
            List<FilaRentabilidad> resultado = new List<FilaRentabilidad>();
            if (u == null || u.Rol != Roles.CEO) return resultado;

            DateTime? ini = InicioDePeriodo(desde);
            DateTime? fin = InicioDePeriodo(hasta);
            List<FilaRentabilidad> todas = Repo.Rentabilidad(fin, 0);

            foreach (Obra o in Repo.ListarObras(0))
            {
                List<FilaRentabilidad> deLaObra = new List<FilaRentabilidad>();
                foreach (FilaRentabilidad f in todas)
                    if (f.ObraId == o.Id && (!ini.HasValue || f.PeriodoInicio >= ini.Value)) deLaObra.Add(f);

                FilaRentabilidad fila = Sumar(deLaObra);
                fila.EsTotal = false;
                fila.ObraId = o.Id; fila.Codigo = o.Codigo; fila.Nombre = o.Nombre; fila.Actividad = o.Actividad;
                fila.Presupuesto = o.Presupuesto.HasValue ? o.Presupuesto.Value : 0m;
                foreach (FilaRentabilidad f in todas)
                    if (f.ObraId == o.Id) fila.CostoAcumulado += f.CostoTotal;
                fila.PersonalAsignado = Repo.AsignacionesVigentes(o.Id, Reloj.Hoy()).Count;
                foreach (Requerimiento rq in Repo.Requerimientos(o.Id, Reloj.Hoy())) fila.PersonalRequerido += rq.Cantidad;
                resultado.Add(fila);
            }
            if (resultado.Count > 0) resultado.Add(Sumar(resultado));
            return resultado;
        }

        /// <summary>
        /// Histórico por tipo de actividad: costo de mano de obra por trabajador y periodo, por jornal y costos indirectos,
        /// para cotizar. actividad "" = todas; cuadrillaMin / cuadrillaMax filtran por el tamaño de cuadrilla del periodo. Solo el CEO.
        /// </summary>
        public static List<FilaHistorico> HistoricoActividad(Usuario u, string actividad, int? cuadrillaMin, int? cuadrillaMax)
        {
            List<FilaHistorico> resultado = new List<FilaHistorico>();
            if (u == null || u.Rol != Roles.CEO) return resultado;

            List<FilaRentabilidad> todas = Repo.Rentabilidad(null, 0);
            foreach (string act in TiposActividad.Todos)
            {
                if (!string.IsNullOrEmpty(actividad) && act != actividad) continue;

                int n = 0, trabajadores = 0, dias = 0, minimo = int.MaxValue, maximo = 0;
                decimal mano = 0m, indirecto = 0m, ingresos = 0m, ganancia = 0m, sst = 0m;
                HashSet<int> obras = new HashSet<int>();
                foreach (FilaRentabilidad f in todas)
                {
                    if (f.Actividad != act || f.TrabajadoresPeriodo <= 0) continue;
                    if (cuadrillaMin.HasValue && f.TrabajadoresPeriodo < cuadrillaMin.Value) continue;
                    if (cuadrillaMax.HasValue && f.TrabajadoresPeriodo > cuadrillaMax.Value) continue;

                    n++;
                    obras.Add(f.ObraId);
                    trabajadores += f.TrabajadoresPeriodo;
                    dias += f.DiasTrabajados;
                    if (f.TrabajadoresPeriodo < minimo) minimo = f.TrabajadoresPeriodo;
                    if (f.TrabajadoresPeriodo > maximo) maximo = f.TrabajadoresPeriodo;
                    mano += f.ManoObra;
                    indirecto += f.Fijos + f.Sst + f.Incapacidades;
                    sst += f.Sst;
                    ingresos += f.Ingresos;
                    ganancia += f.Ganancia;
                }
                if (n == 0) continue;

                FilaHistorico h = new FilaHistorico();
                h.Actividad = act;
                h.Obras = obras.Count;
                h.Periodos = n;
                h.CuadrillaPromedio = (decimal)trabajadores / n;
                h.CuadrillaMin = minimo;
                h.CuadrillaMax = maximo;
                h.ManoObraPorPeriodo = Redondear(mano / n);
                h.CostoPorTrabajadorPeriodo = Redondear(mano / trabajadores);
                h.CostoPorJornal = dias > 0 ? Redondear(mano / dias) : 0m;
                h.IndirectoPorPeriodo = Redondear(indirecto / n);
                h.SstPorPeriodo = Redondear(sst / n);
                h.MargenPromedio = ingresos > 0m ? ganancia / ingresos : (decimal?)null;
                resultado.Add(h);
            }
            return resultado;
        }

        /// <summary>Costo estimado para cotizar: (cuadrilla x costo por trabajador y periodo + costos indirectos) x periodos.</summary>
        public static decimal EstimarCotizacion(FilaHistorico historico, int cuadrilla, int periodos)
        {
            if (historico == null || cuadrilla <= 0 || periodos <= 0) return 0m;
            return Redondear((cuadrilla * historico.CostoPorTrabajadorPeriodo + historico.IndirectoPorPeriodo) * periodos);
        }

        /// <summary>Reporte financiero por obra de un solo periodo liquidado, con fila de totales (para revisar la nómina).</summary>
        public static List<FilaRentabilidad> ReporteFinancieroPeriodo(Usuario u, DateTime periodoInicio)
        {
            List<FilaRentabilidad> lista = new List<FilaRentabilidad>();
            if (!EsContadorOCeo(u)) return lista;
            DateTime ini = Periodo.De(periodoInicio.Date).Inicio;
            foreach (FilaRentabilidad f in Repo.Rentabilidad(ini, 0))
                if (f.PeriodoInicio == ini) lista.Add(f);
            if (lista.Count > 0) lista.Add(Sumar(lista));
            return lista;
        }

        // ---------- HU09: proyección de impacto ----------

        static decimal CostoAcumuladoObra(int obraId, out decimal ingresos)
        {
            decimal costo = 0m;
            ingresos = 0m;
            foreach (FilaRentabilidad f in Repo.Rentabilidad(null, obraId))
            {
                costo += f.CostoTotal;
                ingresos += f.Ingresos;
            }
            return costo;
        }

        /// <summary>Costo de mano de obra por trabajador y periodo: el de la obra; si no tiene historia, el de la empresa; si tampoco, medio salario promedio.</summary>
        static decimal CostoTrabajadorPeriodo(int obraId)
        {
            foreach (int id in new int[] { obraId, 0 })
            {
                decimal mano = 0m;
                int trabajadores = 0;
                foreach (FilaRentabilidad f in Repo.Rentabilidad(null, id))
                {
                    mano += f.ManoObra;
                    trabajadores += f.TrabajadoresPeriodo;
                }
                if (trabajadores > 0) return Redondear(mano / trabajadores);
            }

            decimal suma = 0m;
            int n = 0;
            foreach (Trabajador t in Repo.ListarTrabajadores(true))
            {
                if (!t.SalarioBase.HasValue) continue;
                suma += t.SalarioBase.Value;
                n++;
            }
            return n > 0 ? Redondear(suma / n / 2m) : 0m;
        }

        static void AlertaPresupuesto(Proyeccion pr, Obra obra, decimal presupuesto, decimal costo)
        {
            if (presupuesto <= 0m) return;
            decimal porc = costo / presupuesto;
            if (costo > presupuesto)
                pr.Alertas.Add("SOBRECOSTO en " + obra.Codigo + ": el costo acumulado superaría el presupuesto en " + (costo - presupuesto).ToString("N0") + ".");
            else if (porc >= Parametros.UmbralAlertaPresupuesto)
                pr.Alertas.Add("Atención en " + obra.Codigo + ": quedaría con el " + (porc * 100m).ToString("0.0") + " % del presupuesto consumido.");
        }

        /// <summary>Reasigna parte del presupuesto contractual de una obra a otra y muestra cómo queda cada una. Solo el CEO.</summary>
        public static Proyeccion ProyectarReasignacion(Usuario u, int origenId, int destinoId, decimal? monto)
        {
            Proyeccion pr = new Proyeccion();
            pr.Titulo = "Reasignación de presupuesto";
            if (u == null || u.Rol != Roles.CEO) { pr.Error = "Solo el CEO / Contratista proyecta el impacto de reasignar presupuesto."; return pr; }

            Obra origen = origenId > 0 ? Repo.ObtenerObra(origenId) : null;
            Obra destino = destinoId > 0 ? Repo.ObtenerObra(destinoId) : null;
            if (origen == null || destino == null) { pr.Error = "Seleccione la obra que cede y la que recibe el presupuesto."; return pr; }
            if (origen.Id == destino.Id) { pr.Error = "La obra que cede y la que recibe deben ser distintas."; return pr; }
            if (!monto.HasValue || monto.Value <= 0m) { pr.Error = "Indique un monto mayor que cero."; return pr; }

            decimal presOrigen = origen.Presupuesto.HasValue ? origen.Presupuesto.Value : 0m;
            decimal presDestino = destino.Presupuesto.HasValue ? destino.Presupuesto.Value : 0m;
            if (monto.Value >= presOrigen) { pr.Error = "El monto debe ser menor que el presupuesto de " + origen.Codigo + " (" + presOrigen.ToString("N0") + ")."; return pr; }

            decimal ing;
            decimal costoOrigen = CostoAcumuladoObra(origen.Id, out ing);
            decimal costoDestino = CostoAcumuladoObra(destino.Id, out ing);
            decimal nuevoOrigen = presOrigen - monto.Value;
            decimal nuevoDestino = presDestino + monto.Value;

            pr.Lineas.Add(new LineaProyeccion("Presupuesto " + origen.Codigo, presOrigen, nuevoOrigen, false));
            pr.Lineas.Add(new LineaProyeccion("Holgura " + origen.Codigo + " (presupuesto - costo acumulado)", presOrigen - costoOrigen, nuevoOrigen - costoOrigen, false));
            pr.Lineas.Add(new LineaProyeccion("% del presupuesto consumido " + origen.Codigo,
                presOrigen > 0m ? costoOrigen / presOrigen : 0m, nuevoOrigen > 0m ? costoOrigen / nuevoOrigen : 0m, true));
            pr.Lineas.Add(new LineaProyeccion("Presupuesto " + destino.Codigo, presDestino, nuevoDestino, false));
            pr.Lineas.Add(new LineaProyeccion("Holgura " + destino.Codigo + " (presupuesto - costo acumulado)", presDestino - costoDestino, nuevoDestino - costoDestino, false));
            pr.Lineas.Add(new LineaProyeccion("% del presupuesto consumido " + destino.Codigo,
                presDestino > 0m ? costoDestino / presDestino : 0m, nuevoDestino > 0m ? costoDestino / nuevoDestino : 0m, true));

            AlertaPresupuesto(pr, origen, nuevoOrigen, costoOrigen);
            AlertaPresupuesto(pr, destino, nuevoDestino, costoDestino);
            return pr;
        }

        /// <summary>
        /// Proyecta el costo, la ganancia y el margen de una obra si se refuerza el personal con "extra" trabajadores durante
        /// "periodos" quincenas, al costo por trabajador y periodo que ya muestra su historia. Solo el CEO.
        /// </summary>
        public static Proyeccion ProyectarRefuerzo(Usuario u, int obraId, int extra, int periodos, decimal? ingresoAdicionalPorPeriodo)
        {
            Proyeccion pr = new Proyeccion();
            pr.Titulo = "Refuerzo de personal";
            if (u == null || u.Rol != Roles.CEO) { pr.Error = "Solo el CEO / Contratista proyecta el impacto de reforzar el personal."; return pr; }

            Obra obra = obraId > 0 ? Repo.ObtenerObra(obraId) : null;
            if (obra == null) { pr.Error = "Seleccione la obra."; return pr; }
            if (extra <= 0) { pr.Error = "Indique cuántos trabajadores se agregan (mayor que cero)."; return pr; }
            if (periodos <= 0) { pr.Error = "Indique por cuántas quincenas se refuerza (mayor que cero)."; return pr; }
            decimal ingAd = ingresoAdicionalPorPeriodo.HasValue ? ingresoAdicionalPorPeriodo.Value : 0m;
            if (ingAd < 0m) { pr.Error = "El ingreso adicional no puede ser negativo."; return pr; }

            decimal costoTrab = CostoTrabajadorPeriodo(obra.Id);
            if (costoTrab <= 0m) { pr.Error = "No hay datos de costo por trabajador para proyectar (liquide al menos un periodo o registre trabajadores)."; return pr; }

            decimal ingresos;
            decimal costo = CostoAcumuladoObra(obra.Id, out ingresos);
            decimal adicional = Redondear(extra * costoTrab * periodos);
            decimal ingresosNuevos = ingresos + ingAd * periodos;
            decimal costoNuevo = costo + adicional;
            decimal ganancia = ingresos - costo;
            decimal gananciaNueva = ingresosNuevos - costoNuevo;
            decimal presupuesto = obra.Presupuesto.HasValue ? obra.Presupuesto.Value : 0m;

            pr.Lineas.Add(new LineaProyeccion("Costo adicional del refuerzo (" + extra + " x " + periodos + " quincena(s) x " + costoTrab.ToString("N0") + ")", 0m, adicional, false));
            pr.Lineas.Add(new LineaProyeccion("Costo total acumulado", costo, costoNuevo, false));
            pr.Lineas.Add(new LineaProyeccion("Ganancia bruta acumulada", ganancia, gananciaNueva, false));
            pr.Lineas.Add(new LineaProyeccion("Margen bruto", ingresos > 0m ? ganancia / ingresos : 0m, ingresosNuevos > 0m ? gananciaNueva / ingresosNuevos : 0m, true));
            pr.Lineas.Add(new LineaProyeccion("% del presupuesto consumido", presupuesto > 0m ? costo / presupuesto : 0m, presupuesto > 0m ? costoNuevo / presupuesto : 0m, true));

            AlertaPresupuesto(pr, obra, presupuesto, costoNuevo);
            if (gananciaNueva < 0m) pr.Alertas.Add("La ganancia bruta acumulada quedaría en pérdida (" + gananciaNueva.ToString("N0") + ").");
            return pr;
        }
    }
}
