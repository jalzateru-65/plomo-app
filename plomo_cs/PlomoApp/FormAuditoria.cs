using System;
using System.Drawing;
using System.Windows.Forms;

namespace PlomoApp
{
    /// <summary>Historial de auditoría de una entidad (liquidaciones, importaciones).</summary>
    public class FormAuditoria : FormBase
    {
        public FormAuditoria(string titulo, string entidad, int entidadId)
        {
            Text = titulo;
            ClientSize = new Size(980, 440);
            MinimumSize = new Size(700, 300);
            StartPosition = FormStartPosition.CenterParent;

            FlowLayoutPanel barra = Ui.BarraBotones(DockStyle.Top);
            barra.Controls.Add(Ui.Boton("Cerrar", delegate { Close(); }));

            DataGridView grid = Ui.Grilla("Fecha", "Usuario", "Acción", "Detalle");
            grid.Dock = DockStyle.Fill;
            grid.Columns[0].FillWeight = 18;
            grid.Columns[1].FillWeight = 16;
            grid.Columns[2].FillWeight = 20;
            grid.Columns[3].FillWeight = 80;

            Controls.Add(grid);
            Controls.Add(barra);

            try
            {
                foreach (AuditoriaRegistro a in Servicio.ListarAuditoria(Sesion.Usuario, entidad, entidadId))
                    grid.Rows.Add(a.Fecha, a.Usuario, a.Accion, a.Detalle);
            }
            catch (Exception ex)
            {
                Ui.Error("No se pudo cargar la auditoría:\r\n\r\n" + ex.Message);
            }
        }
    }
}
