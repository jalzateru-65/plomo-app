using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace PlomoApp
{
    /// <summary>
    /// Paleta de la aplicación (tomada de la cinta de señalización de obra y del logo).
    /// Los textos siempre van en negro/blanco sobre fondos claros u oscuros con buen contraste.
    /// </summary>
    public static class Paleta
    {
        public static readonly Color Amarillo = Color.FromArgb(255, 204, 0);
        public static readonly Color AmarilloOscuro = Color.FromArgb(224, 177, 0);
        public static readonly Color Negro = Color.FromArgb(38, 38, 38);
        public static readonly Color FondoLogo = Color.FromArgb(247, 247, 247);   // mismo gris del logo
        public static readonly Color TextoSecundario = Color.FromArgb(64, 64, 64);
    }

    /// <summary>
    /// Ventana base: dibuja un marco de cinta amarilla y negra alrededor del contenido.
    /// El contenido queda dentro del marco (Padding), así que nada se superpone con las franjas.
    /// </summary>
    public class FormBase : Form
    {
        public const int Marco = 12;           // grosor del marco en píxeles
        const int PeriodoFranja = 24;          // distancia horizontal entre franjas negras

        public FormBase()
        {
            Padding = new Padding(Marco);
            DoubleBuffered = true;
            SetStyle(ControlStyles.ResizeRedraw, true);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);

            Rectangle total = ClientRectangle;
            if (total.Width <= 2 * Marco || total.Height <= 2 * Marco) return;
            Rectangle interior = new Rectangle(Marco, Marco, total.Width - 2 * Marco, total.Height - 2 * Marco);

            Graphics g = e.Graphics;
            GraphicsState estado = g.Save();
            using (Region zona = new Region(total))
            {
                zona.Exclude(interior);
                g.SetClip(zona, CombineMode.Replace);
                PintarCinta(g, total);

                // Filete oscuro entre la cinta y el contenido para que el borde se vea nítido.
                using (Pen filete = new Pen(Paleta.Negro, 2f))
                {
                    g.DrawRectangle(filete, interior.X - 1, interior.Y - 1, interior.Width + 1, interior.Height + 1);
                }
            }
            g.Restore(estado);
        }

        static void PintarCinta(Graphics g, Rectangle r)
        {
            using (SolidBrush amarillo = new SolidBrush(Paleta.Amarillo))
            {
                g.FillRectangle(amarillo, r);
            }

            // Franjas inclinadas a 45 grados. Cada franja mide la mitad del periodo en horizontal;
            // el grosor del trazo perpendicular es esa medida por seno de 45 grados (0,7071).
            float grosor = (PeriodoFranja / 2f) * 0.7071f;
            SmoothingMode anterior = g.SmoothingMode;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (Pen negro = new Pen(Paleta.Negro, grosor))
            {
                for (int x = r.Left - r.Height; x < r.Right + r.Height; x += PeriodoFranja)
                {
                    g.DrawLine(negro, x, r.Bottom, x + r.Height, r.Top);
                }
            }
            g.SmoothingMode = anterior;
        }
    }
}
