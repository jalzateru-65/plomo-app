using System;

namespace PlomoApp
{
    /// <summary>
    /// Dirección con el formato colombiano:  Tipo de vía + número de vía # número - número.
    /// Ejemplo:  Calle 12 A # 8 Sur - 22
    /// Se guarda como un solo texto con ese formato.
    /// </summary>
    public class Direccion
    {
        // Las más largas primero, para que "Avenida Calle" se reconozca antes que "Avenida".
        public static readonly string[] Tipos = new string[]
        {
            "Avenida Carrera", "Avenida Calle", "Autopista", "Avenida", "Calle", "Carrera",
            "Circular", "Circunvalar", "Diagonal", "Kilómetro", "Transversal", "Variante", "Vereda"
        };

        public const string Ejemplo = "Calle 12 A # 8 Sur - 22";

        public string Tipo;
        public string Via;    // Ej. 12 A
        public string Num1;   // Ej. 8 Sur
        public string Num2;   // Ej. 22

        static string Limpiar(string s)
        {
            return s == null ? "" : s.Replace("#", "").Trim();
        }

        /// <summary>Arma el texto. Si todo está vacío devuelve ""; si falta algo queda incompleto y no pasa la validación.</summary>
        public static string Componer(string tipo, string via, string num1, string num2)
        {
            tipo = Limpiar(tipo); via = Limpiar(via); num1 = Limpiar(num1); num2 = Limpiar(num2);
            if (tipo.Length == 0 && via.Length == 0 && num1.Length == 0 && num2.Length == 0) return "";
            return tipo + " " + via + " # " + num1 + " - " + num2;
        }

        public static bool TryParse(string texto, out Direccion d)
        {
            d = null;
            if (string.IsNullOrEmpty(texto)) return false;
            string s = texto.Trim();

            int numeral = s.IndexOf(" # ");
            if (numeral < 0) return false;
            string izquierda = s.Substring(0, numeral);
            string derecha = s.Substring(numeral + 3);

            int guion = derecha.LastIndexOf(" - ");
            if (guion < 0) return false;
            string num1 = derecha.Substring(0, guion).Trim();
            string num2 = derecha.Substring(guion + 3).Trim();
            if (num1.Length == 0 || num2.Length == 0) return false;

            foreach (string tipo in Tipos)
            {
                if (izquierda.StartsWith(tipo + " "))
                {
                    string via = izquierda.Substring(tipo.Length + 1).Trim();
                    if (via.Length == 0) return false;
                    d = new Direccion();
                    d.Tipo = tipo; d.Via = via; d.Num1 = num1; d.Num2 = num2;
                    return true;
                }
            }
            return false;
        }

        /// <summary>Devuelve null si es válida; si no, el mensaje de error.</summary>
        public static string Validar(string texto, bool obligatoria, string nombreCampo)
        {
            if (string.IsNullOrEmpty(texto) || texto.Trim().Length == 0)
                return obligatoria ? "La " + nombreCampo + " es obligatoria." : null;
            Direccion d;
            if (!TryParse(texto, out d))
                return "Complete la " + nombreCampo + ": tipo de vía, número de vía y los dos números (Ej. " + Ejemplo + ").";
            return null;
        }
    }
}
