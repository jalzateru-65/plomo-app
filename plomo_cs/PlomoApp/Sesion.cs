namespace PlomoApp
{
    /// <summary>Usuario que inició sesión.</summary>
    public static class Sesion
    {
        public static Usuario Usuario;

        /// <summary>true cuando el usuario pidió "Cerrar sesión" (y no "Salir"): se vuelve a mostrar el inicio de sesión.</summary>
        public static bool CerrarSesion;
    }
}
