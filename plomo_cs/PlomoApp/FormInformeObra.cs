using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace PlomoApp
{
    /// <summary>
    /// HU08: costos totales y ganancia bruta real por obra, por periodo liquidado, comparados con el presupuesto contractual,
    /// con exportación a CSV (se abre en Excel).
    /// </summary>
    public class FormInformeObra : FormBase
    {
        ComboBox cmbObra;
        DateTimePicker dtpDesde, dtpHasta;
        DataGridView grid;
        Label lblResumen, lblAlerta;
        InformeObra actual;

        public FormInformeObra()
        {
            Text = "Costos y ganancia bruta por obra";
            ClientSize = new Size(1150, 560);
            MinimumSize = new Size(950, 420);
            StartPosition = FormStartPosition.CenterParent;

            cmbObra = new ComboBox();
            cmbObra.DropDownStyle = ComboBoxStyle.DropDownList;
            cmbObra.Width = 260;
            cmbObra.Items.Add(new Opcion(null, 0, "(seleccione la obra)"));
            foreach (Obra o in Repo.ListarObras(0)) cmbObra.Items.Add(new Opcion(null, o.Id, o.Codigo + " - " + o.Nombre));
            cmbObra.SelectedIndex = cmbObra.Items.Count > 1 ? 1 : 0;

            dtpDesde = new DateTimePicker();
            dtpDesde.Format = DateTimePickerFormat.Short;
            dtpDesde.Width = 110;
            dtpDesde.Value = Reloj.Hoy().AddMonths(-3);
            dtpHasta = new DateTimePicker();
            dtpHasta.Format = DateTimePickerFormat.Short;
            dtpHasta.Width = 110;
            dtpHasta.Value = Reloj.Hoy();

            FlowLayoutPanel barra = Ui.BarraBotones(DockStyle.Top);
            barra.Height = 88;
            barra.WrapContents = true;
            barra.Controls.Add(Ui.Texto("Obra:"));
            barra.Controls.Add(cmbObra);
            barra.Controls.Add(Ui.Texto("Periodos desde:"));
            barra.Controls.Add(dtpDesde);
            barra.Controls.Add(Ui.Texto("hasta:"));
            barra.Controls.Add(dtpHasta);
            barra.Controls.Add(Ui.Boton("Consultar", delegate { Consultar(); }));
            barra.Controls.Add(Ui.Boton("Exportar esta obra (CSV)", delegate { ExportarObra(); }));
            barra.Controls.Add(Ui.Boton("Exportar consolidado de todas las obras (CSV)", delegate { ExportarTodas(); }));
            barra.Controls.Add(Ui.Boton("Cerrar ventana", delegate { Close(); }));

            lblAlerta = new Label();
            lblAlerta.Dock = DockStyle.Top;
            lblAlerta.Height = 48;
            lblAlerta.Padding = new Padding(8, 7, 8, 0);
            lblAlerta.Font = new Font(lblAlerta.Font, FontStyle.Bold);
            lblAlerta.Visible = false;

            lblResumen = new Label();
            lblResumen.Dock = DockStyle.Top;
            lblResumen.Height = 30;
            lblResumen.Padding = new Padding(8, 7, 8, 0);

            grid = Ui.Grilla("Periodo", "Ingresos", "Costo de personal", "Incapacidades", "Costos fijos", "Costos SST",
                "Costo total", "Ganancia bruta", "Margen bruto");
            grid.Dock = DockStyle.Fill;

            Label nota = new Label();
            nota.Text = "Solo incluye periodos con liquidación de nómina. Ganancia bruta = ingresos - (personal + incapacidades + costos fijos + costos SST). " +
                        "La comparación con el presupuesto contractual usa los costos acumulados de todos los periodos liquidados hasta la fecha final.";
            nota.ForeColor = Color.DimGray;
            nota.AutoSize = false;
            nota.Dock = DockStyle.Bottom;
            nota.Height = 40;
            nota.Padding = new Padding(8, 4, 8, 0);

            Controls.Add(grid);
            Controls.Add(nota);
            Controls.Add(lblResumen);
            Controls.Add(lblAlerta);
            Controls.Add(barra);
            Consultar();
        }

        int ObraId()
        {
            Opcion o = cmbObra.SelectedItem as Opcion;
            return o == null ? 0 : o.Id;
        }

        static void AgregarFila(DataGridView g, FilaRentabilidad f)
        {
            int i = g.Rows.Add(f.PeriodoTexto, Ui.Dinero(f.Ingresos), Ui.Dinero(f.ManoObra), Ui.Dinero(f.Incapacidades),
                Ui.Dinero(f.Fijos), Ui.Dinero(f.Sst), Ui.Dinero(f.CostoTotal), Ui.Dinero(f.Ganancia), UiArchivos.Porcentaje(f.Margen));
            if (f.EsTotal) g.Rows[i].DefaultCellStyle.Font = new Font(g.Font, FontStyle.Bold);
            if (f.Ganancia < 0m) g.Rows[i].Cells[7].Style.ForeColor = Color.Firebrick;
        }

        void Consultar()
        {
            grid.Rows.Clear();
            lblAlerta.Visible = false;
            lblResumen.Text = "";
            actual = null;
            if (ObraId() == 0) return;
            try
            {
                InformeObra inf = Servicio.ConsultarInformeObra(Sesion.Usuario, ObraId(), dtpDesde.Value.Date, dtpHasta.Value.Date);
                if (inf.Error != null) { Ui.Error(inf.Error); return; }
                actual = inf;
                foreach (FilaRentabilidad f in inf.Periodos) AgregarFila(grid, f);
                if (inf.Periodos.Count > 0) AgregarFila(grid, inf.Totales);
                else lblResumen.Text = "La obra no tiene periodos liquidados en el rango seleccionado.";

                if (inf.Periodos.Count > 0)
                    lblResumen.Text = "Presupuesto contractual: " + Ui.Dinero(inf.Presupuesto) + "    Costo acumulado: " +
                                      Ui.Dinero(inf.CostoAcumulado) + "    Consumido: " + UiArchivos.Porcentaje(inf.PorcPresupuesto);
                bool fijos = !string.IsNullOrEmpty(inf.TextoAlertaFijos);
                lblAlerta.Text = inf.TextoAlerta + (fijos ? "  " + inf.TextoAlertaFijos : "");
                lblAlerta.BackColor = inf.Sobrecosto ? Color.LightCoral : (inf.Alerta || fijos ? Color.Khaki : Color.Honeydew);
                lblAlerta.Visible = true;
            }
            catch (Exception ex)
            {
                Ui.Error("No se pudo consultar el informe:\r\n\r\n" + ex.Message);
            }
        }

        void ExportarObra()
        {
            if (actual == null) { Ui.Info("Seleccione una obra y consulte primero."); return; }
            List<InformeObra> lista = new List<InformeObra>();
            lista.Add(actual);
            UiArchivos.Guardar(this, "ganancia_" + actual.Obra.Codigo + ".csv", UiArchivos.FiltroCsv, Exportador.ConsolidadoCsv(lista));
        }

        void ExportarTodas()
        {
            try
            {
                List<InformeObra> lista = Servicio.InformesTodasLasObras(Sesion.Usuario, dtpDesde.Value.Date, dtpHasta.Value.Date);
                if (lista.Count == 0) { Ui.Info("No hay obras para exportar."); return; }
                UiArchivos.Guardar(this, "ganancia_consolidado.csv", UiArchivos.FiltroCsv, Exportador.ConsolidadoCsv(lista));
            }
            catch (Exception ex)
            {
                Ui.Error("No se pudo generar el consolidado:\r\n\r\n" + ex.Message);
            }
        }
    }
}
