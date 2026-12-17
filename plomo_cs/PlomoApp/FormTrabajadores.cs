using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace PlomoApp
{
    /// <summary>Listado de trabajadores (mamposteros y ayudantes) con alta y edición.</summary>
    public class FormTrabajadores : FormBase
    {
        DataGridView grid;

        public FormTrabajadores()
        {
            Text = "Trabajadores";
            ClientSize = new Size(900, 480);
            MinimumSize = new Size(700, 350);
            StartPosition = FormStartPosition.CenterParent;

            FlowLayoutPanel barra = Ui.BarraBotones(DockStyle.Top);
            barra.Controls.Add(Ui.Boton("Nuevo trabajador", delegate { Nuevo(); }));
            barra.Controls.Add(Ui.Boton("Editar", delegate { Editar(); }));
            barra.Controls.Add(Ui.Boton("Cerrar", delegate { Close(); }));

            grid = Ui.Grilla("Cédula", "Nombre", "Salario base", "Fecha de ingreso", "Activo", "Estado SST");
            grid.Dock = DockStyle.Fill;
            grid.CellDoubleClick += delegate { Editar(); };

            Controls.Add(grid);
            Controls.Add(barra);
            Cargar();
        }

        void Cargar()
        {
            try
            {
                grid.Rows.Clear();
                foreach (Trabajador t in Repo.ListarTrabajadores(false))
                {
                    Ui.AgregarFila(grid, t.Id, t.Cedula, t.Nombre, Ui.Dinero(t.SalarioBase),
                        Ui.FechaCorta(t.FechaIngreso), t.Activo ? "Sí" : "No", t.EstadoSst);
                }
            }
            catch (Exception ex)
            {
                Ui.Error("No se pudieron cargar los trabajadores:\n\n" + ex.Message);
            }
        }

        void Nuevo()
        {
            using (FormTrabajadorEditor f = new FormTrabajadorEditor(0))
            {
                if (f.ShowDialog(this) == DialogResult.OK) Cargar();
            }
        }

        void Editar()
        {
            int id = Ui.IdSeleccionado(grid);
            if (id == 0) { Ui.Info("Seleccione un trabajador de la lista."); return; }
            using (FormTrabajadorEditor f = new FormTrabajadorEditor(id))
            {
                if (f.ShowDialog(this) == DialogResult.OK) Cargar();
            }
        }
    }
}
