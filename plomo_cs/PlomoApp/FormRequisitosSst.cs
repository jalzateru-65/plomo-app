using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace PlomoApp
{
    /// <summary>HU05 escenario 3: el profesional de SST registra que los requisitos de un trabajador están vigentes.</summary>
    public class FormRequisitosSst : FormBase
    {
        DataGridView grid;
        CheckBox chkSoloAlertas;
        bool cargando = true;

        public FormRequisitosSst()
        {
            Text = "Requisitos SST del personal";
            ClientSize = new Size(900, 500);
            MinimumSize = new Size(700, 350);
            StartPosition = FormStartPosition.CenterParent;

            chkSoloAlertas = new CheckBox();
            chkSoloAlertas.Text = "Solo con alertas pendientes";
            chkSoloAlertas.Checked = true;
            chkSoloAlertas.AutoSize = true;
            chkSoloAlertas.Margin = new Padding(12, 8, 3, 3);
            chkSoloAlertas.CheckedChanged += delegate { Cargar(); };

            FlowLayoutPanel barra = Ui.BarraBotones(DockStyle.Top);
            barra.Controls.Add(Ui.Boton("Marcar requisito vigente", delegate { Cambiar(true); }));
            barra.Controls.Add(Ui.Boton("Marcar requisito pendiente", delegate { Cambiar(false); }));
            barra.Controls.Add(chkSoloAlertas);
            barra.Controls.Add(Ui.Boton("Cerrar", delegate { Close(); }));

            grid = Ui.Grilla("Trabajador", "Cédula", "Estado SST", "Alertas pendientes");
            grid.Dock = DockStyle.Fill;

            Label nota = new Label();
            nota.Text = "Una alerta se genera cuando un encargado intenta asignar o trasladar a un trabajador sin requisitos SST vigentes. " +
                        "Al marcar el requisito como vigente, la alerta se resuelve y el encargado puede continuar.";
            nota.ForeColor = Color.DimGray;
            nota.AutoSize = false;
            nota.Height = 40;
            nota.Dock = DockStyle.Bottom;
            nota.Padding = new Padding(8, 4, 8, 0);

            Controls.Add(grid);
            Controls.Add(nota);
            Controls.Add(barra);
            cargando = false;
            Cargar();
        }

        void Cargar()
        {
            if (cargando) return;
            try
            {
                grid.Rows.Clear();
                foreach (EstadoSstTrabajador e in Servicio.ListarEstadosSst(Sesion.Usuario, chkSoloAlertas.Checked))
                    Ui.AgregarFila(grid, e.TrabajadorId, e.Nombre, e.Cedula,
                        e.SstHabilitado ? "Habilitado" : "Con requisito pendiente", e.Alertas);
            }
            catch (Exception ex)
            {
                Ui.Error("No se pudieron cargar los trabajadores:\n\n" + ex.Message);
            }
        }

        void Cambiar(bool vigente)
        {
            int id = Ui.IdSeleccionado(grid);
            if (id == 0) { Ui.Info("Seleccione un trabajador de la lista."); return; }
            try
            {
                Resultado r = Servicio.CambiarSst(Sesion.Usuario, id, vigente);
                if (r.Ok) Ui.Info(r.Mensaje); else Ui.Error(r.Texto());
                Cargar();
            }
            catch (Exception ex)
            {
                Ui.Error("Error al actualizar el estado SST:\n\n" + ex.Message);
            }
        }
    }
}
