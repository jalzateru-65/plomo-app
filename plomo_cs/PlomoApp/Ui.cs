using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Windows.Forms;

namespace PlomoApp
{
    /// <summary>Elemento para ComboBox: muestra Texto y guarda un Valor (texto) y/o un Id (número).</summary>
    public class Opcion
    {
        public string Valor;
        public int Id;
        public string Texto;

        public Opcion(string valor, int id, string texto) { Valor = valor; Id = id; Texto = texto; }
        public override string ToString() { return Texto; }
    }

    /// <summary>Funciones comunes para construir las ventanas.</summary>
    public static class Ui
    {
        const string TituloApp = "Construcciones a Plomo";

        public static void Info(string mensaje)
        {
            MessageBox.Show(mensaje, TituloApp, MessageBoxButtons.OK, MessageBoxIcon.Information);
        }

        public static void Error(string mensaje)
        {
            MessageBox.Show(mensaje, TituloApp, MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }

        public static bool Confirmar(string mensaje)
        {
            return MessageBox.Show(mensaje, TituloApp, MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes;
        }

        public static string Dinero(decimal? valor)
        {
            if (!valor.HasValue) return "";
            return "$ " + valor.Value.ToString("N0", CultureInfo.CurrentCulture);
        }

        public static string FechaCorta(DateTime fecha)
        {
            return fecha.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture);
        }

        /// <summary>Convierte el texto de un cuadro de dinero; devuelve null si está vacío o no es un número.</summary>
        public static decimal? LeerDecimal(string texto)
        {
            string limpio = (texto == null ? "" : texto).Replace("$", "").Trim();
            decimal valor;
            if (decimal.TryParse(limpio, NumberStyles.Number, CultureInfo.CurrentCulture, out valor)) return valor;
            return null;
        }

        public static void ConfigurarDialogo(Form f, string titulo, int ancho, int alto)
        {
            f.Text = titulo;
            int extra = f is FormBase ? 2 * FormBase.Marco : 0;   // el marco amarillo y negro ocupa espacio
            f.ClientSize = new Size(ancho + extra, alto + extra);
            f.FormBorderStyle = FormBorderStyle.FixedDialog;
            f.StartPosition = FormStartPosition.CenterParent;
            f.MaximizeBox = false;
            f.MinimizeBox = false;
            f.ShowInTaskbar = false;
        }

        /// <summary>
        /// Botón con estilo sobrio: fondo oscuro, texto blanco y borde amarillo.
        /// Al pasar el mouse se invierte (fondo amarillo, texto negro); en ambos casos el contraste es alto.
        /// </summary>
        public static Button Boton(string texto, EventHandler alHacerClic)
        {
            Button b = new Button();
            b.Text = texto;
            b.AutoSize = true;
            b.Padding = new Padding(8, 2, 8, 2);
            b.Margin = new Padding(4, 3, 4, 3);
            b.FlatStyle = FlatStyle.Flat;
            b.BackColor = Paleta.Negro;
            b.ForeColor = Color.White;
            b.UseVisualStyleBackColor = false;
            b.Cursor = Cursors.Hand;
            b.FlatAppearance.BorderColor = Paleta.Amarillo;
            b.FlatAppearance.BorderSize = 1;
            b.FlatAppearance.MouseOverBackColor = Paleta.Amarillo;
            b.FlatAppearance.MouseDownBackColor = Paleta.AmarilloOscuro;
            b.MouseEnter += delegate { b.ForeColor = Color.Black; };
            b.MouseLeave += delegate { b.ForeColor = Color.White; };
            b.Click += alHacerClic;
            return b;
        }

        public static Label Titulo(string texto)
        {
            Label l = new Label();
            l.Text = texto;
            l.AutoSize = true;
            l.Font = new Font(l.Font, FontStyle.Bold);
            l.Margin = new Padding(3, 10, 3, 3);
            return l;
        }

        public static TableLayoutPanel TablaCampos()
        {
            TableLayoutPanel t = new TableLayoutPanel();
            t.Dock = DockStyle.Top;
            t.AutoSize = true;
            t.ColumnCount = 2;
            t.Padding = new Padding(12);
            t.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 150));
            t.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            return t;
        }

