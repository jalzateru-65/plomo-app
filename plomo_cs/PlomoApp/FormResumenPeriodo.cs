using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace PlomoApp
{
    /// <summary>
    /// Costo de personal del periodo quincenal por trabajador y obra (HU03 escenario 2).
    /// Un trabajador trasladado aparece con el costo de cada obra y un total consolidado único.
    /// El contador puede cerrar periodos ya terminados.
    /// </summary>
    public class FormResumenPeriodo : FormBase
    {
        DateTimePicker dtpFecha;
        Label lblPeriodo;
        DataGridView grid;
        bool cargando = true;

        public FormResumenPeriodo()
        {
            Text = "Costo de personal por periodo";
            ClientSize = new Size(1050, 540);
            MinimumSize = new Size(850, 400);
            StartPosition = FormStartPosition.CenterParent;

            dtpFecha = new DateTimePicker();
            dtpFecha.Format = DateTimePickerFormat.Short;
            dtpFecha.Value = Reloj.Hoy();
            dtpFecha.ValueChanged += delegate { Cargar(); };

            lblPeriodo = new Label();
            lblPeriodo.AutoSize = true;
            lblPeriodo.Margin = new Padding(12, 7, 3, 3);

            FlowLayoutPanel barra = Ui.BarraBotones(DockStyle.Top);
            barra.Controls.Add(Ui.Texto("Periodo que contiene la fecha:"));
            barra.Controls.Add(dtpFecha);
            barra.Controls.Add(lblPeriodo);
            if (Sesion.Usuario.Rol == Roles.Contador)
                barra.Controls.Add(Ui.Boton("Cerrar este periodo", delegate { Cerrar(); }));
            barra.Controls.Add(Ui.Boton("Cerrar ventana", delegate { Close(); }));

            grid = Ui.Grilla("Trabajador", "Obra", "Días", "Horas", "Costo de horas", "Costo de incapacidad", "Total");
            grid.Dock = DockStyle.Fill;

            Label nota = new Label();
            nota.Text = "Costo diario = horas ordinarias x (salario / " + Parametros.DivisorHorasMes.ToString("0") + ") + horas extras con recargo del " +
                        ((Parametros.RecargoExtra - 1m) * 100m).ToString("0.##") + " %. Las incapacidades se liquidan aparte, según su tipo.";
            nota.ForeColor = Color.DimGray;
            nota.AutoSize = true;
            nota.Dock = DockStyle.Bottom;
            nota.Padding = new Padding(8, 4, 0, 4);

            Controls.Add(grid);
            Controls.Add(nota);
            Controls.Add(barra);
            cargando = false;
            Cargar();
        }

        void Cargar()
        {
            if (cargando) return;
            try
            {
                DateTime fecha = dtpFecha.Value.Date;
                Periodo p = Periodo.De(fecha);
                lblPeriodo.Text = p.Texto + (Repo.PeriodoCerrado(p.Inicio) ? "  (CERRADO)" : "  (abierto)");

                grid.Rows.Clear();
                foreach (LineaCosto l in Servicio.ResumenCostos(Sesion.Usuario, fecha))
                {
                    int i = grid.Rows.Add(l.TrabajadorNombre, l.ObraNombre, l.Dias, l.Horas.ToString("0.##"),
                        Ui.Dinero(l.CostoHoras), Ui.Dinero(l.CostoIncapacidad), Ui.Dinero(l.Total));
                    grid.Rows[i].Tag = l.TrabajadorId;
                    if (l.EsTotal) grid.Rows[i].DefaultCellStyle.Font = new Font(grid.Font, FontStyle.Bold);
                }
            }
            catch (Exception ex)
            {
                Ui.Error("No se pudo calcular el resumen:\n\n" + ex.Message);
            }
        }

        void Cerrar()
        {
            Periodo p = Periodo.De(dtpFecha.Value.Date);
            if (!Ui.Confirmar("¿Cerrar el periodo " + p.Texto + "?\r\nDespués de cerrarlo no se podrán registrar horas, novedades, ingresos, costos ni traslados en esas fechas.")) return;
            try
            {
                Resultado r = Servicio.CerrarPeriodo(Sesion.Usuario, dtpFecha.Value.Date);
                if (r.Ok) Ui.Info(r.Mensaje); else Ui.Error(r.Texto());
                Cargar();
            }
            catch (Exception ex)
            {
                Ui.Error("Error al cerrar el periodo:\n\n" + ex.Message);
            }
        }
    }
}
