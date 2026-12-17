using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace PlomoApp
{
    /// <summary>HU04 escenario 2: registrar ausencias e incapacidades de los trabajadores de una obra.</summary>
    public class FormNovedad : FormBase
    {
        readonly Obra obra;
        ComboBox cmbTrabajador, cmbTipo;
        DateTimePicker dtpInicio, dtpFin;
        TextBox txtSoporte;
        DataGridView grid;
        readonly Dictionary<string, Control> campos = new Dictionary<string, Control>();

        public FormNovedad(Obra obra)
        {
            this.obra = obra;
            Text = "Novedades e incapacidades - " + obra.Codigo + " " + obra.Nombre;
            ClientSize = new Size(980, 600);
            MinimumSize = new Size(800, 500);
            StartPosition = FormStartPosition.CenterParent;

            cmbTrabajador = new ComboBox();
            cmbTrabajador.DropDownStyle = ComboBoxStyle.DropDownList;
            cmbTrabajador.Items.Add(new Opcion(null, 0, "(seleccione)"));
            try
            {
                foreach (Asignacion a in Repo.AsignacionesEnFecha(obra.Id, Reloj.Hoy()))
                    cmbTrabajador.Items.Add(new Opcion(null, a.TrabajadorId, a.TrabajadorNombre));
            }
            catch (Exception ex)
            {
                Ui.Error("No se pudieron cargar los trabajadores:\n\n" + ex.Message);
            }
            cmbTrabajador.SelectedIndex = 0;

            cmbTipo = new ComboBox();
            cmbTipo.DropDownStyle = ComboBoxStyle.DropDownList;
            cmbTipo.Items.Add(new Opcion(null, 0, "(seleccione)"));
            foreach (string t in TiposNovedad.Todos) cmbTipo.Items.Add(new Opcion(t, 0, TiposNovedad.Nombre(t)));
            cmbTipo.SelectedIndex = 0;

            dtpInicio = new DateTimePicker(); dtpInicio.Format = DateTimePickerFormat.Short; dtpInicio.ShowCheckBox = true; dtpInicio.Checked = true; dtpInicio.Value = Reloj.Hoy();
            dtpFin = new DateTimePicker(); dtpFin.Format = DateTimePickerFormat.Short; dtpFin.ShowCheckBox = true; dtpFin.Checked = true; dtpFin.Value = Reloj.Hoy();
            txtSoporte = new TextBox();
            txtSoporte.PlaceholderText = "N.º de la incapacidad o descripción del documento";

            TableLayoutPanel tabla = Ui.TablaCampos();
            Ui.Fila(tabla, "Trabajador *", cmbTrabajador);
            Ui.Fila(tabla, "Tipo de novedad *", cmbTipo);
            Ui.Fila(tabla, "Desde *", dtpInicio);
            Ui.Fila(tabla, "Hasta *", dtpFin);
            Ui.Fila(tabla, "Soporte *", txtSoporte);
            Ui.Fila(tabla, "", Ui.Boton("Registrar novedad", delegate { Registrar(); }));

            campos["trabajador"] = cmbTrabajador;
            campos["tipo"] = cmbTipo;
            campos["inicio"] = dtpInicio;
            campos["fin"] = dtpFin;
            campos["soporte"] = txtSoporte;

            grid = Ui.Grilla("Trabajador", "Tipo", "Desde", "Hasta", "Días", "Valor por día", "Soporte");
            grid.Dock = DockStyle.Fill;

            Label nota = new Label();
            nota.Text = "Durante los días de la novedad no se registran horas. El valor del día depende del tipo: enfermedad general " +
                        (Parametros.FactorEnfermedad * 100m).ToString("0.##") + " %, accidente laboral " + (Parametros.FactorAccidente * 100m).ToString("0.##") +
                        " %, ausencia sin pago 0 %, sobre salario/30.";
            nota.ForeColor = Color.DimGray;
            nota.AutoSize = true;
            nota.Dock = DockStyle.Bottom;
            nota.Padding = new Padding(8, 4, 0, 4);

            Controls.Add(grid);
            Controls.Add(nota);
            Controls.Add(tabla);
            Cargar();
        }

        void Cargar()
        {
            try
            {
                grid.Rows.Clear();
                foreach (Incapacidad i in Repo.IncapacidadesObra(obra.Id))
                    Ui.AgregarFila(grid, i.Id, i.TrabajadorNombre, TiposNovedad.Nombre(i.Tipo), Ui.FechaCorta(i.FechaInicio),
                        Ui.FechaCorta(i.FechaFin), i.Dias, Ui.Dinero(i.ValorDia), i.Soporte);
            }
            catch (Exception ex)
            {
                Ui.Error("No se pudieron cargar las novedades:\n\n" + ex.Message);
            }
        }

        void Registrar()
        {
            Ui.LimpiarMarcas(campos.Values);
            Opcion tr = cmbTrabajador.SelectedItem as Opcion;
            Opcion ti = cmbTipo.SelectedItem as Opcion;
            DateTime? ini = null, fin = null;
            if (dtpInicio.Checked) ini = dtpInicio.Value.Date;
            if (dtpFin.Checked) fin = dtpFin.Value.Date;

            try
            {
                Resultado r = Servicio.RegistrarIncapacidad(Sesion.Usuario, obra.Id, tr == null ? 0 : tr.Id,
                    ti == null ? null : ti.Valor, ini, fin, txtSoporte.Text, false);

                if (!r.Ok && r.ConflictoHoras > 0)
                {
                    if (!Ui.Confirmar(r.Texto() + "\r\n\r\n¿Desea reemplazar esos registros de horas por la novedad?")) return;
                    r = Servicio.RegistrarIncapacidad(Sesion.Usuario, obra.Id, tr == null ? 0 : tr.Id,
                        ti == null ? null : ti.Valor, ini, fin, txtSoporte.Text, true);
                }

                if (!r.Ok)
                {
                    Ui.MarcarErrores(r, campos);
                    Ui.Error("No se pudo registrar la novedad:\n\n" + r.Texto());
                    return;
                }
                Ui.Info(r.Mensaje);
                txtSoporte.Text = "";
                Cargar();
            }
            catch (Exception ex)
            {
                Ui.Error("Error al registrar la novedad:\n\n" + ex.Message);
            }
        }
    }
}
