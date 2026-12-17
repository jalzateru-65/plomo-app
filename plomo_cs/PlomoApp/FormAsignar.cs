using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace PlomoApp
{
    /// <summary>HU02: asignar un trabajador a una obra activa, eligiendo su rol y la fecha de inicio.</summary>
    public class FormAsignar : FormBase
    {
        readonly Obra obra;
        ComboBox cmbTrabajador, cmbRol;
        DateTimePicker dtpInicio;
        Label lblTarifa;
        readonly Dictionary<int, Trabajador> trabajadores = new Dictionary<int, Trabajador>();
        readonly Dictionary<string, Control> campos = new Dictionary<string, Control>();

        public FormAsignar(Obra obra)
        {
            this.obra = obra;
            Ui.ConfigurarDialogo(this, "Asignar personal - " + obra.Codigo, 520, 320);

            cmbTrabajador = new ComboBox();
            cmbTrabajador.DropDownStyle = ComboBoxStyle.DropDownList;
            cmbTrabajador.SelectedIndexChanged += delegate { MostrarTarifa(); };

            Button btnNuevo = Ui.Boton("Nuevo trabajador...", delegate { NuevoTrabajador(); });

            cmbRol = new ComboBox();
            cmbRol.DropDownStyle = ComboBoxStyle.DropDownList;
            cmbRol.Items.Add(new Opcion(null, 0, "(seleccione)"));
            foreach (string p in Perfiles.Todos) cmbRol.Items.Add(new Opcion(p, 0, Perfiles.Nombre(p)));
            cmbRol.SelectedIndex = 0;

            dtpInicio = new DateTimePicker();
            dtpInicio.Format = DateTimePickerFormat.Short;
            dtpInicio.ShowCheckBox = true;
            dtpInicio.Checked = true;
            dtpInicio.Value = DateTime.Today;

            lblTarifa = new Label();
            lblTarifa.AutoSize = true;
            lblTarifa.ForeColor = Color.DimGray;

            TableLayoutPanel t = Ui.TablaCampos();
            Ui.Fila(t, "Trabajador *", cmbTrabajador);
            Ui.Fila(t, "", btnNuevo);
            Ui.Fila(t, "Rol en la obra *", cmbRol);
            Ui.Fila(t, "Fecha de inicio *", dtpInicio);
            Ui.Fila(t, "Tarifa asociada", lblTarifa);

            campos["trabajador"] = cmbTrabajador;
            campos["sst"] = cmbTrabajador;
            campos["rol"] = cmbRol;
            campos["fecha"] = dtpInicio;

            FlowLayoutPanel botones = Ui.BarraBotones(DockStyle.Bottom);
            botones.FlowDirection = FlowDirection.RightToLeft;
            botones.Controls.Add(Ui.Boton("Cancelar", delegate { DialogResult = DialogResult.Cancel; }));
            botones.Controls.Add(Ui.Boton("Asignar", delegate { Asignar(); }));

            Controls.Add(t);
            Controls.Add(botones);

            CargarTrabajadores(0);
        }

        void CargarTrabajadores(int seleccionarId)
        {
            try
            {
                trabajadores.Clear();
                cmbTrabajador.Items.Clear();
                cmbTrabajador.Items.Add(new Opcion(null, 0, "(seleccione)"));
                foreach (Trabajador t in Repo.ListarTrabajadores(true))
                {
                    trabajadores[t.Id] = t;
                    Opcion o = new Opcion(null, t.Id, t.Nombre + " (" + t.Cedula + ")");
                    cmbTrabajador.Items.Add(o);
                    if (t.Id == seleccionarId) cmbTrabajador.SelectedItem = o;
                }
                if (cmbTrabajador.SelectedItem == null) cmbTrabajador.SelectedIndex = 0;
                MostrarTarifa();
            }
            catch (Exception ex)
            {
                Ui.Error("No se pudieron cargar los trabajadores:\n\n" + ex.Message);
            }
        }

        void MostrarTarifa()
        {
            Opcion o = cmbTrabajador.SelectedItem as Opcion;
            Trabajador t;
            if (o != null && trabajadores.TryGetValue(o.Id, out t))
                lblTarifa.Text = "Salario base " + Ui.Dinero(t.SalarioBase) + "  -  SST: " + t.EstadoSst;
            else
                lblTarifa.Text = "";
        }

        void NuevoTrabajador()
        {
            using (FormTrabajadorEditor f = new FormTrabajadorEditor(0))
            {
                if (f.ShowDialog(this) == DialogResult.OK) CargarTrabajadores(f.IdGuardado);
            }
        }

        void Asignar()
        {
            Ui.LimpiarMarcas(campos.Values);

            Opcion tr = cmbTrabajador.SelectedItem as Opcion;
            Opcion ro = cmbRol.SelectedItem as Opcion;
            DateTime? inicio = null;
            if (dtpInicio.Checked) inicio = dtpInicio.Value.Date;

            try
            {
                Resultado r = Servicio.Asignar(Sesion.Usuario, obra.Id,
                    tr == null ? 0 : tr.Id, ro == null ? null : ro.Valor, inicio);

                if (r.Ok)
                {
                    Ui.Info(r.Mensaje);
                    DialogResult = DialogResult.OK;
                    return;
                }

                Ui.MarcarErrores(r, campos);

                if (r.Choque != null)
                {
                    // HU02 escenario 2: alerta y opción de solicitar traslado.
                    if (Ui.Confirmar(r.Texto() + "\r\n\r\n¿Desea solicitar un traslado entre obras?"))
                    {
                        using (FormSolicitudTraslado f = new FormSolicitudTraslado(tr == null ? 0 : tr.Id, obra.Id, inicio))
                        {
                            if (f.ShowDialog(this) == DialogResult.OK) DialogResult = DialogResult.Cancel;
                        }
                    }
                    return;
                }

                Ui.Error("No se pudo asignar al trabajador:\n\n" + r.Texto());
            }
            catch (Exception ex)
            {
                Ui.Error("Error al asignar al trabajador:\n\n" + ex.Message);
            }
        }
    }
}
