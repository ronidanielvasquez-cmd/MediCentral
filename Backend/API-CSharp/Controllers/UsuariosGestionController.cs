using Dapper;
using MediCentralAPI.Data;
using MediCentralAPI.Seguridad;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace MediCentralAPI.Controllers;

// Complemento de UsuariosController (que ya tiene POST, GET, GET personas-sin-usuario y PUT).
// Agrega solo lo que faltaba: el combo de roles y DELETE. Comparte el prefijo api/usuarios.
[ApiController]
[Route("api/usuarios")]
[Authorize(Roles = Roles.Administrador)]
public class UsuariosGestionController(Db db) : ControllerBase
{
    /// <summary>Roles activos para el combo de la pantalla Usuarios.</summary>
    [HttpGet("roles-disponibles")]
    public async Task<IActionResult> RolesDisponibles()
    {
        await using var con = await db.OpenAsync();
        return Ok(await con.QueryAsync("SELECT idRol, nombreRol, descripcion FROM dbo.Rol WHERE activo = '1' ORDER BY idRol"));
    }

    private sealed class UsuarioFila
    {
        public string NombreUsuario { get; set; } = "";
        public string Rol { get; set; } = "";
        public string Activo { get; set; } = "";
    }

    /// <summary>Elimina un usuario. La Persona se conserva (sigue siendo paciente, doctor, etc.).</summary>
    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Eliminar(int id)
    {
        await using var con = await db.OpenAsync();
        var u = await con.QuerySingleOrDefaultAsync<UsuarioFila>(@"
            SELECT u.nombreUsuario AS NombreUsuario, r.nombreRol AS Rol, u.activo AS Activo
            FROM dbo.Usuario u JOIN dbo.Rol r ON r.idRol = u.idRol WHERE u.idUsuario = @id", new { id });
        if (u is null) return NotFound(new { error = "El usuario no existe." });

        // Nadie elimina su propia cuenta (el token trae sub = idUsuario).
        if (id == int.Parse(User.FindFirst("sub")!.Value))
            return BadRequest(new { error = "No puede eliminar su propio usuario." });

        // Debe quedar al menos un administrador activo.
        if (u.Rol == Roles.Administrador && u.Activo == "1" &&
            await con.ExecuteScalarAsync<int>(@"
                SELECT COUNT(*) FROM dbo.Usuario x JOIN dbo.Rol r ON r.idRol = x.idRol
                WHERE r.nombreRol = @admin AND x.activo = '1' AND x.idUsuario <> @id",
                new { admin = Roles.Administrador, id }) == 0)
            return BadRequest(new { error = "Debe quedar al menos un administrador activo." });

        // ResumenIA guarda quién pidió cada resumen (FK hacia Usuario): si ya generó alguno, solo se desactiva.
        if (await con.ExecuteScalarAsync<int>("SELECT COUNT(*) FROM dbo.ResumenIA WHERE idUsuario = @id", new { id }) > 0)
            return BadRequest(new { error = "El usuario tiene resúmenes de IA registrados. Desactívelo en lugar de eliminarlo." });

        await con.ExecuteAsync("DELETE FROM dbo.Usuario WHERE idUsuario = @id", new { id });
        return Ok(new { mensaje = $"Usuario {u.NombreUsuario} eliminado. La persona se conserva." });
    }
}
