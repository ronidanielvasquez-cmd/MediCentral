using System.Data;
using Dapper;
using MediCentralAPI.Data;
using MediCentralAPI.Models;
using MediCentralAPI.Seguridad;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace MediCentralAPI.Controllers;

[ApiController]
[Route("api/auth")]
public class AuthController(Db db, TokenService tokens, IConfiguration config) : ControllerBase
{
    private const string MsgIncorrecto = "Usuario o contraseña incorrectos.";
    private const string MsgBloqueado = "Usuario bloqueado temporalmente. Intente más tarde.";
    private const string MsgInactivo = "El usuario está inactivo.";

    public class UsuarioLogin
    {
        public int IdUsuario { get; set; }
        public string NombreUsuario { get; set; } = "";
        public string ContrasenaHash { get; set; } = "";
        public string UsuarioActivo { get; set; } = "";
        public string PersonaActiva { get; set; } = "";
        public string RolActivo { get; set; } = "";
        public string NombreRol { get; set; } = "";
        public string NombreCompleto { get; set; } = "";
        public int Bloqueado { get; set; }
    }

    /// <summary>Inicia sesión y devuelve el token. 401 = datos incorrectos, 403 = usuario inactivo, 423 = bloqueado.</summary>
    [AllowAnonymous]
    [HttpPost("login")]
    public async Task<IActionResult> Login([FromBody] LoginRequest dto)
    {
        const string sql = @"
            SELECT u.idUsuario, u.nombreUsuario, u.contrasenaHash,
                   u.activo AS usuarioActivo, p.activo AS personaActiva, r.activo AS rolActivo,
                   r.nombreRol, p.nombres + N' ' + p.apellidos AS nombreCompleto,
                   CASE WHEN u.bloqueadoHasta IS NOT NULL AND u.bloqueadoHasta > GETDATE() THEN 1 ELSE 0 END AS bloqueado
            FROM dbo.Usuario u
            JOIN dbo.Persona p ON p.idPersona = u.idPersona
            JOIN dbo.Rol r     ON r.idRol = u.idRol
            WHERE u.nombreUsuario = @nombre";

        await using var con = await db.OpenAsync();
        var u = await con.QueryFirstOrDefaultAsync<UsuarioLogin>(sql, new { nombre = dto.NombreUsuario.Trim() });

        if (u is null)
        {
            Contrasenas.Verificar(dto.Contrasena, Contrasenas.HashFalso);   // mismo tiempo de respuesta que un usuario real
            return Unauthorized(new { error = MsgIncorrecto });
        }

        if (u.Bloqueado == 1)
            return StatusCode(StatusCodes.Status423Locked, new { error = MsgBloqueado });

        if (!Contrasenas.Verificar(dto.Contrasena, u.ContrasenaHash))
        {
            // Suma el intento fallido (si un bloqueo anterior ya venció, el conteo empieza de nuevo)
            // y bloquea al usuario al llegar al máximo de intentos seguidos.
            var bloqueado = await con.ExecuteScalarAsync<int>(@"
                SET NOCOUNT ON;
                UPDATE dbo.Usuario SET intentosFallidos = 0, bloqueadoHasta = NULL
                WHERE idUsuario = @id AND bloqueadoHasta IS NOT NULL AND bloqueadoHasta <= GETDATE();

                UPDATE dbo.Usuario SET intentosFallidos = intentosFallidos + 1 WHERE idUsuario = @id;

                UPDATE dbo.Usuario SET bloqueadoHasta = DATEADD(MINUTE, @minutos, GETDATE())
                WHERE idUsuario = @id AND intentosFallidos >= @max;

                SELECT CASE WHEN bloqueadoHasta IS NOT NULL AND bloqueadoHasta > GETDATE() THEN 1 ELSE 0 END
                FROM dbo.Usuario WHERE idUsuario = @id;",
                new
                {
                    id = u.IdUsuario,
                    max = config.GetValue("Seguridad:MaxIntentos", 5),
                    minutos = config.GetValue("Seguridad:MinutosBloqueo", 15)
                });

            return bloqueado == 1
                ? StatusCode(StatusCodes.Status423Locked, new { error = MsgBloqueado })
                : Unauthorized(new { error = MsgIncorrecto });
        }

        if (u.UsuarioActivo != "1" || u.PersonaActiva != "1" || u.RolActivo != "1")
            return StatusCode(StatusCodes.Status403Forbidden, new { error = MsgInactivo });

        // Inicio correcto: el contador de intentos vuelve a 0, se quita el bloqueo y se guarda el último acceso.
        await con.ExecuteAsync(
            "UPDATE dbo.Usuario SET intentosFallidos = 0, bloqueadoHasta = NULL, ultimoAcceso = GETDATE() WHERE idUsuario = @id",
            new { id = u.IdUsuario });

        var (token, expira) = tokens.Crear(u.IdUsuario, u.NombreUsuario, u.NombreRol, u.NombreCompleto);
        return Ok(new
        {
            token,
            expiraUtc = expira,
            usuario = new { idUsuario = u.IdUsuario, nombreUsuario = u.NombreUsuario, nombreCompleto = u.NombreCompleto, rol = u.NombreRol }
        });
    }

    /// <summary>Datos del usuario que tiene la sesión abierta (lee el token).</summary>
    [HttpGet("yo")]
    public IActionResult Yo() => Ok(new
    {
        idUsuario = int.Parse(User.FindFirst("sub")!.Value),
        nombreUsuario = User.FindFirst("unique_name")?.Value,
        nombreCompleto = User.FindFirst("nombre")?.Value,
        rol = User.FindFirst("role")?.Value
    });

    /// <summary>Cambia la contraseña del usuario con sesión abierta (pide la actual).</summary>
    [HttpPut("contrasena")]
    public async Task<IActionResult> CambiarContrasena([FromBody] CambiarContrasena dto)
    {
        var id = int.Parse(User.FindFirst("sub")!.Value);

        await using var con = await db.OpenAsync();
        var hashActual = await con.ExecuteScalarAsync<string>(
            "SELECT contrasenaHash FROM dbo.Usuario WHERE idUsuario = @id AND activo = '1'", new { id });

        if (hashActual is null || !Contrasenas.Verificar(dto.ContrasenaActual, hashActual))
            return BadRequest(new { error = "La contraseña actual es incorrecta." });

        await con.ExecuteAsync(
            "UPDATE dbo.Usuario SET contrasenaHash = @hash, intentosFallidos = 0, bloqueadoHasta = NULL WHERE idUsuario = @id",
            new { id, hash = Contrasenas.Hash(dto.ContrasenaNueva) });

        return Ok(new { mensaje = "Contraseña actualizada correctamente" });
    }
}
