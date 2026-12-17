using System;
using System.Drawing;
using System.Windows.Forms;

namespace PlomoApp
{
    /// <summary>HU07: desprendible único del trabajador (devengado por obra, deducciones y neto).</summary>
    public class FormDesprendible : FormBase
    {
        readonly string texto;
        readonly string nombreArchivo;

        public FormDesprendible(Liquidacion liq, LiquidacionTrabajador lt)
        {
            Text = "Desprendible - " + lt.TrabajadorNombre;
            ClientSize = new Size(700, 520);
            MinimumSize = new Size(600, 400);
            StartPosition = FormStartPosition.CenterParent;

            texto = Exportador.DesprendibleTexto(liq, lt);
            nombreArchivo = "desprendible_" + lt.Cedula + "_" + liq.PeriodoInicio.ToString("yyyyMMdd") + ".txt";

            TextBox caja = new TextBox();
            caja.Multiline = true;
            caja.ReadOnly = true;
            caja.ScrollBars = ScrollBars.Both;
            caja.WordWrap = false;
            caja.Font = new Font("Consolas", 10f);
            caja.BackColor = Color.White;
            caja.Dock = DockStyle.Fill;
            caja.Text = texto.Replace("\r\n", "\n").Replace("\n", "\r\n");
            caja.Select(0, 0);

            FlowLayoutPanel barra = Ui.BarraBotones(DockStyle.Top);
            barra.Controls.Add(Ui.Boton("Guardar como texto...", delegate { UiArchivos.Guardar(this, nombreArchivo, UiArchivos.FiltroTexto, texto); }));
            barra.Controls.Add(Ui.Boton("Cerrar", delegate { Close(); }));

            Controls.Add(caja);
            Controls.Add(barra);
        }
    }
}
