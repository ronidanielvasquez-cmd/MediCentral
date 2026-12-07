using System.Data;
using Dapper;

namespace MediCentralAPI.Data;

/// <summary>Ayudas para los DELETE de los controladores (SQL directo, sin procedimientos).</summary>
public static class Borrado
{
    /// <summary>
    /// Borra la Persona (y sus teléfonos, correos y direcciones) solo si ya no es paciente, doctor,
    /// enfermero ni personal administrativo y no tiene usuario. Se llama dentro de la transacción.
    /// </summary>
    public static async Task BorrarPersonaSiHuerfanaAsync(this IDbConnection con, IDbTransaction tx, int idPersona)
    {
        var roles = await con.ExecuteScalarAsync<int>(@"
            SELECT (SELECT COUNT(*) FROM dbo.Paciente              WHERE idPersona = @idPersona)
                 + (SELECT COUNT(*) FROM dbo.Doctor                WHERE idPersona = @idPersona)
                 + (SELECT COUNT(*) FROM dbo.Enfermero             WHERE idPersona = @idPersona)
                 + (SELECT COUNT(*) FROM dbo.PersonalAdministrativo WHERE idPersona = @idPersona)
                 + (SELECT COUNT(*) FROM dbo.Usuario               WHERE idPersona = @idPersona)",
            new { idPersona }, tx);
        if (roles > 0) return;

        await con.ExecuteAsync("DELETE FROM dbo.TelefonoPersona  WHERE idPersona = @idPersona", new { idPersona }, tx);
        await con.ExecuteAsync("DELETE FROM dbo.CorreoPersona    WHERE idPersona = @idPersona", new { idPersona }, tx);
        await con.ExecuteAsync("DELETE FROM dbo.DireccionPersona WHERE idPersona = @idPersona", new { idPersona }, tx);
        await con.ExecuteAsync("DELETE FROM dbo.Persona          WHERE idPersona = @idPersona", new { idPersona }, tx);
    }

    public const string ErrorRelacionados =
        "No se puede eliminar: el registro tiene datos relacionados. Use Desactivar para conservarlo.";
}
