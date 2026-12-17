using System;
using System.IO;
using System.Text;
using System.Windows.Forms;

namespace PlomoApp
{
    /// <summary>Guardar y abrir archivos desde las pantallas.</summary>
    public static class UiArchivos
    {
        public const string FiltroCsv = "Archivo CSV compatible con Excel (*.csv)|*.csv";
        public const string FiltroHtml = "Página web (*.html)|*.html";
        public const string FiltroTexto = "Texto (*.txt)|*.txt";

        /// <summary>Pide dónde guardar y escribe el texto en UTF-8 con BOM (así Excel respeta las tildes).</summary>
        public static void Guardar(IWin32Window dueno, string nombreSugerido, string filtro, string contenido)
        {
            using (SaveFileDialog d = new SaveFileDialog())
            {
                d.FileName = nombreSugerido;
                d.Filter = filtro;
                d.OverwritePrompt = true;
                if (d.ShowDialog(dueno) != DialogResult.OK) return;
                try
                {
                    File.WriteAllText(d.FileName, contenido, new UTF8Encoding(true));
                    Ui.Info("Archivo guardado:\r\n" + d.FileName);
                }
                catch (Exception ex)
                {
                    Ui.Error("No se pudo guardar el archivo:\r\n\r\n" + ex.Message);
                }
            }
        }

        public static string Porcentaje(decimal? v)
        {
            return v.HasValue ? (v.Value * 100m).ToString("0.0") + " %" : "-";
        }
    }
}
