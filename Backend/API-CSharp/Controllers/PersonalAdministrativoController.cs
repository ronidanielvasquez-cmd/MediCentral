using Dapper;
using MediCentralAPI.Data;
using MediCentralAPI.Seguridad;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;

namespace MediCentralAPI.Controllers;

public class AdministrativoCrear
{
    public string Nombres { get; set; } = "";
    public string Apellidos { get; set; } = "";
    public string NumeroIdentificacion { get; set; } = "";
    public DateTime FechaNacimiento { get; set; }
    public string Sexo { get; set; } = "";
    public int IdTipoIdentificacion { get; set; }
    public int? IdEstadoCivil { get; set; }
    public string Cargo { get; set; } = "";
}

public class AdministrativoActualizar : AdministrativoCrear
{
    public bool Activo { get; set; } = true;
}

[ApiController]
[Route("api/personal-administrativo")]
public class PersonalAdministrativoController(Db db) : ControllerBase
{
    private const string SelectAdmin = @"
        SELECT pa.idAdministrativo, pa.idPersona, pe.nombres, pe.apellidos,
               pe.nombres + N' ' + pe.apellidos AS nombreCompleto,
               pe.idTipoIdentificacion, ti.nombre AS tipoIdentificacion, pe.numeroIdentificacion,
               pe.fechaNacimiento, pe.sexo, pe.idEstadoCivil, pa.cargo, pa.activo
        FROM dbo.PersonalAdministrativo pa
        JOIN dbo.Persona pe            ON pe.idPersona = pa.idPersona
        JOIN dbo.TipoIdentificacion ti ON ti.idTipoIdentificacion = pe.idTipoIdentificacion";

    /// <summary>Personal administrativo con sus datos personales.</summary>
    [HttpGet]
    public async Task<IActionResult> Listar()
    {
        await using var con = await db.OpenAsync();
        return Ok(await con.QueryAsync(SelectAdmin + " ORDER BY pe.nombres, pe.apellidos"));
    }

    [HttpGet("{id:int}")]
    public async Task<IActionResult> Obtener(int id)
    {
        await using var con = await db.OpenAsync();
        var fila = await con.QueryFirstOrDefaultAsync(SelectAdmin + " WHERE pa.idAdministrativo = @id", new { id });
        return fila is null ? NotFound(new { error = "El empleado administrativo no existe." }) : Ok(fila);
    }

    private static string? Validar(AdministrativoCrear d)
    {
        if (string.IsNullOrWhiteSpace(d.Nombres) || string.IsNullOrWhiteSpace(d.Apellidos)
            || string.IsNullOrWhiteSpace(d.NumeroIdentificacion) || string.IsNullOrWhiteSpace(d.Sexo)
            || string.IsNullOrWhiteSpace(d.Cargo))
            return "Nombres, apellidos, identificación, sexo y cargo son obligatorios.";
        if (d.FechaNacimiento.Date > DateTime.Today) return "La fecha de nacimiento no puede ser futura.";
        if (d.Cargo.Trim().Length > 50) return "El cargo no puede pasar de 50 caracteres.";
        return null;
    }

