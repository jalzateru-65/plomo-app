using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace PlomoApp
{
    /// <summary>
    /// HU09: tablero ejecutivo de rentabilidad (solo CEO / Contratista): comparativo entre obras, histórico por tipo de actividad
    /// y tamaño de cuadrilla para cotizar, y proyección de impacto al reasignar presupuesto o reforzar personal.
    /// </summary>
    public class FormTablero : FormBase
    {
        // comparativo
        DateTimePicker dtpDesde, dtpHasta;
        DataGridView gridComp;

        // histórico
        ComboBox cmbActividad;
        NumericUpDown nudMin, nudMax, nudCuadrilla, nudQuincenas;
        DataGridView gridHist;
        Label lblCotizacion;
        List<FilaHistorico> historico = new List<FilaHistorico>();

        // proyección
        ComboBox cmbOrigen, cmbDestino, cmbObraRefuerzo;
        TextBox txtMonto, txtIngresoExtra;
        NumericUpDown nudExtra, nudPeriodosRefuerzo;
        DataGridView gridProy;
        Label lblAlertasProy;

        public FormTablero()
        {
            Text = "Tablero ejecutivo de rentabilidad";
            ClientSize = new Size(1150, 640);
            MinimumSize = new Size(950, 520);
            StartPosition = FormStartPosition.CenterParent;

            TabControl tabs = new TabControl();
            tabs.Dock = DockStyle.Fill;
            tabs.TabPages.Add(CrearTabComparativo());
            tabs.TabPages.Add(CrearTabHistorico());
            tabs.TabPages.Add(CrearTabProyeccion());

            FlowLayoutPanel barra = Ui.BarraBotones(DockStyle.Bottom);
            barra.FlowDirection = FlowDirection.RightToLeft;
            barra.Controls.Add(Ui.Boton("Cerrar ventana", delegate { Close(); }));

            Controls.Add(tabs);
            Controls.Add(barra);

            ConsultarComparativo();
            ConsultarHistorico();
        }

        static NumericUpDown Numero(int min, int max, int valor)
        {
            NumericUpDown n = new NumericUpDown();
            n.Minimum = min; n.Maximum = max; n.Value = valor;
            n.Width = 70;
            return n;
        }

        static ComboBox ComboObras(string primero)
        {
            ComboBox c = new ComboBox();
            c.DropDownStyle = ComboBoxStyle.DropDownList;
            c.Width = 220;
            c.Items.Add(new Opcion(null, 0, primero));
            foreach (Obra o in Repo.ListarObras(0)) c.Items.Add(new Opcion(null, o.Id, o.Codigo + " - " + o.Nombre));
            c.SelectedIndex = 0;
            return c;
        }

        static int IdDe(ComboBox c)
        {
            Opcion o = c.SelectedItem as Opcion;
            return o == null ? 0 : o.Id;
        }

        // ---------- Comparativo entre obras ----------

        TabPage CrearTabComparativo()
        {
            TabPage p = new TabPage("Comparativo entre obras");

            dtpDesde = new DateTimePicker();
            dtpDesde.Format = DateTimePickerFormat.Short;
            dtpDesde.Width = 110;
            dtpDesde.Value = Reloj.Hoy().AddMonths(-3);
            dtpHasta = new DateTimePicker();
            dtpHasta.Format = DateTimePickerFormat.Short;
            dtpHasta.Width = 110;
            dtpHasta.Value = Reloj.Hoy();

            FlowLayoutPanel barra = Ui.BarraBotones(DockStyle.Top);
            barra.Controls.Add(Ui.Texto("Periodos desde:"));
            barra.Controls.Add(dtpDesde);
            barra.Controls.Add(Ui.Texto("hasta:"));
            barra.Controls.Add(dtpHasta);
            barra.Controls.Add(Ui.Boton("Consultar", delegate { ConsultarComparativo(); }));

            gridComp = Ui.Grilla("Obra", "Actividad", "Ingresos", "Mano de obra", "Costos fijos", "SST + incapacidades",
                "Costo total", "Ganancia bruta", "Margen bruto", "Cuadrilla prom.", "Presupuesto", "% ejecutado", "Holgura", "Personal asignado / requerido");
            gridComp.Dock = DockStyle.Fill;

            Label nota = new Label();
            nota.Text = "Solo periodos con liquidación de nómina. Presupuesto, % ejecutado y holgura usan los costos acumulados hasta la fecha final; el personal es el asignado hoy frente al requerido por la obra.";
            nota.ForeColor = Color.DimGray;
            nota.AutoSize = false;
            nota.Dock = DockStyle.Bottom;
            nota.Height = 26;
            nota.Padding = new Padding(8, 4, 8, 0);

            p.Controls.Add(gridComp);
            p.Controls.Add(nota);
            p.Controls.Add(barra);
            return p;
        }

        void ConsultarComparativo()
        {
            gridComp.Rows.Clear();
            try
            {
                foreach (FilaRentabilidad f in Servicio.TableroComparativo(Sesion.Usuario, dtpDesde.Value.Date, dtpHasta.Value.Date))
                {
                    string obra = f.EsTotal ? "TOTAL" : f.Codigo + " - " + f.Nombre;
                    string act = f.EsTotal ? "" : TiposActividad.Nombre(f.Actividad);
                    int i = gridComp.Rows.Add(obra, act, Ui.Dinero(f.Ingresos), Ui.Dinero(f.ManoObra), Ui.Dinero(f.Fijos),
                        Ui.Dinero(f.Sst + f.Incapacidades), Ui.Dinero(f.CostoTotal), Ui.Dinero(f.Ganancia),
                        UiArchivos.Porcentaje(f.Margen), f.CuadrillaPromedio.ToString("0.#"),
                        Ui.Dinero(f.Presupuesto), f.Presupuesto > 0m ? UiArchivos.Porcentaje(f.CostoAcumulado / f.Presupuesto) : "-",
                        Ui.Dinero(f.Presupuesto - f.CostoAcumulado), f.PersonalAsignado + " / " + f.PersonalRequerido);
                    if (f.EsTotal) gridComp.Rows[i].DefaultCellStyle.Font = new Font(gridComp.Font, FontStyle.Bold);
                    if (f.Ganancia < 0m) gridComp.Rows[i].Cells[7].Style.ForeColor = Color.Firebrick;
                }
            }
            catch (Exception ex)
            {
                Ui.Error("No se pudo consultar el tablero:\r\n\r\n" + ex.Message);
            }
        }

        // ---------- Histórico por actividad y cuadrilla ----------

        TabPage CrearTabHistorico()
        {
            TabPage p = new TabPage("Histórico para cotizar");

            cmbActividad = new ComboBox();
            cmbActividad.DropDownStyle = ComboBoxStyle.DropDownList;
            cmbActividad.Width = 150;
            cmbActividad.Items.Add(new Opcion("", 0, "(todas)"));
            foreach (string a in TiposActividad.Todos) cmbActividad.Items.Add(new Opcion(a, 0, TiposActividad.Nombre(a)));
            cmbActividad.SelectedIndex = 0;

            nudMin = Numero(0, 500, 0);
            nudMax = Numero(0, 500, 0);
            nudCuadrilla = Numero(1, 500, 5);
            nudQuincenas = Numero(1, 120, 2);

            FlowLayoutPanel barra = Ui.BarraBotones(DockStyle.Top);
            barra.Height = 88;
            barra.WrapContents = true;
            barra.Controls.Add(Ui.Texto("Actividad:"));
            barra.Controls.Add(cmbActividad);
            barra.Controls.Add(Ui.Texto("Cuadrilla entre"));
            barra.Controls.Add(nudMin);
            barra.Controls.Add(Ui.Texto("y"));
            barra.Controls.Add(nudMax);
            barra.Controls.Add(Ui.Texto("(0 = sin límite)"));
            barra.Controls.Add(Ui.Boton("Consultar", delegate { ConsultarHistorico(); }));

            gridHist = Ui.Grilla("Actividad", "Obras", "Periodos", "Cuadrilla prom.", "Rango", "Mano de obra / periodo",
                "Costo por trabajador / quincena", "Costo por jornal", "Indirectos / periodo", "SST / periodo", "Margen prom.");
            gridHist.Dock = DockStyle.Fill;

            lblCotizacion = new Label();
            lblCotizacion.AutoSize = false;
            lblCotizacion.Height = 30;
            lblCotizacion.Padding = new Padding(8, 7, 8, 0);
            lblCotizacion.Font = new Font(lblCotizacion.Font, FontStyle.Bold);
            lblCotizacion.Dock = DockStyle.Bottom;

            FlowLayoutPanel cot = Ui.BarraBotones(DockStyle.Bottom);
            cot.Controls.Add(Ui.Texto("Cotizar con la fila seleccionada: cuadrilla de"));
            cot.Controls.Add(nudCuadrilla);
            cot.Controls.Add(Ui.Texto("trabajadores por"));
            cot.Controls.Add(nudQuincenas);
            cot.Controls.Add(Ui.Texto("quincena(s)"));
            cot.Controls.Add(Ui.Boton("Estimar costo", delegate { Estimar(); }));

            p.Controls.Add(gridHist);
            p.Controls.Add(lblCotizacion);
            p.Controls.Add(cot);
            p.Controls.Add(barra);
            return p;
        }

        void ConsultarHistorico()
        {
            gridHist.Rows.Clear();
            lblCotizacion.Text = "";
            try
            {
                Opcion act = cmbActividad.SelectedItem as Opcion;
                int? min = nudMin.Value > 0 ? (int?)(int)nudMin.Value : null;
                int? max = nudMax.Value > 0 ? (int?)(int)nudMax.Value : null;
                historico = Servicio.HistoricoActividad(Sesion.Usuario, act == null ? "" : act.Valor, min, max);
                for (int i = 0; i < historico.Count; i++)
                {
                    FilaHistorico h = historico[i];
                    Ui.AgregarFila(gridHist, i + 1, TiposActividad.Nombre(h.Actividad), h.Obras, h.Periodos,
                        h.CuadrillaPromedio.ToString("0.#"), h.CuadrillaMin + " a " + h.CuadrillaMax, Ui.Dinero(h.ManoObraPorPeriodo),
                        Ui.Dinero(h.CostoPorTrabajadorPeriodo), Ui.Dinero(h.CostoPorJornal), Ui.Dinero(h.IndirectoPorPeriodo), Ui.Dinero(h.SstPorPeriodo),
                        UiArchivos.Porcentaje(h.MargenPromedio));
                }
                if (historico.Count == 0) lblCotizacion.Text = "No hay periodos liquidados con esos criterios.";
            }
            catch (Exception ex)
            {
                Ui.Error("No se pudo consultar el histórico:\r\n\r\n" + ex.Message);
            }
        }

        void Estimar()
        {
            int indice = Ui.IdSeleccionado(gridHist) - 1;
            if (indice < 0 || indice >= historico.Count) { Ui.Info("Seleccione una fila del histórico."); return; }
            FilaHistorico h = historico[indice];
            decimal costo = Servicio.EstimarCotizacion(h, (int)nudCuadrilla.Value, (int)nudQuincenas.Value);
            lblCotizacion.Text = "Costo estimado (" + TiposActividad.Nombre(h.Actividad) + ", " + nudCuadrilla.Value + " trabajadores x " +
                                 nudQuincenas.Value + " quincena(s), con costos indirectos promedio): " + Ui.Dinero(costo);
        }

        // ---------- Proyección ----------

        TabPage CrearTabProyeccion()
        {
            TabPage p = new TabPage("Proyección de impacto");

            cmbOrigen = ComboObras("(obra que cede)");
            cmbDestino = ComboObras("(obra que recibe)");
            txtMonto = new TextBox();
            txtMonto.Width = 120;
            cmbObraRefuerzo = ComboObras("(obra a reforzar)");
            nudExtra = Numero(1, 200, 2);
            nudPeriodosRefuerzo = Numero(1, 120, 2);
            txtIngresoExtra = new TextBox();
            txtIngresoExtra.Width = 120;

            FlowLayoutPanel filaReasignar = Ui.BarraBotones(DockStyle.Top);
            filaReasignar.Height = 48;
            filaReasignar.Controls.Add(Ui.Texto("Reasignar presupuesto:"));
            filaReasignar.Controls.Add(cmbOrigen);
            filaReasignar.Controls.Add(Ui.Texto("->"));
            filaReasignar.Controls.Add(cmbDestino);
            filaReasignar.Controls.Add(Ui.Texto("monto $"));
            filaReasignar.Controls.Add(txtMonto);
            filaReasignar.Controls.Add(Ui.Boton("Proyectar", delegate { ProyectarReasignacion(); }));

            FlowLayoutPanel filaRefuerzo = Ui.BarraBotones(DockStyle.Top);
            filaRefuerzo.Height = 88;
            filaRefuerzo.WrapContents = true;
            filaRefuerzo.Controls.Add(Ui.Texto("Reforzar personal:"));
            filaRefuerzo.Controls.Add(cmbObraRefuerzo);
            filaRefuerzo.Controls.Add(Ui.Texto("agregar"));
            filaRefuerzo.Controls.Add(nudExtra);
            filaRefuerzo.Controls.Add(Ui.Texto("trabajadores por"));
            filaRefuerzo.Controls.Add(nudPeriodosRefuerzo);
            filaRefuerzo.Controls.Add(Ui.Texto("quincena(s); ingreso adicional por quincena $"));
            filaRefuerzo.Controls.Add(txtIngresoExtra);
            filaRefuerzo.Controls.Add(Ui.Boton("Proyectar", delegate { ProyectarRefuerzo(); }));

            gridProy = Ui.Grilla("Concepto", "Antes", "Después");
            gridProy.Dock = DockStyle.Fill;

            lblAlertasProy = new Label();
            lblAlertasProy.AutoSize = false;
            lblAlertasProy.Dock = DockStyle.Bottom;
            lblAlertasProy.Height = 90;
            lblAlertasProy.Padding = new Padding(8, 6, 8, 0);

            p.Controls.Add(gridProy);
            p.Controls.Add(lblAlertasProy);
            p.Controls.Add(filaRefuerzo);
            p.Controls.Add(filaReasignar);
            return p;
        }

        void Mostrar(Proyeccion pr)
        {
            gridProy.Rows.Clear();
            lblAlertasProy.Text = "";
            lblAlertasProy.BackColor = SystemColors.Control;
            if (pr.Error != null) { Ui.Error(pr.Error); return; }
            foreach (LineaProyeccion l in pr.Lineas)
            {
                string antes = l.EsPorcentaje ? UiArchivos.Porcentaje(l.Antes) : Ui.Dinero(l.Antes);
                string despues = l.EsPorcentaje ? UiArchivos.Porcentaje(l.Despues) : Ui.Dinero(l.Despues);
                gridProy.Rows.Add(l.Concepto, antes, despues);
            }
            if (pr.Alertas.Count > 0)
            {
                lblAlertasProy.Text = string.Join("\r\n", pr.Alertas.ToArray());
                lblAlertasProy.BackColor = Color.MistyRose;
            }
            else
            {
                lblAlertasProy.Text = pr.Titulo + ": sin alertas de sobrecosto ni pérdida.";
            }
        }

        void ProyectarReasignacion()
        {
            try
            {
                Mostrar(Servicio.ProyectarReasignacion(Sesion.Usuario, IdDe(cmbOrigen), IdDe(cmbDestino), Ui.LeerDecimal(txtMonto.Text)));
            }
            catch (Exception ex)
            {
                Ui.Error("No se pudo proyectar:\r\n\r\n" + ex.Message);
            }
        }

        void ProyectarRefuerzo()
        {
            try
            {
                decimal? ingreso = string.IsNullOrWhiteSpace(txtIngresoExtra.Text) ? (decimal?)null : Ui.LeerDecimal(txtIngresoExtra.Text);
                if (!string.IsNullOrWhiteSpace(txtIngresoExtra.Text) && !ingreso.HasValue) { Ui.Error("El ingreso adicional no es un número válido."); return; }
                Mostrar(Servicio.ProyectarRefuerzo(Sesion.Usuario, IdDe(cmbObraRefuerzo), (int)nudExtra.Value, (int)nudPeriodosRefuerzo.Value, ingreso));
            }
            catch (Exception ex)
            {
                Ui.Error("No se pudo proyectar:\r\n\r\n" + ex.Message);
            }
        }
    }
}
