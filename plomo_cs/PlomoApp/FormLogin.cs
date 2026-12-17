using System;
using System.Drawing;
using System.Windows.Forms;

namespace PlomoApp
{
    public class FormLogin : FormBase
    {
        TextBox txtUsuario;
        TextBox txtClave;
        Label lblError;

        public FormLogin()
        {
            Ui.ConfigurarDialogo(this, "Iniciar sesión", 420, 370);
            StartPosition = FormStartPosition.CenterScreen;

            Panel encabezado = Ui.CrearEncabezado(null);   // logo de la empresa

            // El cuerpo agrupa los campos; sus posiciones son relativas a este panel (dentro del marco).
            Panel cuerpo = new Panel();
            cuerpo.Dock = DockStyle.Fill;

            Label titulo = new Label();
            titulo.Text = "Iniciar sesión";
            titulo.Font = new Font(Font.FontFamily, 12f, FontStyle.Bold);
            titulo.AutoSize = true;
            titulo.Location = new Point(14, 14);

            Label lblU = new Label(); lblU.Text = "Usuario"; lblU.AutoSize = true; lblU.Location = new Point(14, 58);
            txtUsuario = new TextBox(); txtUsuario.Location = new Point(100, 54); txtUsuario.Width = 280;

            Label lblC = new Label(); lblC.Text = "Clave"; lblC.AutoSize = true; lblC.Location = new Point(14, 93);
            txtClave = new TextBox(); txtClave.Location = new Point(100, 89); txtClave.Width = 280;
            txtClave.UseSystemPasswordChar = true;

            lblError = new Label();
            lblError.ForeColor = Color.Firebrick;
            lblError.AutoSize = true;
            lblError.Location = new Point(100, 122);

            Button btnEntrar = Ui.Boton("Entrar", delegate { Entrar(); });
            btnEntrar.Location = new Point(100, 148);
            Button btnSalir = Ui.Boton("Salir", delegate { DialogResult = DialogResult.Cancel; });
            btnSalir.Location = new Point(190, 148);

            Label ayuda = new Label();
            ayuda.Text = "Usuarios de ejemplo: ceo, contador, encargado1, encargado2, sst\r\nClave de todos: demo12345";
            ayuda.ForeColor = Paleta.TextoSecundario;
            ayuda.AutoSize = true;
            ayuda.Location = new Point(14, 196);

            cuerpo.Controls.Add(titulo);
            cuerpo.Controls.Add(lblU); cuerpo.Controls.Add(txtUsuario);
            cuerpo.Controls.Add(lblC); cuerpo.Controls.Add(txtClave);
            cuerpo.Controls.Add(lblError);
            cuerpo.Controls.Add(btnEntrar); cuerpo.Controls.Add(btnSalir);
            cuerpo.Controls.Add(ayuda);

            Controls.Add(cuerpo);
            Controls.Add(encabezado);

            AcceptButton = btnEntrar;
        }

        void Entrar()
        {
            try
            {
                Usuario u = Repo.Autenticar(txtUsuario.Text.Trim(), txtClave.Text);
                if (u == null)
                {
                    lblError.Text = "Usuario o contraseña incorrectos.";
                    return;
                }
                Sesion.Usuario = u;
                DialogResult = DialogResult.OK;
            }
            catch (Exception ex)
            {
                Ui.Error("No se pudo acceder a la base de datos:\n\n" + ex.Message);
            }
        }
    }
}