        public static void Fila(TableLayoutPanel tabla, string etiqueta, Control control)
        {
            Label l = new Label();
            l.Text = etiqueta;
            l.AutoSize = true;
            l.Anchor = AnchorStyles.Left;
            l.Margin = new Padding(3, 8, 3, 8);
            if (control is Button || control is CheckBox) control.Anchor = AnchorStyles.Left;
            else control.Anchor = AnchorStyles.Left | AnchorStyles.Right;
            tabla.Controls.Add(l);
            tabla.Controls.Add(control);
        }

        public static FlowLayoutPanel BarraBotones(DockStyle posicion)
        {
            FlowLayoutPanel p = new FlowLayoutPanel();
            p.Dock = posicion;
            p.Height = 48;
            p.Padding = new Padding(8);
            return p;
        }

        public static DataGridView Grilla(params string[] columnas)
        {
            DataGridView g = new DataGridView();
            g.AllowUserToAddRows = false;
            g.AllowUserToDeleteRows = false;
            g.ReadOnly = true;
            g.RowHeadersVisible = false;
            g.MultiSelect = false;
            g.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
            g.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
            g.BackgroundColor = Color.White;
            g.EnableHeadersVisualStyles = false;
            g.ColumnHeadersDefaultCellStyle.BackColor = Paleta.Negro;
            g.ColumnHeadersDefaultCellStyle.ForeColor = Color.White;
            g.ColumnHeadersDefaultCellStyle.SelectionBackColor = Paleta.Negro;
            g.ColumnHeadersDefaultCellStyle.SelectionForeColor = Color.White;
            g.DefaultCellStyle.SelectionBackColor = Paleta.Amarillo;
            g.DefaultCellStyle.SelectionForeColor = Color.Black;
            foreach (string c in columnas) g.Columns.Add(c, c);
            return g;
        }

        /// <summary>Agrega una fila a la grilla y guarda el Id del registro en la fila.</summary>
        public static void AgregarFila(DataGridView g, int id, params object[] valores)
        {
            int i = g.Rows.Add(valores);
            g.Rows[i].Tag = id;
        }

        public static int IdSeleccionado(DataGridView g)
        {
            if (g.SelectedRows.Count == 0) return 0;
            object tag = g.SelectedRows[0].Tag;
            return tag == null ? 0 : (int)tag;
        }

        public static void MarcarError(Control c)
        {
            CampoDireccion dir = c as CampoDireccion;
            if (dir != null) dir.Marcar();
            else c.BackColor = Color.MistyRose;
        }

        public static void LimpiarMarcas(IEnumerable<Control> controles)
        {
            foreach (Control c in controles)
            {
                CampoDireccion dir = c as CampoDireccion;
                if (dir != null) dir.Limpiar();
                else c.BackColor = SystemColors.Window;
            }
        }

        public static Label Texto(string texto)
        {
            Label l = new Label();
            l.Text = texto;
            l.AutoSize = true;
            l.Margin = new Padding(3, 7, 3, 3);
            return l;
        }

        public static void MarcarErrores(Resultado r, Dictionary<string, Control> campos)
        {
            foreach (ErrorCampo e in r.Errores)
            {
                Control c;
                if (campos.TryGetValue(e.Campo, out c)) MarcarError(c);
            }
        }

