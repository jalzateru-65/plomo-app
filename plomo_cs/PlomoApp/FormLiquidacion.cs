using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace PlomoApp
{
    /// <summary>
    /// HU07 y HU10: liquidación unificada de nómina por periodo quincenal y su autorización.
    /// El contador genera y reenvía; el CEO / Contratista autoriza o devuelve a ajuste con motivo.
    /// </summary>
    public class FormLiquidacion : FormBase
    {
        DateTimePicker dtpFecha;
        DataGridView gridLiq, gridTrab;
        Label lblAlerta, lblDetalle;
        Liquidacion actual;
        bool cargando = true;

        public FormLiquidacion()
        {
            Text = "Liquidación de nómina";
            ClientSize = new Size(1100, 640);
            MinimumSize = new Size(900, 520);
            StartPosition = FormStartPosition.CenterParent;

            string rol = Sesion.Usuario.Rol;

            dtpFecha = new DateTimePicker();
            dtpFecha.Format = DateTimePickerFormat.Short;
            dtpFecha.Value = Reloj.Hoy();

            FlowLayoutPanel barra = Ui.BarraBotones(DockStyle.Top);
            barra.Height = 124;
            barra.WrapContents = true;
            if (rol == Roles.Contador)
            {
                barra.Controls.Add(Ui.Texto("Periodo que contiene la fecha:"));
                barra.Controls.Add(dtpFecha);
                barra.Controls.Add(Ui.Boton("Generar liquidación del periodo", delegate { Generar(); }));
                barra.Controls.Add(Ui.Boton("Reenviar a revisión", delegate { Reenviar(); }));
                barra.Controls.Add(Ui.Boton("Verificar inconsistencias", delegate { VerInconsistencias(); }));
            }
            if (rol == Roles.CEO)
            {
                barra.Controls.Add(Ui.Boton("Autorizar nómina", delegate { Autorizar(); }));
                barra.Controls.Add(Ui.Boton("Devolver a ajuste...", delegate { Devolver(); }));
            }
            barra.Controls.Add(Ui.Boton("Resumen por obra y reporte financiero", delegate { VerReporte(); }));
            barra.Controls.Add(Ui.Boton("Ver desprendible", delegate { VerDesprendible(); }));
            barra.Controls.Add(Ui.Boton("Exportar desprendibles (HTML)", delegate { ExportarDesprendibles(); }));
            barra.Controls.Add(Ui.Boton("Exportar liquidación (CSV)", delegate { ExportarCsv(); }));
            barra.Controls.Add(Ui.Boton("Auditoría", delegate { VerAuditoria(); }));
            barra.Controls.Add(Ui.Boton("Cerrar ventana", delegate { Close(); }));

            lblAlerta = new Label();
            lblAlerta.Dock = DockStyle.Top;
            lblAlerta.Height = 44;
            lblAlerta.BackColor = Color.MistyRose;
            lblAlerta.Padding = new Padding(8, 6, 8, 0);
            lblAlerta.Visible = false;

            gridLiq = Ui.Grilla("Periodo", "Estado", "Devengado", "Deducciones", "Neto", "Plazo para autorizar", "Decisión");
            gridLiq.Dock = DockStyle.Top;
            gridLiq.Height = 190;
            gridLiq.SelectionChanged += delegate { CargarDetalle(); };

            lblDetalle = new Label();
            lblDetalle.Dock = DockStyle.Top;
            lblDetalle.Height = 40;
            lblDetalle.Padding = new Padding(8, 8, 8, 0);

            gridTrab = Ui.Grilla("Trabajador", "Cédula", "Obras", "Devengado", "Deducciones", "Neto a pagar");
            gridTrab.Dock = DockStyle.Fill;
            gridTrab.CellDoubleClick += delegate { VerDesprendible(); };

            Label nota = new Label();
            nota.Text = "Deducciones: salud " + (Parametros.PorcSalud * 100m).ToString("0.##") + " % y pensión " +
                        (Parametros.PorcPension * 100m).ToString("0.##") + " % sobre lo devengado. Plazo de autorización: " +
                        Parametros.DiasHabilesAutorizacion + " días hábiles desde el cierre del periodo (sin festivos). " +
                        "Una nómina autorizada no se puede editar ni regenerar.";
            nota.ForeColor = Color.DimGray;
            nota.AutoSize = false;
            nota.Dock = DockStyle.Bottom;
            nota.Height = 36;
            nota.Padding = new Padding(8, 4, 8, 0);

            Controls.Add(gridTrab);
            Controls.Add(nota);
            Controls.Add(lblDetalle);
            Controls.Add(gridLiq);
            Controls.Add(lblAlerta);
            Controls.Add(barra);
            cargando = false;
            Cargar(0);
        }

        void Cargar(int seleccionarId)
        {
            cargando = true;
            try
            {
                gridLiq.Rows.Clear();
                foreach (Liquidacion l in Servicio.ListarLiquidaciones(Sesion.Usuario))
                {
                    DateTime? cierre = Repo.FechaCierre(l.PeriodoInicio);
                    string plazo = cierre.HasValue ? Ui.FechaCorta(Servicio.FechaLimiteAutorizacion(cierre.Value)) : "";
                    string decision = string.IsNullOrEmpty(l.DecididaPor) ? "" : l.DecididaPor + " - " + l.FechaDecision;
                    Ui.AgregarFila(gridLiq, l.Id, l.PeriodoTexto, EstadosLiquidacion.Nombre(l.Estado),
                        Ui.Dinero(l.TotalDevengado), Ui.Dinero(l.TotalDeducciones), Ui.Dinero(l.TotalNeto), plazo, decision);
                }
                foreach (DataGridViewRow fila in gridLiq.Rows)
                    if (seleccionarId > 0 && fila.Tag is int && (int)fila.Tag == seleccionarId) fila.Selected = true;

                List<AlertaNomina> alertas = Servicio.AlertasNomina(Sesion.Usuario);
                lblAlerta.Visible = alertas.Count > 0;
                if (alertas.Count > 0)
                    lblAlerta.Text = "PLAZO VENCIDO (" + alertas.Count + "): " + alertas[0].Texto + (alertas.Count > 1 ? "  (y " + (alertas.Count - 1) + " más)" : "") +
                                     "  El sistema no autoriza nóminas por su cuenta.";
            }
            catch (Exception ex)
            {
                Ui.Error("No se pudieron cargar las liquidaciones:\r\n\r\n" + ex.Message);
            }
            cargando = false;
            CargarDetalle();
        }

        void CargarDetalle()
        {
            if (cargando) return;
            gridTrab.Rows.Clear();
            actual = null;
            lblDetalle.Text = "Seleccione una liquidación para ver los desprendibles de cada trabajador.";
            int id = Ui.IdSeleccionado(gridLiq);
            if (id == 0) return;
            try
            {
                actual = Servicio.ObtenerLiquidacion(Sesion.Usuario, id);
                if (actual == null) return;
                foreach (LiquidacionTrabajador lt in actual.Trabajadores)
                {
                    List<string> obras = new List<string>();
                    foreach (LiquidacionDetalle d in lt.Detalle) obras.Add(d.ObraNombre);
                    Ui.AgregarFila(gridTrab, lt.TrabajadorId, lt.TrabajadorNombre, lt.Cedula, string.Join(", ", obras.ToArray()),
                        Ui.Dinero(lt.Devengado), Ui.Dinero(lt.Deducciones), Ui.Dinero(lt.Neto));
                }
                string t = "Periodo " + actual.PeriodoTexto + " - " + EstadosLiquidacion.Nombre(actual.Estado) +
                           ". Generada por " + actual.GeneradaPor + " (" + actual.FechaGeneracion + ").";
                if (!string.IsNullOrEmpty(actual.MotivoAjuste)) t += "  Motivo del ajuste: " + actual.MotivoAjuste;
                lblDetalle.Text = t;
            }
            catch (Exception ex)
            {
                Ui.Error("No se pudo cargar la liquidación:\r\n\r\n" + ex.Message);
            }
        }

        void Mostrar(Resultado r, int seleccionarId)
        {
            if (r.Ok) Ui.Info(r.Mensaje); else Ui.Error(r.Texto());
            Cargar(seleccionarId);
        }

        void Generar()
        {
            try { Resultado r = Servicio.GenerarLiquidacion(Sesion.Usuario, dtpFecha.Value.Date); Mostrar(r, r.Ok ? r.Id : 0); }
            catch (Exception ex) { Ui.Error("Error al generar la liquidación:\r\n\r\n" + ex.Message); }
        }

        void Reenviar()
        {
            int id = Ui.IdSeleccionado(gridLiq);
            if (id == 0) { Ui.Info("Seleccione la liquidación en ajuste que desea reenviar."); return; }
            try { Resultado r = Servicio.ReenviarLiquidacion(Sesion.Usuario, id); Mostrar(r, id); }
            catch (Exception ex) { Ui.Error("Error al reenviar la liquidación:\r\n\r\n" + ex.Message); }
        }

        void Autorizar()
        {
            int id = Ui.IdSeleccionado(gridLiq);
            if (id == 0) { Ui.Info("Seleccione la liquidación que desea autorizar."); return; }
            if (!Ui.Confirmar("¿Autorizar la nómina del periodo " + actual.PeriodoTexto + "?\r\nQuedará cerrada y no se podrá editar.")) return;
            try { Resultado r = Servicio.AutorizarLiquidacion(Sesion.Usuario, id); Mostrar(r, id); }
            catch (Exception ex) { Ui.Error("Error al autorizar la nómina:\r\n\r\n" + ex.Message); }
        }

        void Devolver()
        {
            int id = Ui.IdSeleccionado(gridLiq);
            if (id == 0) { Ui.Info("Seleccione la liquidación que desea devolver."); return; }
            string motivo = Ui.PedirTexto(this, "Devolver a ajuste", "Motivo del ajuste (obligatorio):");
            if (motivo == null) return;
            try { Resultado r = Servicio.DevolverLiquidacion(Sesion.Usuario, id, motivo); Mostrar(r, id); }
            catch (Exception ex) { Ui.Error("Error al devolver la nómina:\r\n\r\n" + ex.Message); }
        }

        void VerDesprendible()
        {
            int trabId = Ui.IdSeleccionado(gridTrab);
            if (actual == null || trabId == 0) { Ui.Info("Seleccione un trabajador."); return; }
            foreach (LiquidacionTrabajador lt in actual.Trabajadores)
            {
                if (lt.TrabajadorId != trabId) continue;
                using (FormDesprendible f = new FormDesprendible(actual, lt)) { f.ShowDialog(this); }
                return;
            }
        }

        void VerReporte()
        {
            if (actual == null) { Ui.Info("Seleccione una liquidación."); return; }
            using (FormReportePeriodo f = new FormReportePeriodo(actual)) { f.ShowDialog(this); }
        }

        void VerInconsistencias()
        {
            List<string> lista = Servicio.InconsistenciasPeriodo(Sesion.Usuario, dtpFecha.Value.Date);
            if (lista.Count == 0) Ui.Info("Sin inconsistencias: no hay traslados sin fecha ni trabajadores sin tarifa en el periodo.");
            else Ui.Error("Inconsistencias por corregir antes de enviar la nómina a revisión:\r\n\r\n• " + string.Join("\r\n• ", lista.ToArray()));
        }

        void ExportarDesprendibles()
        {
            if (actual == null) { Ui.Info("Seleccione una liquidación."); return; }
            UiArchivos.Guardar(this, "desprendibles_" + actual.PeriodoInicio.ToString("yyyyMMdd") + ".html", UiArchivos.FiltroHtml,
                Exportador.DesprendiblesHtml(actual));
        }

        void ExportarCsv()
        {
            if (actual == null) { Ui.Info("Seleccione una liquidación."); return; }
            UiArchivos.Guardar(this, "liquidacion_" + actual.PeriodoInicio.ToString("yyyyMMdd") + ".csv", UiArchivos.FiltroCsv,
                Exportador.LiquidacionCsv(actual));
        }

        void VerAuditoria()
        {
            using (FormAuditoria f = new FormAuditoria("Auditoría de liquidaciones", "LIQUIDACION", actual == null ? 0 : actual.Id))
            {
                f.ShowDialog(this);
            }
        }
    }
}
