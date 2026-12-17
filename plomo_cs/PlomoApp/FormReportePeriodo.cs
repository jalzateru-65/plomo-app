using System;
using System.Drawing;
using System.Windows.Forms;

namespace PlomoApp
{
    /// <summary>
    /// HU07 y HU10: total general a pagar y costo de personal imputado a cada obra, junto con el reporte financiero
    /// por obra del periodo (para que el CEO revise la nómina antes de autorizarla).
    /// </summary>
    public class FormReportePeriodo : FormBase
    {
        public FormReportePeriodo(Liquidacion liq)
        {
            Text = "Resumen por obra - " + liq.PeriodoTexto;
            ClientSize = new Size(1100, 440);
            MinimumSize = new Size(900, 320);
            StartPosition = FormStartPosition.CenterParent;

            Label total = new Label();
            total.Dock = DockStyle.Top;
            total.Height = 52;
            total.Font = new Font(total.Font, FontStyle.Bold);
            total.Padding = new Padding(8, 8, 8, 0);
            total.Text = "Total general a pagar (neto): " + Ui.Dinero(liq.TotalNeto) + "     Devengado: " + Ui.Dinero(liq.TotalDevengado) +
                         "     Deducciones: " + Ui.Dinero(liq.TotalDeducciones) + "\r\nEstado: " + EstadosLiquidacion.Nombre(liq.Estado);

            FlowLayoutPanel barra = Ui.BarraBotones(DockStyle.Top);
            barra.Controls.Add(Ui.Boton("Cerrar", delegate { Close(); }));

            DataGridView grid = Ui.Grilla("Obra", "Ingresos", "Costo de personal imputado (nómina)", "Incapacidades", "Costos fijos",
                "Costos SST", "Costo total", "Ganancia bruta", "Margen bruto");
            grid.Dock = DockStyle.Fill;

            Controls.Add(grid);
            Controls.Add(total);
            Controls.Add(barra);

            try
            {
                foreach (FilaRentabilidad f in Servicio.ReporteFinancieroPeriodo(Sesion.Usuario, liq.PeriodoInicio))
                {
                    int i = grid.Rows.Add(f.EsTotal ? "TOTAL" : f.Codigo + " - " + f.Nombre, Ui.Dinero(f.Ingresos), Ui.Dinero(f.ManoObra),
                        Ui.Dinero(f.Incapacidades), Ui.Dinero(f.Fijos), Ui.Dinero(f.Sst), Ui.Dinero(f.CostoTotal),
                        Ui.Dinero(f.Ganancia), UiArchivos.Porcentaje(f.Margen));
                    if (f.EsTotal) grid.Rows[i].DefaultCellStyle.Font = new Font(grid.Font, FontStyle.Bold);
                }
            }
            catch (Exception ex)
            {
                Ui.Error("No se pudo cargar el reporte:\r\n\r\n" + ex.Message);
            }
        }
    }
}
