using System.Data;
using Dapper;
using MediCentralAPI.Data;
using MediCentralAPI.Models;
using MediCentralAPI.Seguridad;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace MediCentralAPI.Controllers;

[ApiController]
[Route("api/usuarios")]
[Authorize(Roles = Roles.Administrador)]
public class UsuariosController(Db db) : ControllerBase
{
    /// <summary>Crea un usuario para una persona ya registrada (solo Administrador).</summary>
    [HttpPost]
    public async Task<IActionResult> Crear([FromBody] UsuarioCrear dto)
    {
        var nombre = dto.NombreUsuario.Trim();
        await using var con = await db.OpenAsync();

        if (await con.ExecuteScalarAsync<int>(
                "SELECT COUNT(*) FROM dbo.Persona WHERE idPersona = @IdPersona AND activo = '1'", new { dto.IdPersona }) == 0)
            return BadRequest(new { error = "La persona no existe o está inactiva." });

        if (await con.ExecuteScalarAsync<int>(
                "SELECT COUNT(*) FROM dbo.Usuario WHERE idPersona = @IdPersona", new { dto.IdPersona }) > 0)
            return BadRequest(new { error = "La persona ya tiene un usuario." });

        if (await con.ExecuteScalarAsync<int>(
                "SELECT COUNT(*) FROM dbo.Rol WHERE idRol = @IdRol AND activo = '1'", new { dto.IdRol }) == 0)
            return BadRequest(new { error = "El rol no existe o está inactivo." });

        if (await con.ExecuteScalarAsync<int>(
                "SELECT COUNT(*) FROM dbo.Usuario WHERE nombreUsuario = @nombre", new { nombre }) > 0)
            return BadRequest(new { error = "Ese nombre de usuario ya está en uso." });

        var id = await con.ExecuteScalarAsync<int>(@"
            INSERT INTO dbo.Usuario (idPersona, idRol, nombreUsuario, contrasenaHash, intentosFallidos, bloqueadoHasta, ultimoAcceso, fechaCreacion, activo)
            OUTPUT INSERTED.idUsuario
            VALUES (@IdPersona, @IdRol, @nombre, @hash, 0, NULL, NULL, GETDATE(), '1')",
            new { dto.IdPersona, dto.IdRol, nombre, hash = Contrasenas.Hash(dto.Contrasena) });

        return StatusCode(StatusCodes.Status201Created, new { idUsuario = id, mensaje = "Usuario creado correctamente" });
    }

    /// <summary>Lista de usuarios con su persona y rol. Nunca devuelve la contraseña ni su hash.</summary>
    [HttpGet]
    public async Task<IActionResult> Listar()
    {
        const string sql = @"
            SELECT u.idUsuario, u.nombreUsuario, u.idPersona, p.nombres + N' ' + p.apellidos AS nombreCompleto,
                   u.idRol, r.nombreRol AS rol, u.activo, u.intentosFallidos,
                   CASE WHEN u.bloqueadoHasta IS NOT NULL AND u.bloqueadoHasta > GETDATE() THEN 1 ELSE 0 END AS bloqueado,
                   u.ultimoAcceso, u.fechaCreacion
            FROM dbo.Usuario u
            JOIN dbo.Persona p ON p.idPersona = u.idPersona
            JOIN dbo.Rol r     ON r.idRol = u.idRol
            ORDER BY u.nombreUsuario";

        await using var con = await db.OpenAsync();
        return Ok(await con.QueryAsync(sql));
    }

    /// <summary>Personas activas que todavía no tienen usuario (para llenar el combo al crear uno).</summary>
    [HttpGet("personas-sin-usuario")]
    public async Task<IActionResult> PersonasSinUsuario()
    {
        const string sql = @"
            SELECT p.idPersona, p.nombres + N' ' + p.apellidos AS nombreCompleto, p.numeroIdentificacion
            FROM dbo.Persona p
            WHERE p.activo = '1' AND NOT EXISTS (SELECT 1 FROM dbo.Usuario u WHERE u.idPersona = p.idPersona)
            ORDER BY p.nombres, p.apellidos";

        await using var con = await db.OpenAsync();
        return Ok(await con.QueryAsync(sql));
    }

    /// <summary>Cambia el rol, activa o desactiva, restablece la contraseña o desbloquea a un usuario.
    /// Un administrador no puede desactivarse a sí mismo ni dejar al sistema sin administrador activo.</summary>
    [HttpPut("{id:int}")]
    public async Task<IActionResult> Actualizar(int id, [FromBody] UsuarioActualizar dto)
    {
        var propio = int.Parse(User.FindFirst("sub")!.Value);
        if (id == propio && !dto.Activo)
            return BadRequest(new { error = "No puede desactivar su propio usuario." });

        await using var con = await db.OpenAsync();

        var actual = await con.QueryFirstOrDefaultAsync<(int IdRol, string Activo)?>(
            "SELECT idRol, activo FROM dbo.Usuario WHERE idUsuario = @id", new { id });
        if (actual is null) return NotFound(new { error = "El usuario no existe." });

        if (await con.ExecuteScalarAsync<int>(
                "SELECT COUNT(*) FROM dbo.Rol WHERE idRol = @IdRol AND activo = '1'", new { dto.IdRol }) == 0)
            return BadRequest(new { error = "El rol no existe o está inactivo." });

        // No dejar al sistema sin administrador activo.
        var idRolAdmin = await con.ExecuteScalarAsync<int>("SELECT idRol FROM dbo.Rol WHERE nombreRol = 'Administrador'");
        if (actual.Value.IdRol == idRolAdmin && actual.Value.Activo == "1" && (dto.IdRol != idRolAdmin || !dto.Activo)
            && await con.ExecuteScalarAsync<int>(
                "SELECT COUNT(*) FROM dbo.Usuario WHERE idRol = @idRolAdmin AND activo = '1' AND idUsuario <> @id",
                new { idRolAdmin, id }) == 0)
            return BadRequest(new { error = "Debe quedar al menos un administrador activo." });

        await con.ExecuteAsync(@"
            UPDATE dbo.Usuario
            SET idRol = @IdRol,
                activo = @Activo,
                contrasenaHash = ISNULL(@Hash, contrasenaHash),
                intentosFallidos = CASE WHEN @Desbloquear = 1 THEN 0 ELSE intentosFallidos END,
                bloqueadoHasta   = CASE WHEN @Desbloquear = 1 THEN NULL ELSE bloqueadoHasta END
            WHERE idUsuario = @id",
            new
            {
                id, dto.IdRol, Activo = Sp.Flag(dto.Activo),
                Hash = string.IsNullOrEmpty(dto.NuevaContrasena) ? null : Contrasenas.Hash(dto.NuevaContrasena),
                Desbloquear = dto.Desbloquear ? 1 : 0
            });

        return Ok(new { mensaje = "Usuario actualizado correctamente" });
    }
}