        /// <summary>Pide un texto al usuario; devuelve null si cancela.</summary>
        public static string PedirTexto(IWin32Window dueno, string titulo, string pregunta)
        {
            using (FormBase f = new FormBase())
            {
                ConfigurarDialogo(f, titulo, 420, 150);
                Panel cuerpo = new Panel();
                cuerpo.Dock = DockStyle.Fill;
                Label l = new Label();
                l.Text = pregunta;
                l.AutoSize = false;
                l.Width = 380;
                l.Height = 36;
                l.Location = new Point(10, 8);
                TextBox t = new TextBox();
                t.Location = new Point(10, 50);
                t.Width = 380;
                Button ok = Boton("Aceptar", delegate { f.DialogResult = DialogResult.OK; });
                Button no = Boton("Cancelar", delegate { f.DialogResult = DialogResult.Cancel; });
                ok.Location = new Point(210, 92);
                no.Location = new Point(300, 92);
                cuerpo.Controls.Add(l);
                cuerpo.Controls.Add(t);
                cuerpo.Controls.Add(ok);
                cuerpo.Controls.Add(no);
                f.Controls.Add(cuerpo);
                f.AcceptButton = ok;
                return f.ShowDialog(dueno) == DialogResult.OK ? t.Text : null;
            }
        }

        // ---------- Logo y encabezado ----------

        static MemoryStream logoDatos;
        static Image logo;

        /// <summary>Carga el logo incrustado en el programa (Recursos\logo.png). Devuelve null si no se encuentra.</summary>
        public static Image CargarLogo()
        {
            if (logo != null) return logo;
            try
            {
                using (Stream origen = Assembly.GetExecutingAssembly().GetManifestResourceStream("logo.png"))
                {
                    if (origen == null) return null;
                    logoDatos = new MemoryStream();
                    origen.CopyTo(logoDatos);
                    logo = Image.FromStream(logoDatos);   // el flujo debe seguir abierto mientras se use la imagen
                }
            }
            catch (Exception)
            {
                logo = null;
            }
            return logo;
        }

        /// <summary>
        /// Franja superior con el logo en su tamaño original (para que se lea) sobre el mismo gris del logo,
        /// con un texto opcional a la derecha y una línea amarilla abajo.
        /// </summary>
        public static Panel CrearEncabezado(string detalle)
        {
            Panel p = new Panel();
            p.Dock = DockStyle.Top;
            p.BackColor = Paleta.FondoLogo;

            Image img = CargarLogo();
            int alto;
            if (img != null)
            {
                PictureBox pb = new PictureBox();
                pb.Image = img;
                pb.SizeMode = PictureBoxSizeMode.CenterImage;   // sin escalar: se ve nítido y legible
                pb.Dock = DockStyle.Left;
                pb.Width = img.Width + 24;
                pb.BackColor = Paleta.FondoLogo;
                p.Controls.Add(pb);
                alto = img.Height + 12;
            }
            else
            {
                Label nombre = new Label();
                nombre.Text = "PLOMO CONSTRUCCIONES";
                nombre.Font = new Font("Segoe UI", 16f, FontStyle.Bold);
                nombre.ForeColor = Paleta.Negro;
                nombre.AutoSize = false;
                nombre.Width = 360;
                nombre.TextAlign = ContentAlignment.MiddleLeft;
                nombre.Padding = new Padding(12, 0, 0, 0);
                nombre.Dock = DockStyle.Left;
                p.Controls.Add(nombre);
                alto = 80;
            }

            if (!string.IsNullOrEmpty(detalle))
            {
                Label l = new Label();
                l.Text = detalle;
                l.ForeColor = Paleta.TextoSecundario;
                l.BackColor = Paleta.FondoLogo;
                l.AutoSize = false;
                l.Width = 300;
                l.TextAlign = ContentAlignment.MiddleRight;
                l.Padding = new Padding(0, 0, 12, 0);
                l.Dock = DockStyle.Right;
                p.Controls.Add(l);
            }

            Panel linea = new Panel();
            linea.Dock = DockStyle.Bottom;
            linea.Height = 4;
            linea.BackColor = Paleta.Amarillo;
            p.Controls.Add(linea);

            p.Height = alto + linea.Height;
            return p;
        }
    }
}
