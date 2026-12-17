using System;
using System.Collections.Generic;
using System.Text;

namespace PlomoApp
{
    public class ErrorCampo
    {
        public string Campo;
        public string Mensaje;
        public ErrorCampo(string campo, string mensaje) { Campo = campo; Mensaje = mensaje; }
    }

    public class Resultado
    {
        public bool Ok;
        public string Mensaje;
        public int Id;
        public int ConflictoHoras;  // registros de horas que chocan con una novedad (HU04 esc. 2)
        public Asignacion Choque;   // asignación vigente que impidió asignar (HU02 escenario 2)
        public List<ErrorCampo> Errores = new List<ErrorCampo>();

        public void Error(string campo, string mensaje) { Errores.Add(new ErrorCampo(campo, mensaje)); }

        public bool TieneCampo(string campo)
        {
            foreach (ErrorCampo e in Errores) if (e.Campo == campo) return true;
            return false;
        }

        public string Texto()
        {
            StringBuilder sb = new StringBuilder();
            foreach (ErrorCampo e in Errores) sb.AppendLine("• " + e.Mensaje);
            return sb.ToString().TrimEnd();
        }
    }

    /// <summary>Reglas de negocio de HU01 y HU02 (validaciones y permisos).</summary>
    public static partial class Servicio
    {
        public static bool PuedeGestionar(Usuario u, Obra o)
        {
            if (u == null || o == null) return false;
            if (u.Rol == Roles.CEO) return true;
            return u.Rol == Roles.Encargado && o.EncargadoId == u.Id;
        }

        static string Limpio(string s) { return s == null ? "" : s.Trim(); }

        // ---------- HU01: obras ----------

        public static Resultado GuardarObra(Usuario u, Obra o)
        {
            Resultado r = new Resultado();
            if (u == null || u.Rol != Roles.CEO)
            {
                r.Error("permiso", "Solo el CEO / Contratista puede registrar o editar obras.");
                return r;
            }

            o.Codigo = Limpio(o.Codigo); o.Nombre = Limpio(o.Nombre); o.Sede = Limpio(o.Sede);

            if (o.Codigo.Length == 0) r.Error("codigo", "El código de la obra es obligatorio.");
            else if (o.Codigo.Length > 10) r.Error("codigo", "El código no puede superar 10 caracteres.");
            if (o.Nombre.Length == 0) r.Error("nombre", "El nombre del proyecto es obligatorio.");
            else if (o.Nombre.Length > 100) r.Error("nombre", "El nombre no puede superar 100 caracteres.");
            string errSede = Direccion.Validar(o.Sede, true, "sede (dirección)");
            if (errSede != null) r.Error("sede", errSede);

            if (!o.Presupuesto.HasValue) r.Error("presupuesto", "El presupuesto del contrato es obligatorio (escriba un número).");
            else if (o.Presupuesto.Value <= 0) r.Error("presupuesto", "El presupuesto debe ser mayor que cero.");

            if (!o.CostosFijos.HasValue) r.Error("costos", "Los costos fijos son obligatorios (escriba un número).");
            else if (o.CostosFijos.Value < 0) r.Error("costos", "Los costos fijos no pueden ser negativos.");

            if (o.EncargadoId <= 0) r.Error("encargado", "Seleccione el encargado responsable de la obra.");
            if (string.IsNullOrEmpty(o.Estado)) o.Estado = EstadosObra.Activa;
            if (string.IsNullOrEmpty(o.Actividad)) o.Actividad = TiposActividad.Mamposteria;
            else if (Array.IndexOf(TiposActividad.Todos, o.Actividad) < 0) r.Error("actividad", "Seleccione una actividad válida.");

            if (r.Errores.Count == 0 && Repo.ExisteCodigoObra(o.Codigo, o.Id))
                r.Error("codigo", "Ya existe una obra con ese código.");

            if (r.Errores.Count > 0) return r;

            bool nueva = o.Id == 0;
            r.Id = Repo.GuardarObra(o, u.Id);
            r.Ok = true;
            r.Mensaje = nueva ? "La obra se registró correctamente." : "La obra se actualizó correctamente.";
            return r;
        }

        public static Resultado GuardarRequerimiento(Usuario u, int obraId, string perfil, int cantidad)
        {
            Resultado r = new Resultado();
            Obra obra = Repo.ObtenerObra(obraId);
            if (obra == null) { r.Error("obra", "La obra no existe."); return r; }
            if (!PuedeGestionar(u, obra)) { r.Error("permiso", "No tiene permiso para modificar los requerimientos de esta obra."); return r; }
            if (Array.IndexOf(Perfiles.Todos, perfil) < 0) r.Error("perfil", "Seleccione el perfil de personal.");
            if (cantidad < 0 || cantidad > 999) r.Error("cantidad", "La cantidad debe estar entre 0 y 999.");
            if (r.Errores.Count > 0) return r;

            Repo.GuardarRequerimiento(obraId, perfil, cantidad, u.Id);
            r.Ok = true;
            r.Mensaje = "Requerimiento guardado.";
            return r;
        }

