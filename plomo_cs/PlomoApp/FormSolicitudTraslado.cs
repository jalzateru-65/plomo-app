using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace PlomoApp
{
    /// <summary>HU03: solicitar el traslado de un trabajador a otra obra (queda pendiente hasta que el CEO lo apruebe).</summary>
    public class FormSolicitudTraslado : FormBase
    {
        ComboBox cmbTrabajador, cmbDestino;
        DateTimePicker dtpFecha;
        TextBox txtMotivo;
        Label lblOrigen;
        bool cargando = true;
        readonly Dictionary<string, Control> campos = new Dictionary<string, Control>();

        public FormSolicitudTraslado(int trabajadorId, int destinoObraId, DateTime? fecha)
        {
            Ui.ConfigurarDialogo(this, "Solicitar traslado entre obras", 560, 360);

            cmbTrabajador = new ComboBox();
            cmbTrabajador.DropDownStyle = ComboBoxStyle.DropDownList;
            cmbTrabajador.Items.Add(new Opcion(null, 0, "(seleccione)"));

            cmbDestino = new ComboBox();
            cmbDestino.DropDownStyle = ComboBoxStyle.DropDownList;
            cmbDestino.Items.Add(new Opcion(null, 0, "(seleccione)"));

            try
            {
                foreach (Trabajador t in Repo.ListarTrabajadores(true))
                {
                    Opcion o = new Opcion(null, t.Id, t.Nombre + " (" + t.Cedula + ")");
                    cmbTrabajador.Items.Add(o);
                    if (t.Id == trabajadorId) cmbTrabajador.SelectedItem = o;
                }
                foreach (Obra ob in Repo.ListarObras(0))
                {
                    if (ob.Estado != EstadosObra.Activa) continue;
                    Opcion o = new Opcion(null, ob.Id, ob.Codigo + " - " + ob.Nombre);
                    cmbDestino.Items.Add(o);
                    if (ob.Id == destinoObraId) cmbDestino.SelectedItem = o;
                }
            }
            catch (Exception ex)
            {
                Ui.Error("No se pudieron cargar los datos:\n\n" + ex.Message);
            }
            if (cmbTrabajador.SelectedItem == null) cmbTrabajador.SelectedIndex = 0;
            if (cmbDestino.SelectedItem == null) cmbDestino.SelectedIndex = 0;

            dtpFecha = new DateTimePicker();
            dtpFecha.Format = DateTimePickerFormat.Short;
            dtpFecha.ShowCheckBox = true;
            dtpFecha.Checked = true;
            dtpFecha.Value = fecha.HasValue ? fecha.Value : Reloj.Hoy();

            txtMotivo = new TextBox();
            lblOrigen = new Label();
            lblOrigen.AutoSize = true;
            lblOrigen.ForeColor = Color.DimGray;

            TableLayoutPanel t2 = Ui.TablaCampos();
            Ui.Fila(t2, "Trabajador *", cmbTrabajador);
            Ui.Fila(t2, "Obra de origen", lblOrigen);
            Ui.Fila(t2, "Obra de destino *", cmbDestino);
            Ui.Fila(t2, "Aplica desde *", dtpFecha);
            Ui.Fila(t2, "Motivo", txtMotivo);

            campos["trabajador"] = cmbTrabajador;
            campos["sst"] = cmbTrabajador;
            campos["destino"] = cmbDestino;
            campos["fecha"] = dtpFecha;
            campos["motivo"] = txtMotivo;

            FlowLayoutPanel botones = Ui.BarraBotones(DockStyle.Bottom);
            botones.FlowDirection = FlowDirection.RightToLeft;
            botones.Controls.Add(Ui.Boton("Cancelar", delegate { DialogResult = DialogResult.Cancel; }));
            botones.Controls.Add(Ui.Boton("Solicitar traslado", delegate { Solicitar(); }));

            Label nota = new Label();
            nota.Text = "El traslado queda pendiente hasta que el CEO / Contratista lo apruebe.\r\nUna vez aprobado, el trabajador cuenta en la obra de origen hasta el día anterior\r\ny en la de destino desde la fecha indicada.";
            nota.ForeColor = Color.DimGray;
            nota.AutoSize = true;
            nota.Dock = DockStyle.Bottom;
            nota.Padding = new Padding(12, 0, 0, 6);

            Controls.Add(t2);
            Controls.Add(nota);
            Controls.Add(botones);

            cmbTrabajador.SelectedIndexChanged += delegate { MostrarOrigen(); };
            dtpFecha.ValueChanged += delegate { MostrarOrigen(); };
            cargando = false;
            MostrarOrigen();
        }

        void MostrarOrigen()
        {
            if (cargando) return;
            Opcion tr = cmbTrabajador.SelectedItem as Opcion;
            if (tr == null || tr.Id == 0 || !dtpFecha.Checked) { lblOrigen.Text = ""; return; }
            try
            {
                Asignacion a = Repo.AsignacionVigenteEn(tr.Id, dtpFecha.Value.Date.AddDays(-1));
                lblOrigen.Text = a == null ? "Sin asignación vigente el día anterior a la fecha" : a.ObraNombre;
            }
            catch (Exception)
            {
                lblOrigen.Text = "";
            }
        }

        void Solicitar()
        {
            Ui.LimpiarMarcas(campos.Values);
            Opcion tr = cmbTrabajador.SelectedItem as Opcion;
            Opcion de = cmbDestino.SelectedItem as Opcion;
            DateTime? fecha = null;
            if (dtpFecha.Checked) fecha = dtpFecha.Value.Date;

            try
            {
                Resultado r = Servicio.SolicitarTraslado(Sesion.Usuario, tr == null ? 0 : tr.Id, de == null ? 0 : de.Id, fecha, txtMotivo.Text);
                if (!r.Ok)
                {
                    Ui.MarcarErrores(r, campos);
                    Ui.Error("No se pudo registrar la solicitud:\n\n" + r.Texto());
                    return;
                }
                Ui.Info(r.Mensaje);
                DialogResult = DialogResult.OK;
            }
            catch (Exception ex)
            {
                Ui.Error("Error al registrar la solicitud:\n\n" + ex.Message);
            }
        }
    }
}