    /// <summary>Registra a la persona y su puesto administrativo en una sola transacción.</summary>
    [Authorize(Roles = Roles.Administrador)]
    [HttpPost]
    public async Task<IActionResult> Crear([FromBody] AdministrativoCrear dto)
    {
        var error = Validar(dto);
        if (error is not null) return BadRequest(new { error });

        await using var con = await db.OpenAsync();

        if (await con.ExecuteScalarAsync<int>(
                "SELECT COUNT(*) FROM dbo.TipoIdentificacion WHERE idTipoIdentificacion = @IdTipoIdentificacion", new { dto.IdTipoIdentificacion }) == 0)
            return BadRequest(new { error = "El tipo de identificación no existe." });

        try
        {
            using var tx = con.BeginTransaction();
            var idPersona = await con.ExecuteScalarAsync<int>(@"
                INSERT INTO dbo.Persona (nombres, apellidos, numeroIdentificacion, fechaNacimiento, sexo,
                                         idTipoIdentificacion, idEstadoCivil, fechaRegistro, activo)
                OUTPUT INSERTED.idPersona
                VALUES (@Nombres, @Apellidos, @Numero, @FechaNacimiento, @Sexo, @IdTipoIdentificacion, @IdEstadoCivil, GETDATE(), '1')",
                new { Nombres = dto.Nombres.Trim(), Apellidos = dto.Apellidos.Trim(), Numero = dto.NumeroIdentificacion.Trim(),
                      FechaNacimiento = dto.FechaNacimiento.Date, dto.Sexo, dto.IdTipoIdentificacion, dto.IdEstadoCivil }, tx);

            var id = await con.ExecuteScalarAsync<int>(@"
                INSERT INTO dbo.PersonalAdministrativo (idPersona, cargo, activo)
                OUTPUT INSERTED.idAdministrativo
                VALUES (@idPersona, @Cargo, '1')", new { idPersona, Cargo = dto.Cargo.Trim() }, tx);

            tx.Commit();
            return StatusCode(StatusCodes.Status201Created, new { idAdministrativo = id, mensaje = "Empleado administrativo registrado correctamente" });
        }
        catch (SqlException ex) when (ex.Number is 2601 or 2627)
        {
            return Conflict(new { error = "Ya existe una persona con esa identificación." });
        }
    }

    /// <summary>Actualiza datos personales y cargo (también activar o desactivar).</summary>
    [Authorize(Roles = Roles.Administrador)]
    [HttpPut("{id:int}")]
    public async Task<IActionResult> Actualizar(int id, [FromBody] AdministrativoActualizar dto)
    {
        var error = Validar(dto);
        if (error is not null) return BadRequest(new { error });

        await using var con = await db.OpenAsync();

        var idPersona = await con.ExecuteScalarAsync<int?>(
            "SELECT idPersona FROM dbo.PersonalAdministrativo WHERE idAdministrativo = @id", new { id });
        if (idPersona is null) return NotFound(new { error = "El empleado administrativo no existe." });

        try
        {
            using var tx = con.BeginTransaction();
            await con.ExecuteAsync(@"
                UPDATE dbo.Persona
                SET nombres = @Nombres, apellidos = @Apellidos, numeroIdentificacion = @Numero, fechaNacimiento = @FechaNacimiento,
                    sexo = @Sexo, idTipoIdentificacion = @IdTipoIdentificacion, idEstadoCivil = @IdEstadoCivil
                WHERE idPersona = @idPersona",
                new { idPersona, Nombres = dto.Nombres.Trim(), Apellidos = dto.Apellidos.Trim(), Numero = dto.NumeroIdentificacion.Trim(),
                      FechaNacimiento = dto.FechaNacimiento.Date, dto.Sexo, dto.IdTipoIdentificacion, dto.IdEstadoCivil }, tx);
            await con.ExecuteAsync(
                "UPDATE dbo.PersonalAdministrativo SET cargo = @Cargo, activo = @Activo WHERE idAdministrativo = @id",
                new { id, Cargo = dto.Cargo.Trim(), Activo = Sp.Flag(dto.Activo) }, tx);
            tx.Commit();
            return Ok(new { mensaje = "Empleado administrativo actualizado correctamente" });
        }
        catch (SqlException ex) when (ex.Number is 2601 or 2627)
        {
            return Conflict(new { error = "Ya existe otra persona con esa identificación." });
        }
    }

    /// <summary>Elimina el puesto administrativo y la persona si ya no tiene otro rol ni usuario.</summary>
    [Authorize(Roles = Roles.Administrador)]
    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Eliminar(int id)
    {
        await using var con = await db.OpenAsync();

        var idPersona = await con.ExecuteScalarAsync<int?>(
            "SELECT idPersona FROM dbo.PersonalAdministrativo WHERE idAdministrativo = @id", new { id });
        if (idPersona is null) return NotFound(new { error = "El empleado administrativo no existe." });

        try
        {
            using var tx = con.BeginTransaction();
            await con.ExecuteAsync("DELETE FROM dbo.PersonalAdministrativo WHERE idAdministrativo = @id", new { id }, tx);
            await con.BorrarPersonaSiHuerfanaAsync(tx, idPersona.Value);
            tx.Commit();
            return Ok(new { mensaje = "Empleado administrativo eliminado correctamente" });
        }
        catch (SqlException ex) when (ex.Number == 547)
        {
            return BadRequest(new { error = Borrado.ErrorRelacionados });
        }
    }
}