        // ---------- HU02: trabajadores y asignación ----------

        public static Resultado GuardarTrabajador(Usuario u, Trabajador t)
        {
            Resultado r = new Resultado();
            if (u == null || (u.Rol != Roles.CEO && u.Rol != Roles.Encargado))
            {
                r.Error("permiso", "No tiene permiso para registrar trabajadores.");
                return r;
            }

            t.Cedula = Limpio(t.Cedula); t.Nombre = Limpio(t.Nombre);
            t.Telefono = Limpio(t.Telefono); t.Direccion = Limpio(t.Direccion);

            if (t.Cedula.Length == 0) r.Error("cedula", "La cédula es obligatoria.");
            else if (t.Cedula.Length > 15) r.Error("cedula", "La cédula no puede superar 15 caracteres.");
            if (t.Nombre.Length == 0) r.Error("nombre", "El nombre es obligatorio.");
            else if (t.Nombre.Length > 100) r.Error("nombre", "El nombre no puede superar 100 caracteres.");
            if (t.Telefono.Length > 15) r.Error("telefono", "El teléfono no puede superar 15 caracteres.");
            string errDir = Direccion.Validar(t.Direccion, false, "dirección");
            if (errDir != null) r.Error("direccion", errDir);
            if (!t.SalarioBase.HasValue) r.Error("salario", "El salario base es obligatorio (escriba un número).");
            else if (t.SalarioBase.Value <= 0) r.Error("salario", "El salario base debe ser mayor que cero.");

            if (r.Errores.Count == 0 && Repo.ExisteCedula(t.Cedula, t.Id))
                r.Error("cedula", "Ya existe un trabajador con esa cédula.");
            if (r.Errores.Count > 0) return r;

            // El estado SST solo lo cambia el CEO por ahora (lo asumirá el profesional SST en HU05).
            if (u.Rol != Roles.CEO)
            {
                Trabajador previo = t.Id > 0 ? Repo.ObtenerTrabajador(t.Id) : null;
                t.SstHabilitado = previo != null && previo.SstHabilitado;
            }

            bool nuevo = t.Id == 0;
            r.Id = Repo.GuardarTrabajador(t, u.Id);
            r.Ok = true;
            r.Mensaje = nuevo ? "Trabajador registrado." : "Trabajador actualizado.";
            return r;
        }

        public static Resultado Asignar(Usuario u, int obraId, int trabajadorId, string perfil, DateTime? inicio)
        {
            Resultado r = new Resultado();
            Obra obra = Repo.ObtenerObra(obraId);
            if (obra == null) { r.Error("obra", "La obra no existe."); return r; }
            if (!PuedeGestionar(u, obra)) { r.Error("permiso", "No tiene permiso para asignar personal en esta obra."); return r; }

            Trabajador t = trabajadorId > 0 ? Repo.ObtenerTrabajador(trabajadorId) : null;
            if (t == null) r.Error("trabajador", "Seleccione un trabajador.");
            if (string.IsNullOrEmpty(perfil) || Array.IndexOf(Perfiles.Todos, perfil) < 0)
                r.Error("rol", "Seleccione el rol del trabajador en la obra.");
            if (!inicio.HasValue) r.Error("fecha", "Indique la fecha de inicio de la asignación.");
            if (r.Errores.Count > 0) return r;

            if (obra.Estado != EstadosObra.Activa)
            {
                r.Error("obra", "Solo se puede asignar personal a obras activas.");
                return r;
            }
            if (!t.Activo)
            {
                r.Error("trabajador", "El trabajador no está activo en la empresa.");
                return r;
            }

            Asignacion choque = Repo.BuscarChoque(t.Id, inicio.Value, null);
            if (choque != null)
            {
                if (choque.ObraId == obra.Id)
                {
                    r.Error("trabajador", "El trabajador ya está asignado a esta obra.");
                }
                else
                {
                    r.Choque = choque;
                    r.Error("trabajador", "El trabajador ya tiene una asignación activa en " + choque.ObraNombre + ".");
                }
                return r;
            }

            // HU05 escenario 3: sin requisitos SST vigentes no se asigna.
            if (!t.SstHabilitado)
            {
                Repo.RegistrarBloqueoSst(t.Id, obra.Id, "ASIGNACION", u.Id);
                r.Error("sst", MensajeSst);
                return r;
            }

            Asignacion a = new Asignacion();
            a.TrabajadorId = t.Id;
            a.ObraId = obra.Id;
            a.Perfil = perfil;
            a.Tarifa = t.SalarioBase.Value;   // asocia la tarifa al centro de costos de la obra
            a.FechaInicio = inicio.Value;
            a.FechaFin = null;
            r.Id = Repo.CrearAsignacion(a, u.Id);
            r.Ok = true;
            r.Mensaje = "Trabajador asignado a la obra.";
            return r;
        }
    }
}
