using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace PlomoApp
{
    /// <summary>HU05 escenario 1: requerimientos de seguridad (dotación, EPP, medidas) de una obra.</summary>
    public class FormRequerimientosSst : FormBase
    {
        readonly Obra obra;
        DataGridView grid;
        ComboBox cmbTipo;
        TextBox txtDescripcion;
        readonly Dictionary<string, Control> campos = new Dictionary<string, Control>();

        public FormRequerimientosSst(Obra obra)
        {
            this.obra = obra;
            Text = "Requerimientos de seguridad - " + obra.Codigo + " " + obra.Nombre;
            ClientSize = new Size(900, 480);
            MinimumSize = new Size(700, 350);
            StartPosition = FormStartPosition.CenterParent;

            grid = Ui.Grilla("Tipo", "Descripción", "Registró", "Fecha");
            grid.Dock = DockStyle.Fill;

            Controls.Add(grid);

            if (Sesion.Usuario.Rol == Roles.SST)
            {
                cmbTipo = new ComboBox();
                cmbTipo.DropDownStyle = ComboBoxStyle.DropDownList;
                cmbTipo.Width = 280;
                cmbTipo.Items.Add(new Opcion(null, 0, "(tipo de requerimiento)"));
                foreach (string t in TiposRequerimientoSst.Todos) cmbTipo.Items.Add(new Opcion(t, 0, TiposRequerimientoSst.Nombre(t)));
                cmbTipo.SelectedIndex = 0;

                txtDescripcion = new TextBox();
                txtDescripcion.Width = 320;
                txtDescripcion.PlaceholderText = "Ej. Arnés y línea de vida para trabajo en alturas";

                campos["tipo"] = cmbTipo;
                campos["descripcion"] = txtDescripcion;

                FlowLayoutPanel entrada = new FlowLayoutPanel();
                entrada.Dock = DockStyle.Bottom;
                entrada.Height = 52;
                entrada.Padding = new Padding(8);
                entrada.Controls.Add(cmbTipo);
                entrada.Controls.Add(txtDescripcion);
                entrada.Controls.Add(Ui.Boton("Agregar requerimiento", delegate { Agregar(); }));
                Controls.Add(entrada);
            }

            FlowLayoutPanel barra = Ui.BarraBotones(DockStyle.Top);
            barra.Controls.Add(Ui.Boton("Cerrar", delegate { Close(); }));
            Controls.Add(barra);
            Cargar();
        }

        void Cargar()
        {
            try
            {
                grid.Rows.Clear();
                foreach (RequerimientoSst q in Repo.RequerimientosSst(obra.Id))
                    Ui.AgregarFila(grid, q.Id, TiposRequerimientoSst.Nombre(q.Tipo), q.Descripcion, q.RegistradoPor, q.FechaRegistro);
            }
            catch (Exception ex)
            {
                Ui.Error("No se pudieron cargar los requerimientos:\n\n" + ex.Message);
            }
        }

        void Agregar()
        {
            Ui.LimpiarMarcas(campos.Values);
            Opcion t = cmbTipo.SelectedItem as Opcion;
            try
            {
                Resultado r = Servicio.RegistrarRequerimientoSst(Sesion.Usuario, obra.Id, t == null ? null : t.Valor, txtDescripcion.Text);
                if (!r.Ok)
                {
                    Ui.MarcarErrores(r, campos);
                    Ui.Error(r.Texto());
                    return;
                }
                txtDescripcion.Text = "";
                Cargar();
            }
            catch (Exception ex)
            {
                Ui.Error("Error al guardar el requerimiento:\n\n" + ex.Message);
            }
        }
    }
}
