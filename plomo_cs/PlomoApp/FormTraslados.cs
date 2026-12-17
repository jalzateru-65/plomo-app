using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace PlomoApp
{
    /// <summary>HU03: solicitudes e historial de traslados. El CEO aprueba o rechaza.</summary>
    public class FormTraslados : FormBase
    {
        DataGridView grid;
        ComboBox cmbFiltro;
        bool cargando = true;
        readonly Dictionary<int, Traslado> porId = new Dictionary<int, Traslado>();

        public FormTraslados()
        {
            Text = "Traslados de personal";
            ClientSize = new Size(1150, 520);
            MinimumSize = new Size(900, 380);
            StartPosition = FormStartPosition.CenterParent;

            Usuario u = Sesion.Usuario;
            FlowLayoutPanel barra = Ui.BarraBotones(DockStyle.Top);
            Button btnSolicitar = Ui.Boton("Solicitar traslado", delegate { Solicitar(); });
            Button btnAprobar = Ui.Boton("Aprobar", delegate { Aprobar(); });
            Button btnRechazar = Ui.Boton("Rechazar", delegate { Rechazar(); });
            btnAprobar.Visible = u.Rol == Roles.CEO;
            btnRechazar.Visible = u.Rol == Roles.CEO;

            cmbFiltro = new ComboBox();
            cmbFiltro.DropDownStyle = ComboBoxStyle.DropDownList;
            cmbFiltro.Width = 260;
            cmbFiltro.Items.Add(new Opcion(null, 0, "Historial de: (todos los trabajadores)"));
            try
            {
                foreach (Trabajador t in Repo.ListarTrabajadores(false))
                    cmbFiltro.Items.Add(new Opcion(null, t.Id, "Historial de: " + t.Nombre));
            }
            catch (Exception ex)
            {
                Ui.Error("No se pudieron cargar los trabajadores:\n\n" + ex.Message);
            }
            cmbFiltro.SelectedIndex = 0;
            cmbFiltro.SelectedIndexChanged += delegate { Cargar(); };

            barra.Controls.Add(btnSolicitar);
            barra.Controls.Add(btnAprobar);
            barra.Controls.Add(btnRechazar);
            barra.Controls.Add(cmbFiltro);
            barra.Controls.Add(Ui.Boton("Cerrar", delegate { Close(); }));

            grid = Ui.Grilla("Fecha", "Trabajador", "Obra origen", "Obra destino", "Estado", "Solicitó", "Fecha solicitud", "Decidió", "Fecha decisión", "Motivo");
            grid.Dock = DockStyle.Fill;

            Controls.Add(grid);
            Controls.Add(barra);
            btnSolicitar.Visible = u.Rol == Roles.CEO || u.Rol == Roles.Encargado;

            cargando = false;
            Cargar();
        }

        void Cargar()
        {
            if (cargando) return;
            try
            {
                Opcion f = cmbFiltro.SelectedItem as Opcion;
                porId.Clear();
                grid.Rows.Clear();
                foreach (Traslado t in Servicio.ListarTraslados(Sesion.Usuario, f == null ? 0 : f.Id))
                {
                    porId[t.Id] = t;
                    string motivo = t.Motivo;
                    if (!string.IsNullOrEmpty(t.MotivoDecision)) motivo = (string.IsNullOrEmpty(motivo) ? "" : motivo + " | ") + "Decisión: " + t.MotivoDecision;
                    Ui.AgregarFila(grid, t.Id, Ui.FechaCorta(t.Fecha), t.TrabajadorNombre, t.ObraOrigenNombre, t.ObraDestinoNombre,
                        EstadosTraslado.Nombre(t.Estado), t.SolicitadoPor, t.FechaSolicitud, t.DecididoPor, t.FechaDecision, motivo);
                }
            }
            catch (Exception ex)
            {
                Ui.Error("No se pudieron cargar los traslados:\n\n" + ex.Message);
            }
        }

        Traslado Seleccionado()
        {
            int id = Ui.IdSeleccionado(grid);
            Traslado t;
            if (id == 0 || !porId.TryGetValue(id, out t)) { Ui.Info("Seleccione un traslado de la lista."); return null; }
            return t;
        }

        void Solicitar()
        {
            using (FormSolicitudTraslado f = new FormSolicitudTraslado(0, 0, null))
            {
                if (f.ShowDialog(this) == DialogResult.OK) Cargar();
            }
        }

        void Aprobar()
        {
            Traslado t = Seleccionado();
            if (t == null) return;
            if (t.Estado != EstadosTraslado.Pendiente) { Ui.Info("Esta solicitud ya fue resuelta."); return; }
            if (!Ui.Confirmar("¿Aprobar el traslado de " + t.TrabajadorNombre + " a " + t.ObraDestinoNombre + " desde el " + Ui.FechaCorta(t.Fecha) + "?")) return;
            try
            {
                Resultado r = Servicio.AprobarTraslado(Sesion.Usuario, t.Id);
                if (r.Ok) Ui.Info(r.Mensaje); else Ui.Error(r.Texto());
                Cargar();
            }
            catch (Exception ex)
            {
                Ui.Error("Error al aprobar el traslado:\n\n" + ex.Message);
            }
        }

        void Rechazar()
        {
            Traslado t = Seleccionado();
            if (t == null) return;
            if (t.Estado != EstadosTraslado.Pendiente) { Ui.Info("Esta solicitud ya fue resuelta."); return; }
            string motivo = Ui.PedirTexto(this, "Rechazar traslado", "Motivo del rechazo (opcional):");
            if (motivo == null) return;
            try
            {
                Resultado r = Servicio.RechazarTraslado(Sesion.Usuario, t.Id, motivo);
                if (r.Ok) Ui.Info(r.Mensaje); else Ui.Error(r.Texto());
                Cargar();
            }
            catch (Exception ex)
            {
                Ui.Error("Error al rechazar el traslado:\n\n" + ex.Message);
            }
        }
    }
}
