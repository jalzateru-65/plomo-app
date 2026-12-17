using System;
using System.IO;
using System.Windows.Forms;

namespace PlomoApp
{
    static class Program
    {
        [STAThread]
        static void Main()
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);

            try
            {
                // La base de datos queda en %LocalAppData%\PlomoApp\plomo.db
                string carpeta = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "PlomoApp");
                Directory.CreateDirectory(carpeta);
                string ruta = Path.Combine(carpeta, "plomo.db");

                Db.Fabrica = delegate { return new Microsoft.Data.Sqlite.SqliteConnection("Data Source=" + ruta); };
                Db.Inicializar();
            }
            catch (Exception ex)
            {
                MessageBox.Show("No se pudo preparar la base de datos:\n\n" + ex.Message,
                    "Construcciones a Plomo", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }

            // Ciclo: inicio de sesión -> ventana principal. "Cerrar sesión" vuelve al inicio; "Salir" termina el programa.
            while (true)
            {
                Sesion.Usuario = null;
                Sesion.CerrarSesion = false;

                using (FormLogin login = new FormLogin())
                {
                    if (login.ShowDialog() != DialogResult.OK) return;
                }
                using (FormPrincipal principal = new FormPrincipal())
                {
                    principal.ShowDialog();
                }
                if (!Sesion.CerrarSesion) return;
            }
        }
    }
}
