using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace PlomoApp
{
    /// <summary>HU01: registrar o editar una obra (solo CEO / Contratista).</summary>
    public class FormObraEditor : FormBase
    {
        readonly int obraId;
        TextBox txtCodigo, txtNombre, txtPresupuesto, txtCostos;
        CampoDireccion dirSede;
        DateTimePicker dtpInicio;
        ComboBox cmbEstado, cmbEncargado, cmbActividad;
        readonly Dictionary<string, Control> campos = new Dictionary<string, Control>();

        public FormObraEditor(int obraId)
        {
            this.obraId = obraId;
            Ui.ConfigurarDialogo(this, obraId == 0 ? "Nueva obra" : "Editar obra", 520, 600);

            txtCodigo = new TextBox();
            txtNombre = new TextBox();
            dirSede = new CampoDireccion();
            txtPresupuesto = new TextBox();
            txtCostos = new TextBox();
            dtpInicio = new DateTimePicker();
            dtpInicio.Format = DateTimePickerFormat.Short;

            cmbEstado = new ComboBox();
            cmbEstado.DropDownStyle = ComboBoxStyle.DropDownList;
            foreach (string e in EstadosObra.Todos) cmbEstado.Items.Add(new Opcion(e, 0, EstadosObra.Nombre(e)));
            cmbEstado.SelectedIndex = 0;
            cmbEstado.Enabled = obraId != 0;   // una obra nueva siempre queda activa

            cmbActividad = new ComboBox();
            cmbActividad.DropDownStyle = ComboBoxStyle.DropDownList;
            foreach (string a in TiposActividad.Todos) cmbActividad.Items.Add(new Opcion(a, 0, TiposActividad.Nombre(a)));
            cmbActividad.SelectedIndex = 0;

            cmbEncargado = new ComboBox();
            cmbEncargado.DropDownStyle = ComboBoxStyle.DropDownList;
            cmbEncargado.Items.Add(new Opcion(null, 0, "(seleccione)"));
            foreach (Usuario u in Repo.Encargados()) cmbEncargado.Items.Add(new Opcion(null, u.Id, u.Nombre));
            cmbEncargado.SelectedIndex = 0;

            TableLayoutPanel t = Ui.TablaCampos();
            Ui.Fila(t, "Código *", txtCodigo);
            Ui.Fila(t, "Nombre del proyecto *", txtNombre);
            Ui.Fila(t, "Sede / dirección *", dirSede);
            Ui.Fila(t, "Presupuesto del contrato *", txtPresupuesto);
            Ui.Fila(t, "Costos fijos base *", txtCostos);
            Ui.Fila(t, "Fecha de inicio", dtpInicio);
            Ui.Fila(t, "Estado", cmbEstado);
            Ui.Fila(t, "Actividad principal", cmbActividad);
            Ui.Fila(t, "Encargado responsable *", cmbEncargado);

            campos["codigo"] = txtCodigo;
            campos["nombre"] = txtNombre;
            campos["sede"] = dirSede;
            campos["presupuesto"] = txtPresupuesto;
            campos["costos"] = txtCostos;
            campos["encargado"] = cmbEncargado;

            FlowLayoutPanel botones = Ui.BarraBotones(DockStyle.Bottom);
            botones.FlowDirection = FlowDirection.RightToLeft;
            botones.Controls.Add(Ui.Boton("Cancelar", delegate { DialogResult = DialogResult.Cancel; }));
            botones.Controls.Add(Ui.Boton("Guardar", delegate { Guardar(); }));

            Label nota = new Label();
            nota.Text = "* Campos obligatorios";
            nota.ForeColor = Color.DimGray;
            nota.AutoSize = true;
            nota.Dock = DockStyle.Bottom;
            nota.Padding = new Padding(12, 0, 0, 0);

            Controls.Add(t);
            Controls.Add(nota);
            Controls.Add(botones);

            if (obraId != 0) CargarObra();
        }

        void CargarObra()
        {
            Obra o = Repo.ObtenerObra(obraId);
            if (o == null) return;
            txtCodigo.Text = o.Codigo;
            txtNombre.Text = o.Nombre;
            dirSede.Valor = o.Sede;
            txtPresupuesto.Text = o.Presupuesto.HasValue ? o.Presupuesto.Value.ToString("0.##") : "";
            txtCostos.Text = o.CostosFijos.HasValue ? o.CostosFijos.Value.ToString("0.##") : "";
            dtpInicio.Value = o.FechaInicio;
            foreach (object item in cmbEstado.Items)
                if (((Opcion)item).Valor == o.Estado) cmbEstado.SelectedItem = item;
            foreach (object item in cmbEncargado.Items)
                if (((Opcion)item).Id == o.EncargadoId) cmbEncargado.SelectedItem = item;
            foreach (object item in cmbActividad.Items)
                if (((Opcion)item).Valor == o.Actividad) cmbActividad.SelectedItem = item;
        }

        void Guardar()
        {
            Ui.LimpiarMarcas(campos.Values);

            Obra o = new Obra();
            o.Id = obraId;
            o.Codigo = txtCodigo.Text;
            o.Nombre = txtNombre.Text;
            o.Sede = dirSede.Valor;
            o.Presupuesto = Ui.LeerDecimal(txtPresupuesto.Text);
            o.CostosFijos = Ui.LeerDecimal(txtCostos.Text);
            o.FechaInicio = dtpInicio.Value.Date;
            o.Estado = ((Opcion)cmbEstado.SelectedItem).Valor;
            o.Actividad = ((Opcion)cmbActividad.SelectedItem).Valor;
            Opcion enc = cmbEncargado.SelectedItem as Opcion;
            o.EncargadoId = enc == null ? 0 : enc.Id;

            try
            {
                Resultado r = Servicio.GuardarObra(Sesion.Usuario, o);
                if (!r.Ok)
                {
                    Ui.MarcarErrores(r, campos);
                    Ui.Error("No se pudo guardar la obra. Revise los campos marcados:\n\n" + r.Texto());
                    return;
                }
                Ui.Info(r.Mensaje);
                DialogResult = DialogResult.OK;
            }
            catch (Exception ex)
            {
                Ui.Error("Error al guardar la obra:\n\n" + ex.Message);
            }
        }
    }
}
