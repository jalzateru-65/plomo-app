using System;
using System.Drawing;
using System.Windows.Forms;

namespace PlomoApp
{
    /// <summary>
    /// Campo de dirección con el formato colombiano:
    /// Tipo de vía + número de vía, y debajo Número # - Número.
    /// Valor devuelve el texto "Calle 12 A # 8 Sur - 22" (vacío si no se escribió nada).
    /// </summary>
    public class CampoDireccion : TableLayoutPanel
    {
        readonly ComboBox cmbTipo;
        readonly TextBox txtVia, txtNum1, txtNum2;

        public CampoDireccion()
        {
            AutoSize = true;
            ColumnCount = 2;
            ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
            ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));

            cmbTipo = new ComboBox();
            cmbTipo.DropDownStyle = ComboBoxStyle.DropDownList;
            cmbTipo.Items.Add("Selecciona el tipo de vía");
            string[] ordenados = (string[])Direccion.Tipos.Clone();
            Array.Sort(ordenados);
            foreach (string t in ordenados) cmbTipo.Items.Add(t);
            cmbTipo.SelectedIndex = 0;
            cmbTipo.Dock = DockStyle.Fill;

            txtVia = Caja("Ej. 12 A");
            txtNum1 = Caja("Ej. 8 Sur");
            txtNum2 = Caja("Ej. 22");

            Label lblTipo = Etiqueta("Tipo de vía");
            Label lblNum = Etiqueta("Número");

            Controls.Add(lblTipo, 0, 0);
            SetColumnSpan(lblTipo, 2);
            Controls.Add(cmbTipo, 0, 1);
            Controls.Add(txtVia, 1, 1);
            Controls.Add(lblNum, 0, 2);
            SetColumnSpan(lblNum, 2);
            Controls.Add(txtNum1, 0, 3);
            Controls.Add(txtNum2, 1, 3);
        }

        static TextBox Caja(string ejemplo)
        {
            TextBox t = new TextBox();
            t.PlaceholderText = ejemplo;
            t.Dock = DockStyle.Fill;
            return t;
        }

        static Label Etiqueta(string texto)
        {
            Label l = new Label();
            l.Text = texto;
            l.AutoSize = true;
            l.Font = new Font(l.Font, FontStyle.Bold);
            l.Margin = new Padding(3, 6, 3, 2);
            return l;
        }

        string TipoElegido
        {
            get { return cmbTipo.SelectedIndex > 0 ? cmbTipo.SelectedItem.ToString() : ""; }
        }

        public string Valor
        {
            get { return Direccion.Componer(TipoElegido, txtVia.Text, txtNum1.Text, txtNum2.Text); }
            set
            {
                Direccion d;
                if (Direccion.TryParse(value, out d))
                {
                    int i = cmbTipo.Items.IndexOf(d.Tipo);
                    cmbTipo.SelectedIndex = i >= 0 ? i : 0;
                    txtVia.Text = d.Via; txtNum1.Text = d.Num1; txtNum2.Text = d.Num2;
                }
                else
                {
                    cmbTipo.SelectedIndex = 0;
                    txtVia.Text = ""; txtNum1.Text = ""; txtNum2.Text = "";
                }
            }
        }

        /// <summary>Resalta los campos vacíos (o todos si no se escribió nada).</summary>
        public void Marcar()
        {
            bool todoVacio = TipoElegido.Length == 0 && txtVia.Text.Trim().Length == 0
                             && txtNum1.Text.Trim().Length == 0 && txtNum2.Text.Trim().Length == 0;
            if (todoVacio || TipoElegido.Length == 0) cmbTipo.BackColor = Color.MistyRose;
            if (todoVacio || txtVia.Text.Trim().Length == 0) txtVia.BackColor = Color.MistyRose;
            if (todoVacio || txtNum1.Text.Trim().Length == 0) txtNum1.BackColor = Color.MistyRose;
            if (todoVacio || txtNum2.Text.Trim().Length == 0) txtNum2.BackColor = Color.MistyRose;
        }

        public void Limpiar()
        {
            cmbTipo.BackColor = SystemColors.Window;
            txtVia.BackColor = SystemColors.Window;
            txtNum1.BackColor = SystemColors.Window;
            txtNum2.BackColor = SystemColors.Window;
        }
    }
}
