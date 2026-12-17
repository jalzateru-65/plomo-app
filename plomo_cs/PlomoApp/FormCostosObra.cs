using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace PlomoApp
{
    /// <summary>
    /// Ingresos y costos de una obra. El contador registra ingresos y costos fijos (HU10);
    /// el profesional de SST registra costos de seguridad y requerimientos de seguridad (HU05).
    /// </summary>
    public class FormCostosObra : FormBase
    {
        readonly Obra obra;
        DataGridView grid;

        public FormCostosObra(Obra obra)
        {
            this.obra = obra;
            Text = "Ingresos y costos - " + obra.Codigo + " " + obra.Nombre;
            ClientSize = new Size(980, 520);
            MinimumSize = new Size(800, 380);
            StartPosition = FormStartPosition.CenterParent;

            string rol = Sesion.Usuario.Rol;
            FlowLayoutPanel barra = Ui.BarraBotones(DockStyle.Top);
            if (rol == Roles.Contador)
            {
                barra.Controls.Add(Ui.Boton("Registrar ingreso", delegate { Registrar(TiposMovimiento.Ingreso); }));
                barra.Controls.Add(Ui.Boton("Registrar costo fijo", delegate { Registrar(TiposMovimiento.Fijo); }));
            }
            if (rol == Roles.SST)
            {
                barra.Controls.Add(Ui.Boton("Registrar costo de seguridad", delegate { Registrar(TiposMovimiento.Seguridad); }));
                barra.Controls.Add(Ui.Boton("Requerimientos de seguridad...", delegate { AbrirRequerimientos(); }));
            }
            if (rol == Roles.CEO)
            {
                barra.Controls.Add(Ui.Boton("Requerimientos de seguridad...", delegate { AbrirRequerimientos(); }));
            }
            barra.Controls.Add(Ui.Boton("Cerrar", delegate { Close(); }));

            grid = Ui.Grilla("Tipo", "Concepto", "Valor", "Fecha", "Periodo quincenal desde", "Registró");
            grid.Dock = DockStyle.Fill;

            Controls.Add(grid);
            Controls.Add(barra);
            Cargar();
        }

        void Cargar()
        {
            try
            {
                grid.Rows.Clear();
                foreach (Movimiento m in Repo.Movimientos(obra.Id))
                    Ui.AgregarFila(grid, m.Id, TiposMovimiento.Nombre(m.Tipo), m.Concepto, Ui.Dinero(m.Valor),
                        Ui.FechaCorta(m.Fecha), Ui.FechaCorta(m.PeriodoInicio), m.RegistradoPor);
            }
            catch (Exception ex)
            {
                Ui.Error("No se pudieron cargar los registros:\n\n" + ex.Message);
            }
        }

        void Registrar(string tipo)
        {
            using (FormMovimiento f = new FormMovimiento(obra, tipo))
            {
                if (f.ShowDialog(this) == DialogResult.OK) Cargar();
            }
        }

        void AbrirRequerimientos()
        {
            using (FormRequerimientosSst f = new FormRequerimientosSst(obra))
            {
                f.ShowDialog(this);
            }
        }
    }
}
