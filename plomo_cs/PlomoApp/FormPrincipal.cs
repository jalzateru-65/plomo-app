using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace PlomoApp
{
    /// <summary>Ventana principal: listado de obras y acceso a cada módulo según el rol del usuario.</summary>
    public class FormPrincipal : FormBase
    {
        DataGridView grid;
        Label avisoPendientes, avisoTraslados, avisoSst, avisoNomina;

        public FormPrincipal()
        {
            Usuario u = Sesion.Usuario;
            Text = "Construcciones a Plomo - " + u.Nombre + " (" + Roles.Nombre(u.Rol) + ")";
            ClientSize = new Size(1100, 720);
            MinimumSize = new Size(900, 560);
            StartPosition = FormStartPosition.CenterScreen;

            bool esCeo = u.Rol == Roles.CEO;
            bool esEncargado = u.Rol == Roles.Encargado;
            bool esContador = u.Rol == Roles.Contador;
            bool esSst = u.Rol == Roles.SST;

            FlowLayoutPanel barra = Ui.BarraBotones(DockStyle.Top);
            barra.Height = 124;
            barra.WrapContents = true;

            if (esCeo)
            {
                barra.Controls.Add(Ui.Boton("Nueva obra", delegate { NuevaObra(); }));
                barra.Controls.Add(Ui.Boton("Editar obra", delegate { EditarObra(); }));
                Button btnEliminar = Ui.Boton("Eliminar obra", delegate { EliminarObra(); });
                btnEliminar.FlatAppearance.BorderColor = Color.Firebrick;   // pista visual: acción destructiva
                barra.Controls.Add(btnEliminar);
            }
            barra.Controls.Add(Ui.Boton("Ver detalle / personal", delegate { VerDetalle(); }));
            if (esCeo || esEncargado)
            {
                barra.Controls.Add(Ui.Boton("Trabajadores", delegate { AbrirTrabajadores(); }));
                barra.Controls.Add(Ui.Boton("Traslados", delegate { AbrirTraslados(); }));
            }
            if (esCeo || esContador || esSst)
                barra.Controls.Add(Ui.Boton("Ingresos y costos de la obra", delegate { AbrirCostos(); }));
            if (esCeo || esSst)
                barra.Controls.Add(Ui.Boton("Requisitos SST del personal", delegate { AbrirRequisitosSst(); }));
            if (esCeo || esContador || esEncargado)
                barra.Controls.Add(Ui.Boton("Costo de personal por periodo", delegate { AbrirResumen(); }));
            if (esCeo || esContador)
            {
                barra.Controls.Add(Ui.Boton("Liquidación de nómina", delegate { AbrirLiquidacion(); }));
                barra.Controls.Add(Ui.Boton("Ganancia por obra", delegate { AbrirInforme(); }));
                barra.Controls.Add(Ui.Boton("Importar datos", delegate { AbrirImportar(); }));
            }
            if (esCeo)
                barra.Controls.Add(Ui.Boton("Tablero ejecutivo", delegate { AbrirTablero(); }));
            barra.Controls.Add(Ui.Boton("Cerrar sesión", delegate { CerrarSesion(); }));
            barra.Controls.Add(Ui.Boton("Salir", delegate { Close(); }));

            avisoPendientes = CrearAviso(Color.LemonChiffon, delegate { AbrirPendientes(); });
            avisoTraslados = CrearAviso(Color.LightCyan, delegate { AbrirTraslados(); });
            avisoSst = CrearAviso(Color.MistyRose, delegate { AbrirRequisitosSst(); });
            avisoNomina = CrearAviso(Color.LightSalmon, delegate { AbrirLiquidacion(); });

            grid = Ui.Grilla("Código", "Proyecto", "Sede", "Estado", "Encargado", "Presupuesto");
            grid.Dock = DockStyle.Fill;
            grid.CellDoubleClick += delegate { VerDetalle(); };

            Controls.Add(grid);
            Controls.Add(avisoNomina);
            Controls.Add(avisoSst);
            Controls.Add(avisoTraslados);
            Controls.Add(avisoPendientes);
            Controls.Add(barra);
            Controls.Add(Ui.CrearEncabezado(u.Nombre + "\r\n" + Roles.Nombre(u.Rol)));   // logo arriba de todo

            Cargar();
        }

        static Label CrearAviso(Color fondo, EventHandler alHacerClic)
        {
            Label l = new Label();
            l.Dock = DockStyle.Top;
            l.Height = 28;
            l.BackColor = fondo;
            l.Padding = new Padding(8, 6, 0, 0);
            l.Cursor = Cursors.Hand;
            l.Visible = false;
            l.Click += alHacerClic;
            return l;
        }

        void Cargar()
        {
            try
            {
                int encargadoId = Sesion.Usuario.Rol == Roles.Encargado ? Sesion.Usuario.Id : 0;
                List<Obra> obras = Repo.ListarObras(encargadoId);
                grid.Rows.Clear();
                foreach (Obra o in obras)
                {
                    Ui.AgregarFila(grid, o.Id, o.Codigo, o.Nombre, o.Sede, EstadosObra.Nombre(o.Estado),
                        o.EncargadoNombre, Ui.Dinero(o.Presupuesto));
                }
                RefrescarAvisos();
            }
            catch (Exception ex)
            {
                Ui.Error("No se pudieron cargar las obras:\n\n" + ex.Message);
            }
        }

        void RefrescarAvisos()
        {
            Usuario u = Sesion.Usuario;

            int pendientes = Servicio.TrabajadoresPendientes(u).Count;
            avisoPendientes.Visible = pendientes > 0;
            avisoPendientes.Text = "Atención: " + pendientes + " trabajador(es) con días sin asistencia, horas ni novedad registrada. Haga clic para ver el detalle.";

            int traslados = 0;
            foreach (Traslado t in Servicio.ListarTraslados(u, 0))
                if (t.Estado == EstadosTraslado.Pendiente) traslados++;
            avisoTraslados.Visible = u.Rol == Roles.CEO && traslados > 0;
            avisoTraslados.Text = "Hay " + traslados + " solicitud(es) de traslado pendientes de aprobación. Haga clic para revisarlas.";

            int sst = Servicio.ListarEstadosSst(u, true).Count;
            avisoSst.Visible = sst > 0;
            avisoSst.Text = "Hay " + sst + " trabajador(es) con requisito SST pendiente que bloquea una asignación o traslado. Haga clic para revisarlos.";

            List<AlertaNomina> alertas = Servicio.AlertasNomina(u);
            avisoNomina.Visible = alertas.Count > 0;
            if (alertas.Count > 0)
                avisoNomina.Text = "Nómina con plazo de autorización vencido (" + alertas.Count + "): " + alertas[0].Texto + " Haga clic para revisar.";
        }

        // ----- obras -----

        void NuevaObra()
        {
            using (FormObraEditor f = new FormObraEditor(0))
            {
                if (f.ShowDialog(this) == DialogResult.OK) Cargar();
            }
        }

        void EditarObra()
        {
            int id = Ui.IdSeleccionado(grid);
            if (id == 0) { Ui.Info("Seleccione una obra de la lista."); return; }
            using (FormObraEditor f = new FormObraEditor(id))
            {
                if (f.ShowDialog(this) == DialogResult.OK) Cargar();
            }
        }

        void EliminarObra()
        {
            int id = Ui.IdSeleccionado(grid);
            if (id == 0) { Ui.Info("Seleccione una obra de la lista."); return; }
            string nombre = grid.SelectedRows[0].Cells[0].Value + " - " + grid.SelectedRows[0].Cells[1].Value;
            if (!Ui.Confirmar("¿Eliminar la obra " + nombre + "?\r\nEsta acción no se puede deshacer.")) return;
            try
            {
                Resultado r = Servicio.EliminarObra(Sesion.Usuario, id);
                if (r.Ok) Ui.Info(r.Mensaje); else Ui.Error(r.Texto());
                Cargar();
            }
            catch (Exception ex)
            {
                Ui.Error("Error al eliminar la obra:\n\n" + ex.Message);
            }
        }

        void CerrarSesion()
        {
            Sesion.CerrarSesion = true;   // Program.cs vuelve a mostrar el inicio de sesión
            Close();
        }

        void VerDetalle()
        {
            int id = Ui.IdSeleccionado(grid);
            if (id == 0) { Ui.Info("Seleccione una obra de la lista."); return; }
            using (FormObraDetalle f = new FormObraDetalle(id))
            {
                f.ShowDialog(this);
            }
            Cargar();
        }

        void AbrirCostos()
        {
            int id = Ui.IdSeleccionado(grid);
            if (id == 0) { Ui.Info("Seleccione una obra de la lista."); return; }
            Obra obra = Repo.ObtenerObra(id);
            if (obra == null) return;
            using (FormCostosObra f = new FormCostosObra(obra))
            {
                f.ShowDialog(this);
            }
        }

        // ----- otros módulos -----

        void AbrirTrabajadores()
        {
            using (FormTrabajadores f = new FormTrabajadores()) { f.ShowDialog(this); }
            RefrescarAvisos();
        }

        void AbrirTraslados()
        {
            using (FormTraslados f = new FormTraslados()) { f.ShowDialog(this); }
            Cargar();
        }

        void AbrirRequisitosSst()
        {
            using (FormRequisitosSst f = new FormRequisitosSst()) { f.ShowDialog(this); }
            RefrescarAvisos();
        }

        void AbrirResumen()
        {
            using (FormResumenPeriodo f = new FormResumenPeriodo()) { f.ShowDialog(this); }
            RefrescarAvisos();
        }

        void AbrirLiquidacion()
        {
            using (FormLiquidacion f = new FormLiquidacion()) { f.ShowDialog(this); }
            RefrescarAvisos();
        }

        void AbrirInforme()
        {
            using (FormInformeObra f = new FormInformeObra()) { f.ShowDialog(this); }
        }

        void AbrirTablero()
        {
            using (FormTablero f = new FormTablero()) { f.ShowDialog(this); }
        }

        void AbrirImportar()
        {
            using (FormImportar f = new FormImportar()) { f.ShowDialog(this); }
            Cargar();
        }

        void AbrirPendientes()
        {
            using (FormPendientes f = new FormPendientes()) { f.ShowDialog(this); }
        }
    }
}
