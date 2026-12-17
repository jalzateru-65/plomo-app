using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace PlomoApp
{
    /// <summary>HU10 y HU05: registrar un ingreso, un costo fijo o un costo de seguridad de una obra.</summary>
    public class FormMovimiento : FormBase
    {
        readonly Obra obra;
        readonly string tipo;
        TextBox txtConcepto, txtValor;
        DateTimePicker dtpFecha;
        Label lblPeriodo;
        readonly Dictionary<string, Control> campos = new Dictionary<string, Control>();

        public FormMovimiento(Obra obra, string tipo)
        {
            this.obra = obra;
            this.tipo = tipo;
            Ui.ConfigurarDialogo(this, "Registrar " + TiposMovimiento.Nombre(tipo).ToLower() + " - " + obra.Codigo, 520, 300);

            txtConcepto = new TextBox();
            txtConcepto.PlaceholderText = tipo == TiposMovimiento.Ingreso ? "Ej. Acta de obra N.º 3 (opcional)"
                                        : tipo == TiposMovimiento.Fijo ? "Ej. Arriendo de bodega" : "Ej. Compra de cascos";
            txtValor = new TextBox();
            txtValor.PlaceholderText = "Ej. 1500000";
            dtpFecha = new DateTimePicker();
            dtpFecha.Format = DateTimePickerFormat.Short;
            dtpFecha.Value = Reloj.Hoy();
            lblPeriodo = new Label();
            lblPeriodo.AutoSize = true;
            lblPeriodo.ForeColor = Color.DimGray;
            dtpFecha.ValueChanged += delegate { MostrarPeriodo(); };

            TableLayoutPanel t = Ui.TablaCampos();
            Ui.Fila(t, tipo == TiposMovimiento.Ingreso ? "Concepto" : "Concepto *", txtConcepto);
            Ui.Fila(t, "Valor *", txtValor);
            Ui.Fila(t, "Fecha *", dtpFecha);
            Ui.Fila(t, "Periodo quincenal", lblPeriodo);

            campos["concepto"] = txtConcepto;
            campos["valor"] = txtValor;
            campos["fecha"] = dtpFecha;

            FlowLayoutPanel botones = Ui.BarraBotones(DockStyle.Bottom);
            botones.FlowDirection = FlowDirection.RightToLeft;
            botones.Controls.Add(Ui.Boton("Cancelar", delegate { DialogResult = DialogResult.Cancel; }));
            botones.Controls.Add(Ui.Boton("Guardar", delegate { Guardar(); }));

            Controls.Add(t);
            Controls.Add(botones);
            MostrarPeriodo();
        }

        void MostrarPeriodo()
        {
            Periodo p = Periodo.De(dtpFecha.Value.Date);
            bool cerrado = false;
            try { cerrado = Repo.PeriodoCerrado(p.Inicio); } catch (Exception) { }
            lblPeriodo.Text = p.Texto + (cerrado ? "  (CERRADO)" : "");
        }

        void Guardar()
        {
            Ui.LimpiarMarcas(campos.Values);
            try
            {
                Resultado r = Servicio.RegistrarMovimiento(Sesion.Usuario, obra.Id, tipo, txtConcepto.Text,
                    Ui.LeerDecimal(txtValor.Text), dtpFecha.Value.Date);
                if (!r.Ok)
                {
                    Ui.MarcarErrores(r, campos);
                    Ui.Error("No se pudo registrar:\n\n" + r.Texto());
                    return;
                }
                Ui.Info(r.Mensaje);
                DialogResult = DialogResult.OK;
            }
            catch (Exception ex)
            {
                Ui.Error("Error al guardar:\n\n" + ex.Message);
            }
        }
    }
}
