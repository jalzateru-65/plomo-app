using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace PlomoApp
{
    /// <summary>HU04: registro diario de asistencia y horas (ordinarias y extras) de la cuadrilla de una obra.</summary>
    public class FormRegistroDiario : FormBase
    {
        readonly Obra obra;
        DateTimePicker dtpFecha;
        Label lblPeriodo, lblSeleccionado;
        DataGridView grid;
        CheckBox chkAsistio;
        TextBox txtOrd, txtExt;
        bool cargando = true;
        readonly Dictionary<string, Control> campos = new Dictionary<string, Control>();

        public FormRegistroDiario(Obra obra)
        {
            this.obra = obra;
            Text = "Registro diario - " + obra.Codigo + " " + obra.Nombre;
            ClientSize = new Size(1000, 600);
            MinimumSize = new Size(850, 480);
            StartPosition = FormStartPosition.CenterParent;

            dtpFecha = new DateTimePicker();
            dtpFecha.Format = DateTimePickerFormat.Short;
            dtpFecha.Value = Reloj.Hoy();
            dtpFecha.ValueChanged += delegate { Cargar(0); };

            lblPeriodo = new Label();
            lblPeriodo.AutoSize = true;
            lblPeriodo.Margin = new Padding(12, 7, 3, 3);

            FlowLayoutPanel barra = Ui.BarraBotones(DockStyle.Top);
            barra.Controls.Add(Ui.Texto("Fecha de la jornada:"));
            barra.Controls.Add(dtpFecha);
            barra.Controls.Add(Ui.Boton("Jornada estándar a los pendientes", delegate { JornadaEstandar(); }));
            barra.Controls.Add(lblPeriodo);

            grid = Ui.Grilla("Trabajador", "Rol en la obra", "Estado del día", "Asistió", "H. ordinarias", "H. extras", "Costo del día");
            grid.Dock = DockStyle.Fill;
            grid.SelectionChanged += delegate { CargarEntrada(); };

            lblSeleccionado = new Label();
            lblSeleccionado.AutoSize = true;
            lblSeleccionado.Font = new Font(lblSeleccionado.Font, FontStyle.Bold);
            lblSeleccionado.Margin = new Padding(3, 7, 12, 3);

            chkAsistio = new CheckBox();
            chkAsistio.Text = "Asistió";
            chkAsistio.Checked = true;
            chkAsistio.AutoSize = true;
            chkAsistio.CheckedChanged += delegate { txtOrd.Enabled = chkAsistio.Checked; txtExt.Enabled = chkAsistio.Checked; };

            txtOrd = new TextBox(); txtOrd.Width = 60; txtOrd.PlaceholderText = "Ej. 8";
            txtExt = new TextBox(); txtExt.Width = 60; txtExt.PlaceholderText = "Ej. 0";
            campos["ordinarias"] = txtOrd;
            campos["extras"] = txtExt;

            FlowLayoutPanel entrada = new FlowLayoutPanel();
            entrada.Dock = DockStyle.Bottom;
            entrada.Height = 52;
            entrada.Padding = new Padding(8);
            entrada.Controls.Add(lblSeleccionado);
            entrada.Controls.Add(chkAsistio);
            entrada.Controls.Add(Ui.Texto("Horas ordinarias:"));
            entrada.Controls.Add(txtOrd);
            entrada.Controls.Add(Ui.Texto("Horas extras:"));
            entrada.Controls.Add(txtExt);
            entrada.Controls.Add(Ui.Boton("Guardar registro", delegate { Guardar(); }));

            Label nota = new Label();
            nota.Text = "Seleccione un trabajador de la lista, indique su asistencia y horas, y guarde. Límites por jornada: " +
                        Parametros.HorasOrdinariasMax.ToString("0.##") + " h ordinarias y " + Parametros.HorasExtrasMax.ToString("0.##") + " h extras.";
            nota.ForeColor = Color.DimGray;
            nota.AutoSize = true;
            nota.Dock = DockStyle.Bottom;
            nota.Padding = new Padding(8, 0, 0, 2);

            Controls.Add(grid);
            Controls.Add(nota);
            Controls.Add(entrada);
            Controls.Add(barra);

            cargando = false;
            Cargar(0);
        }

        int TrabajadorSeleccionado() { return Ui.IdSeleccionado(grid); }

        void Cargar(int seleccionarId)
        {
            if (cargando) return;
            cargando = true;
            try
            {
                DateTime fecha = dtpFecha.Value.Date;
                Periodo p = Periodo.De(fecha);
                lblPeriodo.Text = "Periodo quincenal: " + p.Texto + (Repo.PeriodoCerrado(p.Inicio) ? "  (CERRADO)" : "  (abierto)");

                Dictionary<int, RegistroHoras> registros = new Dictionary<int, RegistroHoras>();
                foreach (RegistroHoras h in Repo.RegistrosDia(obra.Id, fecha)) registros[h.TrabajadorId] = h;

                grid.Rows.Clear();
                foreach (Asignacion a in Repo.AsignacionesEnFecha(obra.Id, fecha))
                {
                    string estado = "Pendiente";
                    string asistio = "", ord = "", ext = "", costo = "";
                    List<Incapacidad> novedades = Repo.IncapacidadesDe(a.TrabajadorId, fecha, fecha);
                    RegistroHoras h;
                    if (novedades.Count > 0)
                    {
                        estado = "Novedad: " + TiposNovedad.Nombre(novedades[0].Tipo);
                    }
                    else if (registros.TryGetValue(a.TrabajadorId, out h))
                    {
                        estado = "Registrado";
                        asistio = h.Asistio ? "Sí" : "No";
                        ord = h.HorasOrdinarias.ToString("0.##");
                        ext = h.HorasExtras.ToString("0.##");
                        costo = Ui.Dinero(h.CostoDia);
                    }
                    Ui.AgregarFila(grid, a.TrabajadorId, a.TrabajadorNombre, Perfiles.Nombre(a.Perfil), estado, asistio, ord, ext, costo);
                }

                if (seleccionarId != 0)
                {
                    for (int i = 0; i < grid.Rows.Count; i++)
                        if (grid.Rows[i].Tag != null && (int)grid.Rows[i].Tag == seleccionarId) grid.Rows[i].Selected = true;
                }
            }
            catch (Exception ex)
            {
                Ui.Error("No se pudo cargar el registro del día:\n\n" + ex.Message);
            }
            cargando = false;
            CargarEntrada();
        }

        /// <summary>Precarga el panel de entrada con los datos del trabajador seleccionado.</summary>
        void CargarEntrada()
        {
            if (cargando) return;
            Ui.LimpiarMarcas(campos.Values);
            int id = TrabajadorSeleccionado();
            if (id == 0) { lblSeleccionado.Text = "(seleccione un trabajador)"; return; }
            try
            {
                lblSeleccionado.Text = grid.SelectedRows[0].Cells[0].Value.ToString();
                RegistroHoras h = Repo.ObtenerRegistro(id, dtpFecha.Value.Date);
                if (h != null)
                {
                    chkAsistio.Checked = h.Asistio;
                    txtOrd.Text = h.HorasOrdinarias.ToString("0.##");
                    txtExt.Text = h.HorasExtras.ToString("0.##");
                }
                else
                {
                    chkAsistio.Checked = true;
                    txtOrd.Text = Parametros.HorasOrdinariasMax.ToString("0.##");
                    txtExt.Text = "0";
                }
            }
            catch (Exception ex)
            {
                Ui.Error("No se pudo cargar el registro:\n\n" + ex.Message);
            }
        }

        void Guardar()
        {
            int id = TrabajadorSeleccionado();
            if (id == 0) { Ui.Info("Seleccione un trabajador de la lista."); return; }
            Ui.LimpiarMarcas(campos.Values);
            try
            {
                Resultado r = Servicio.RegistrarHoras(Sesion.Usuario, obra.Id, id, dtpFecha.Value.Date, chkAsistio.Checked,
                    Ui.LeerDecimal(txtOrd.Text), Ui.LeerDecimal(txtExt.Text));
                if (!r.Ok)
                {
                    Ui.MarcarErrores(r, campos);
                    Ui.Error(r.Texto());
                    return;
                }
                Cargar(id);
            }
            catch (Exception ex)
            {
                Ui.Error("Error al guardar el registro:\n\n" + ex.Message);
            }
        }

        void JornadaEstandar()
        {
            if (!Ui.Confirmar("Se registrará asistencia con " + Parametros.HorasOrdinariasMax.ToString("0.##") +
                              " horas ordinarias a todos los trabajadores que aún no tienen registro ni novedad ese día. ¿Continuar?")) return;
            try
            {
                Resultado r = Servicio.RegistrarJornadaEstandar(Sesion.Usuario, obra.Id, dtpFecha.Value.Date);
                if (r.Ok) Ui.Info(r.Mensaje); else Ui.Error(r.Texto());
                Cargar(0);
            }
            catch (Exception ex)
            {
                Ui.Error("Error al registrar la jornada:\n\n" + ex.Message);
            }
        }
    }
}
