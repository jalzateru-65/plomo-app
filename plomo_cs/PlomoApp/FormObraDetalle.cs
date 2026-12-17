using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace PlomoApp
{
    /// <summary>
    /// Detalle de una obra: requerimientos de personal (HU01 esc. 2) y
    /// personal asignado (HU02 esc. 1 y 3).
    /// </summary>
    public class FormObraDetalle : FormBase
    {
        readonly int obraId;
        Obra obra;
        Label lblInfo;
        DataGridView gridReq, gridPersonal;
        FlowLayoutPanel panelReq, panelBotones;
        readonly List<Button> botonesGestion = new List<Button>();
        Button btnCostos;
        ComboBox cmbPerfil;
        NumericUpDown numCantidad;

        public FormObraDetalle(int obraId)
        {
            this.obraId = obraId;
            Text = "Detalle de la obra";
            ClientSize = new Size(1000, 640);
            MinimumSize = new Size(800, 500);
            StartPosition = FormStartPosition.CenterParent;

            lblInfo = new Label();
            lblInfo.AutoSize = true;
            lblInfo.Padding = new Padding(4);

            gridReq = Ui.Grilla("Perfil", "Requeridos", "Asignados");
            gridReq.Dock = DockStyle.Fill;

            cmbPerfil = new ComboBox();
            cmbPerfil.DropDownStyle = ComboBoxStyle.DropDownList;
            foreach (string p in Perfiles.Todos) cmbPerfil.Items.Add(new Opcion(p, 0, Perfiles.Nombre(p)));
            cmbPerfil.SelectedIndex = 0;
            cmbPerfil.Width = 200;
            numCantidad = new NumericUpDown();
            numCantidad.Minimum = 0;
            numCantidad.Maximum = 999;
            numCantidad.Width = 70;

            Label lblDefinir = new Label();
            lblDefinir.Text = "Definir o actualizar cupo:";
            lblDefinir.AutoSize = true;
            lblDefinir.Margin = new Padding(3, 7, 3, 3);

            panelReq = new FlowLayoutPanel();
            panelReq.AutoSize = true;
            panelReq.Controls.Add(lblDefinir);
            panelReq.Controls.Add(cmbPerfil);
            panelReq.Controls.Add(numCantidad);
            panelReq.Controls.Add(Ui.Boton("Guardar requerimiento", delegate { GuardarRequerimiento(); }));

            gridPersonal = Ui.Grilla("Trabajador", "Cédula", "Rol en la obra", "Estado SST", "Inicio", "Hasta", "Tarifa (salario base)");
            gridPersonal.Dock = DockStyle.Fill;

            panelBotones = new FlowLayoutPanel();
            panelBotones.AutoSize = true;
            botonesGestion.Add(Ui.Boton("Asignar trabajador", delegate { Asignar(); }));
            botonesGestion.Add(Ui.Boton("Registro diario de horas...", delegate { RegistroDiario(); }));
            botonesGestion.Add(Ui.Boton("Novedades e incapacidades...", delegate { Novedades(); }));
            botonesGestion.Add(Ui.Boton("Solicitar traslado...", delegate { SolicitarTraslado(); }));
            foreach (Button b in botonesGestion) panelBotones.Controls.Add(b);
            btnCostos = Ui.Boton("Ingresos y costos...", delegate { Costos(); });
            panelBotones.Controls.Add(btnCostos);
            panelBotones.Controls.Add(Ui.Boton("Cerrar", delegate { Close(); }));

            TableLayoutPanel t = new TableLayoutPanel();
            t.Dock = DockStyle.Fill;
            t.ColumnCount = 1;
            t.RowCount = 7;
            t.Padding = new Padding(8);
            t.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            t.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            t.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            t.RowStyles.Add(new RowStyle(SizeType.Absolute, 120));
            t.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            t.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            t.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            t.RowStyles.Add(new RowStyle(SizeType.AutoSize));

            t.Controls.Add(lblInfo, 0, 0);
            t.Controls.Add(Ui.Titulo("Requerimientos de personal"), 0, 1);
            t.Controls.Add(gridReq, 0, 2);
            t.Controls.Add(panelReq, 0, 3);
            t.Controls.Add(Ui.Titulo("Personal asignado"), 0, 4);
            t.Controls.Add(gridPersonal, 0, 5);
            t.Controls.Add(panelBotones, 0, 6);
            Controls.Add(t);

            Cargar();
        }

        void Cargar()
        {
            try
            {
                obra = Repo.ObtenerObra(obraId);
                if (obra == null) { Ui.Error("La obra ya no existe."); Close(); return; }

                Text = "Obra " + obra.Codigo + " - " + obra.Nombre;
                lblInfo.Text =
                    "Sede: " + obra.Sede + "      Estado: " + EstadosObra.Nombre(obra.Estado) +
                    "      Encargado: " + obra.EncargadoNombre + "\r\n" +
                    "Presupuesto del contrato: " + Ui.Dinero(obra.Presupuesto) +
                    "      Costos fijos base: " + Ui.Dinero(obra.CostosFijos) +
                    "      Inicio: " + Ui.FechaCorta(obra.FechaInicio);

                bool puede = Servicio.PuedeGestionar(Sesion.Usuario, obra);
                panelReq.Visible = puede;
                foreach (Button b in botonesGestion) b.Visible = puede;
                string rol = Sesion.Usuario.Rol;
                btnCostos.Visible = rol == Roles.CEO || rol == Roles.Contador || rol == Roles.SST;

                DateTime hoy = DateTime.Today;

                gridReq.Rows.Clear();
                foreach (Requerimiento q in Repo.Requerimientos(obraId, hoy))
                    Ui.AgregarFila(gridReq, 0, Perfiles.Nombre(q.Perfil), q.Cantidad, q.Asignados);

                gridPersonal.Rows.Clear();
                foreach (Asignacion a in Repo.AsignacionesVigentes(obraId, hoy))
                {
                    Ui.AgregarFila(gridPersonal, a.TrabajadorId, a.TrabajadorNombre, a.Cedula, Perfiles.Nombre(a.Perfil),
                        a.EstadoSst, Ui.FechaCorta(a.FechaInicio),
                        a.FechaFin.HasValue ? Ui.FechaCorta(a.FechaFin.Value) : "Vigente", Ui.Dinero(a.Tarifa));
                }
            }
            catch (Exception ex)
            {
                Ui.Error("No se pudo cargar la obra:\n\n" + ex.Message);
            }
        }

        void GuardarRequerimiento()
        {
            Opcion p = cmbPerfil.SelectedItem as Opcion;
            try
            {
                Resultado r = Servicio.GuardarRequerimiento(Sesion.Usuario, obraId,
                    p == null ? null : p.Valor, (int)numCantidad.Value);
                if (!r.Ok) { Ui.Error(r.Texto()); return; }
                Ui.Info(r.Mensaje);
                Cargar();
            }
            catch (Exception ex)
            {
                Ui.Error("Error al guardar el requerimiento:\n\n" + ex.Message);
            }
        }

        void RegistroDiario()
        {
            using (FormRegistroDiario f = new FormRegistroDiario(obra)) { f.ShowDialog(this); }
            Cargar();
        }

        void Novedades()
        {
            using (FormNovedad f = new FormNovedad(obra)) { f.ShowDialog(this); }
            Cargar();
        }

        void SolicitarTraslado()
        {
            int trabajadorId = Ui.IdSeleccionado(gridPersonal);   // si hay un trabajador seleccionado, se precarga
            using (FormSolicitudTraslado f = new FormSolicitudTraslado(trabajadorId, 0, null)) { f.ShowDialog(this); }
        }

        void Costos()
        {
            using (FormCostosObra f = new FormCostosObra(obra)) { f.ShowDialog(this); }
        }

        void Asignar()
        {
            using (FormAsignar f = new FormAsignar(obra))
            {
                if (f.ShowDialog(this) == DialogResult.OK) Cargar();
            }
        }
    }
}
