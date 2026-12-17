using System;
using System.Drawing;
using System.Windows.Forms;

namespace PlomoApp
{
    /// <summary>
    /// HU12: importar bases de datos externas (.csv, .tsv, .xlsx, .xls, .ods). Primero se analiza el archivo (nada se guarda),
    /// se muestran las filas inválidas y duplicadas con su número de fila y motivo, y luego se cargan solo las filas válidas.
    /// </summary>
    public class FormImportar : FormBase
    {
        ComboBox cmbTipo;
        TextBox txtRuta;
        Label lblColumnas, lblResumen;
        DataGridView grid;
        Button btnCargar, btnReporte;
        AnalisisImportacion analisis;

        public FormImportar()
        {
            Text = "Importar datos desde archivo";
            ClientSize = new Size(1100, 620);
            MinimumSize = new Size(900, 480);
            StartPosition = FormStartPosition.CenterParent;

            cmbTipo = new ComboBox();
            cmbTipo.DropDownStyle = ComboBoxStyle.DropDownList;
            cmbTipo.Width = 260;
            cmbTipo.Items.Add(new Opcion(TiposImportacion.Trabajadores, 0, TiposImportacion.Nombre(TiposImportacion.Trabajadores)));
            if (Sesion.Usuario.Rol == Roles.Contador)
                cmbTipo.Items.Add(new Opcion(TiposImportacion.Movimientos, 0, TiposImportacion.Nombre(TiposImportacion.Movimientos)));
            if (Sesion.Usuario.Rol == Roles.CEO)
                cmbTipo.Items.Add(new Opcion(TiposImportacion.Obras, 0, TiposImportacion.Nombre(TiposImportacion.Obras)));
            cmbTipo.SelectedIndex = 0;
            cmbTipo.SelectedIndexChanged += delegate { Reiniciar(); };

            txtRuta = new TextBox();
            txtRuta.ReadOnly = true;
            txtRuta.Width = 420;

            btnCargar = Ui.Boton("Cargar filas válidas", delegate { Cargar(); });
            btnCargar.Enabled = false;
            btnReporte = Ui.Boton("Guardar reporte de filas rechazadas (CSV)", delegate { GuardarReporte(); });
            btnReporte.Enabled = false;

            FlowLayoutPanel barra = Ui.BarraBotones(DockStyle.Top);
            barra.Height = 88;
            barra.WrapContents = true;
            barra.Controls.Add(Ui.Texto("Importar:"));
            barra.Controls.Add(cmbTipo);
            barra.Controls.Add(txtRuta);
            barra.Controls.Add(Ui.Boton("Examinar...", delegate { Examinar(); }));
            barra.Controls.Add(Ui.Boton("Analizar archivo", delegate { Analizar(); }));
            barra.Controls.Add(btnCargar);
            barra.Controls.Add(btnReporte);
            barra.Controls.Add(Ui.Boton("Historial de importaciones", delegate { Historial(); }));
            barra.Controls.Add(Ui.Boton("Cerrar ventana", delegate { Close(); }));

            lblColumnas = new Label();
            lblColumnas.Dock = DockStyle.Top;
            lblColumnas.Height = 30;
            lblColumnas.ForeColor = Color.DimGray;
            lblColumnas.Padding = new Padding(8, 7, 8, 0);

            lblResumen = new Label();
            lblResumen.Dock = DockStyle.Top;
            lblResumen.Height = 44;
            lblResumen.Font = new Font(lblResumen.Font, FontStyle.Bold);
            lblResumen.Padding = new Padding(8, 7, 8, 0);

            grid = Ui.Grilla("Fila", "Resultado", "Motivo", "Contenido de la fila");
            grid.Dock = DockStyle.Fill;
            grid.Columns[0].FillWeight = 8;
            grid.Columns[1].FillWeight = 12;
            grid.Columns[2].FillWeight = 45;
            grid.Columns[3].FillWeight = 45;

            Controls.Add(grid);
            Controls.Add(lblResumen);
            Controls.Add(lblColumnas);
            Controls.Add(barra);
            Reiniciar();
        }

        string Tipo()
        {
            Opcion o = cmbTipo.SelectedItem as Opcion;
            return o == null ? TiposImportacion.Trabajadores : o.Valor;
        }

