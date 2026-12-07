using System.Text.RegularExpressions;
using Microsoft.Data.SqlClient;

namespace MediCentralAPI.Data;

// Traduce errores de SQL Server a (código HTTP, mensaje claro). Lo usa el manejador global de Program.cs,
// así Centros, Sedes, Especialidades, Consultorios, Personas, etc. responden 409 con un mensaje específico
// sin necesitar un try/catch en cada controlador.
public static class ErroresSql
{
    private static readonly Regex Nombre = new(@"(?:constraint|index) '([^']+)'", RegexOptions.Compiled);

    // Nombres tomados de la sección "RESTRICCIONES UNIQUE" de Archivo2_Base.sql.
    private static readonly Dictionary<string, string> Duplicados = new(StringComparer.OrdinalIgnoreCase)
    {
        ["UQ_CentroMedico_nombre"] = "Ya existe un centro médico con ese nombre.",
        ["UQ_CentroMedico_rtn"] = "Ya existe un centro médico con ese RTN.",
        ["UQ_Sede_idCentroMedico_nombre"] = "Ya existe una sede con ese nombre en ese centro médico.",
        ["UQ_EspecialidadMedica_nombreEspecialidad"] = "Ya existe una especialidad con ese nombre.",
        ["UQ_Consultorio_idSede_numeroConsultorio"] = "Ya existe un consultorio con ese número en esa sede.",
        ["UQ_Persona_idTipoIdentificacion_numeroIdentificacion"] = "Ya existe una persona con ese número de identificación.",
        ["UQ_Doctor_numeroColegiacion"] = "Ya existe un doctor con ese número de colegiación.",
        ["UQ_Enfermero_numeroLicencia"] = "Ya existe un enfermero con ese número de licencia.",
        ["UQ_Doctor_idPersona"] = "Esa persona ya está registrada como doctor.",
        ["UQ_Enfermero_idPersona"] = "Esa persona ya está registrada como enfermero.",
        ["UQ_Paciente_idPersona"] = "Esa persona ya está registrada como paciente.",
        ["UQ_PersonalAdministrativo_idPersona"] = "Esa persona ya está registrada como personal administrativo.",
        ["UQ_Usuario_nombreUsuario"] = "Ese nombre de usuario ya está en uso.",
        ["UQ_Usuario_idPersona"] = "Esa persona ya tiene un usuario.",
        ["UQ_TelefonoPersona_idPersona_numeroTelefono"] = "Esa persona ya tiene registrado ese teléfono.",
        ["UQ_CorreoPersona_idPersona_correo"] = "Esa persona ya tiene registrado ese correo.",
        ["UX_TelefonoPersona_idPersona_principal"] = "La persona ya tiene un teléfono principal.",
        ["UX_CorreoPersona_idPersona_principal"] = "La persona ya tiene un correo principal.",
        ["UX_DireccionPersona_idPersona_principal"] = "La persona ya tiene una dirección principal.",
        ["UQ_HorarioDoctor_idDoctor_diaSemana_horaInicio"] = "El doctor ya tiene un horario que empieza a esa hora ese día.",
        ["UQ_DoctorEspecialidad_idDoctor_idEspecialidad"] = "El doctor ya tiene asignada esa especialidad.",
    };

    public static (int Estado, string Mensaje) Traducir(SqlException ex)
    {
        switch (ex.Number)
        {
            case 2627:   // violación de UNIQUE constraint
            case 2601:   // violación de índice único
            {
                var m = Nombre.Match(ex.Message);
                if (m.Success && Duplicados.TryGetValue(m.Groups[1].Value, out var texto))
                    return (StatusCodes.Status409Conflict, texto);
                return (StatusCodes.Status409Conflict, "Ya existe un registro con esos datos (dato duplicado).");
            }
            case 547:    // FOREIGN KEY o CHECK
                if (ex.Message.Contains("CHECK constraint", StringComparison.OrdinalIgnoreCase))
                    return (StatusCodes.Status400BadRequest, "Alguno de los datos no cumple las reglas de la base de datos.");
                if (ex.Message.StartsWith("The DELETE", StringComparison.OrdinalIgnoreCase))
                    return (StatusCodes.Status409Conflict, "No se puede eliminar: el registro está en uso por otros datos. Desactívelo en su lugar.");
                return (StatusCodes.Status409Conflict, "Alguno de los datos relacionados no existe.");
            default:
                return (StatusCodes.Status500InternalServerError, "Error interno del servidor.");
        }
    }
}
