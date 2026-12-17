using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace PlomoApp
{
    /// <summary>HU02: registrar o editar un trabajador (mampostero o ayudante).</summary>
    public class FormTrabajadorEditor : FormBase
    {
        readonly int trabajadorId;
        TextBox txtCedula, txtNombre, txtTelefono, txtSalario;
        CampoDireccion dirDireccion;
        DateTimePicker dtpIngreso;
        CheckBox chkActivo, chkSst;
        readonly Dictionary<string, Control> campos = new Dictionary<string, Control>();

        /// <summary>Id del trabajador guardado (para seleccionarlo al volver a la ventana anterior).</summary>
        public int IdGuardado;

        public FormTrabajadorEditor(int trabajadorId)
        {
            this.trabajadorId = trabajadorId;
            Ui.ConfigurarDialogo(this, trabajadorId == 0 ? "Nuevo trabajador" : "Editar trabajador", 520, 600);

            txtCedula = new TextBox();
            txtNombre = new TextBox();
            txtTelefono = new TextBox();
            dirDireccion = new CampoDireccion();
            txtSalario = new TextBox();
            dtpIngreso = new DateTimePicker();
            dtpIngreso.Format = DateTimePickerFormat.Short;
            dtpIngreso.Value = DateTime.Today;

            chkActivo = new CheckBox();
            chkActivo.Text = "Activo en la empresa";
            chkActivo.Checked = true;

            chkSst = new CheckBox();
            chkSst.Text = "Inducción y requisitos SST vigentes";
            chkSst.Enabled = Sesion.Usuario.Rol == Roles.CEO;   // lo asumirá el profesional SST (HU05)

            TableLayoutPanel t = Ui.TablaCampos();
            Ui.Fila(t, "Cédula *", txtCedula);
            Ui.Fila(t, "Nombre completo *", txtNombre);
            Ui.Fila(t, "Teléfono", txtTelefono);
            Ui.Fila(t, "Dirección", dirDireccion);
            Ui.Fila(t, "Salario base mensual *", txtSalario);
            Ui.Fila(t, "Fecha de ingreso", dtpIngreso);
            Ui.Fila(t, "Estado", chkActivo);
            Ui.Fila(t, "SST", chkSst);

            campos["cedula"] = txtCedula;
            campos["nombre"] = txtNombre;
            campos["telefono"] = txtTelefono;
            campos["direccion"] = dirDireccion;
            campos["salario"] = txtSalario;

            FlowLayoutPanel botones = Ui.BarraBotones(DockStyle.Bottom);
            botones.FlowDirection = FlowDirection.RightToLeft;
            botones.Controls.Add(Ui.Boton("Cancelar", delegate { DialogResult = DialogResult.Cancel; }));
            botones.Controls.Add(Ui.Boton("Guardar", delegate { Guardar(); }));

            Controls.Add(t);
            Controls.Add(botones);

            if (trabajadorId != 0) Cargar();
        }

        void Cargar()
        {
            Trabajador tr = Repo.ObtenerTrabajador(trabajadorId);
            if (tr == null) return;
            txtCedula.Text = tr.Cedula;
            txtNombre.Text = tr.Nombre;
            txtTelefono.Text = tr.Telefono;
            dirDireccion.Valor = tr.Direccion;
            txtSalario.Text = tr.SalarioBase.HasValue ? tr.SalarioBase.Value.ToString("0.##") : "";
            dtpIngreso.Value = tr.FechaIngreso;
            chkActivo.Checked = tr.Activo;
            chkSst.Checked = tr.SstHabilitado;
        }

        void Guardar()
        {
            Ui.LimpiarMarcas(campos.Values);

            Trabajador tr = new Trabajador();
            tr.Id = trabajadorId;
            tr.Cedula = txtCedula.Text;
            tr.Nombre = txtNombre.Text;
            tr.Telefono = txtTelefono.Text;
            tr.Direccion = dirDireccion.Valor;
            tr.SalarioBase = Ui.LeerDecimal(txtSalario.Text);
            tr.FechaIngreso = dtpIngreso.Value.Date;
            tr.Activo = chkActivo.Checked;
            tr.SstHabilitado = chkSst.Checked;

            try
            {
                Resultado r = Servicio.GuardarTrabajador(Sesion.Usuario, tr);
                if (!r.Ok)
                {
                    Ui.MarcarErrores(r, campos);
                    Ui.Error("No se pudo guardar el trabajador. Revise los campos marcados:\n\n" + r.Texto());
                    return;
                }
                IdGuardado = r.Id;
                Ui.Info(r.Mensaje);
                DialogResult = DialogResult.OK;
            }
            catch (Exception ex)
            {
                Ui.Error("Error al guardar el trabajador:\n\n" + ex.Message);
            }
        }
    }
}