        void Reiniciar()
        {
            analisis = null;
            grid.Rows.Clear();
            lblResumen.Text = "Elija el archivo, pulse \"Analizar archivo\" y revise el reporte antes de cargar.";
            lblResumen.BackColor = SystemColors.Control;
            lblColumnas.Text = Servicio.DescripcionColumnas(Tipo());
            btnCargar.Enabled = false;
            btnReporte.Enabled = false;
        }

        void Examinar()
        {
            using (OpenFileDialog d = new OpenFileDialog())
            {
                d.Filter = "Tablas (*.csv;*.tsv;*.xlsx;*.xls;*.ods)|*.csv;*.tsv;*.xlsx;*.xls;*.ods|Todos los archivos (*.*)|*.*";
                if (d.ShowDialog(this) != DialogResult.OK) return;
                txtRuta.Text = d.FileName;
                Reiniciar();
            }
        }

        void Analizar()
        {
            Reiniciar();
            try
            {
                analisis = Servicio.AnalizarImportacion(Sesion.Usuario, txtRuta.Text, Tipo());
                if (!analisis.Ok)
                {
                    lblResumen.Text = analisis.Error;
                    lblResumen.BackColor = Color.MistyRose;
                    return;
                }
                foreach (FilaImportada f in analisis.Invalidas) grid.Rows.Add(f.Numero, "Inválida", f.Motivo, f.Contenido);
                foreach (FilaImportada f in analisis.Duplicadas) grid.Rows.Add(f.Numero, "Duplicada", f.Motivo, f.Contenido);

                lblResumen.Text = "Filas leídas: " + analisis.TotalFilas + "    Válidas: " + analisis.Validas.Count +
                                  "    Inválidas: " + analisis.Invalidas.Count + "    Duplicadas: " + analisis.Duplicadas.Count +
                                  (analisis.Validas.Count > 0 ? "\r\nSolo se cargarán las filas válidas." : "\r\nNo hay filas válidas para cargar.");
                lblResumen.BackColor = analisis.Invalidas.Count + analisis.Duplicadas.Count > 0 ? Color.LemonChiffon : Color.Honeydew;
                btnCargar.Enabled = analisis.Validas.Count > 0;
                btnReporte.Enabled = analisis.Invalidas.Count + analisis.Duplicadas.Count > 0;
            }
            catch (Exception ex)
            {
                Ui.Error("No se pudo analizar el archivo:\r\n\r\n" + ex.Message);
            }
        }

        void Cargar()
        {
            if (analisis == null || !analisis.Ok) return;
            if (!Ui.Confirmar("Se cargarán " + analisis.Validas.Count + " fila(s) válida(s). Las inválidas y duplicadas no se cargan.\r\n¿Continuar?")) return;
            try
            {
                Resultado r = Servicio.CargarImportacion(Sesion.Usuario, analisis);
                if (r.Ok) Ui.Info(r.Mensaje); else Ui.Error(r.Texto());

                // Tras cargar, el reporte muestra también lo que quedó sin cargar por cambios de último momento.
                grid.Rows.Clear();
                foreach (FilaImportada f in analisis.Invalidas) grid.Rows.Add(f.Numero, "Inválida", f.Motivo, f.Contenido);
                foreach (FilaImportada f in analisis.Duplicadas) grid.Rows.Add(f.Numero, "Duplicada", f.Motivo, f.Contenido);
                btnCargar.Enabled = false;
                if (r.Ok)
                {
                    lblResumen.Text = r.Mensaje;
                    lblResumen.BackColor = Color.Honeydew;
                }
            }
            catch (Exception ex)
            {
                Ui.Error("Error al cargar el archivo:\r\n\r\n" + ex.Message);
            }
        }

        void GuardarReporte()
        {
            if (analisis == null || !analisis.Ok) return;
            UiArchivos.Guardar(this, "reporte_importacion.csv", UiArchivos.FiltroCsv, Exportador.FilasRechazadasCsv(analisis));
        }

        void Historial()
        {
            using (FormAuditoria f = new FormAuditoria("Historial de importaciones", "IMPORTACION", 0)) { f.ShowDialog(this); }
        }
    }
}
