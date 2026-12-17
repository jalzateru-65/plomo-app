using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace PlomoApp
{
    /// <summary>HU04 escenario 3: trabajadores con días sin asistencia, horas ni novedad registrada.</summary>
    public class FormPendientes : FormBase
    {
        public FormPendientes()
        {
            Text = "Trabajadores pendientes de registro";
            ClientSize = new Size(900, 480);
            MinimumSize = new Size(700, 320);
            StartPosition = FormStartPosition.CenterParent;

            Label nota = new Label();
            nota.Text = "Días hábiles (lunes a sábado) de los periodos abiertos, hasta ayer, sin asistencia, horas ni novedad registrada. " +
                        "Si el trabajador no fue, registre la inasistencia; si no se trabajó ese día, también.";
            nota.AutoSize = false;
            nota.Height = 44;
            nota.Dock = DockStyle.Top;
            nota.Padding = new Padding(8, 6, 8, 0);

            DataGridView grid = Ui.Grilla("Trabajador", "Obra", "Días pendientes", "Fechas");
            grid.Dock = DockStyle.Fill;

            FlowLayoutPanel barra = Ui.BarraBotones(DockStyle.Bottom);
            barra.Controls.Add(Ui.Boton("Cerrar", delegate { Close(); }));

            Controls.Add(grid);
            Controls.Add(nota);
            Controls.Add(barra);

            try
            {
                foreach (Pendiente p in Servicio.TrabajadoresPendientes(Sesion.Usuario))
                    Ui.AgregarFila(grid, p.TrabajadorId, p.TrabajadorNombre, p.ObraNombre, p.Dias.Count, p.DiasTexto);
            }
            catch (Exception ex)
            {
                Ui.Error("No se pudieron calcular los pendientes:\n\n" + ex.Message);
            }
        }
    }
}
