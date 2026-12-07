using Dapper;
using MediCentralAPI.Data;
using MediCentralAPI.Models;
using MediCentralAPI.Seguridad;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;

namespace MediCentralAPI.Controllers;

[ApiController]
[Route("api/centros-medicos")]
public class CentrosMedicosController(Db db) : ControllerBase
{
    private const string SelectCentros = @"
        SELECT cm.idCentroMedico, cm.nombre, cm.razonSocial, cm.rtn, cm.telefono, cm.correo,
               cm.idTipoCentroMedico, tc.nombre AS tipoCentroMedico, cm.activo,
               (SELECT COUNT(*) FROM dbo.Sede s WHERE s.idCentroMedico = cm.idCentroMedico AND s.activo = '1') AS sedesActivas
        FROM dbo.CentroMedico cm
        JOIN dbo.TipoCentroMedico tc ON tc.idTipoCentroMedico = cm.idTipoCentroMedico";

    /// <summary>Centros médicos. Por defecto solo activos; incluirInactivos=true trae todos (pantalla de administración).</summary>
    [HttpGet]
    public async Task<IActionResult> Listar([FromQuery] bool incluirInactivos = false)
    {
        await using var con = await db.OpenAsync();
        var filas = await con.QueryAsync(SelectCentros + " WHERE @todos = 1 OR cm.activo = '1' ORDER BY cm.nombre",
            new { todos = incluirInactivos ? 1 : 0 });
        return Ok(filas);
    }

    [HttpGet("{id:int}")]
    public async Task<IActionResult> Obtener(int id)
    {
        await using var con = await db.OpenAsync();
        var fila = await con.QueryFirstOrDefaultAsync(SelectCentros + " WHERE cm.idCentroMedico = @id", new { id });
        return fila is null ? NotFound(new { error = "El centro médico no existe." }) : Ok(fila);
    }

    /// <summary>Registra un centro médico. Nombre y RTN únicos los controla la base (responde 409 si se repiten).</summary>
    [Authorize(Roles = Roles.Administrador)]
    [HttpPost]
    public async Task<IActionResult> Crear([FromBody] CentroMedicoCrear dto)
    {
        await using var con = await db.OpenAsync();
        var id = await con.ExecuteScalarAsync<int>(@"
            INSERT INTO dbo.CentroMedico (nombre, razonSocial, rtn, telefono, correo, idTipoCentroMedico, activo)
            OUTPUT INSERTED.idCentroMedico
            VALUES (@Nombre, @RazonSocial, @Rtn, @Telefono, @Correo, @IdTipoCentroMedico, '1')",
            new { Nombre = dto.Nombre.Trim(), dto.RazonSocial, dto.Rtn, dto.Telefono, dto.Correo, dto.IdTipoCentroMedico });

        return CreatedAtAction(nameof(Obtener), new { id }, new { idCentroMedico = id, mensaje = "Centro médico registrado correctamente" });
    }

    /// <summary>Actualiza un centro médico (también sirve para activarlo o desactivarlo).</summary>
    [Authorize(Roles = Roles.Administrador)]
    [HttpPut("{id:int}")]
    public async Task<IActionResult> Actualizar(int id, [FromBody] CentroMedicoActualizar dto)
    {
        await using var con = await db.OpenAsync();

        if (!dto.Activo && await con.ExecuteScalarAsync<int>(
                "SELECT COUNT(*) FROM dbo.Sede WHERE idCentroMedico = @id AND activo = '1'", new { id }) > 0)
            return BadRequest(new { error = "No se puede desactivar: el centro tiene sedes activas." });

        var filas = await con.ExecuteAsync(@"
            UPDATE dbo.CentroMedico
            SET nombre = @Nombre, razonSocial = @RazonSocial, rtn = @Rtn, telefono = @Telefono, correo = @Correo,
                idTipoCentroMedico = @IdTipoCentroMedico, activo = @Activo
            WHERE idCentroMedico = @id",
            new { id, Nombre = dto.Nombre.Trim(), dto.RazonSocial, dto.Rtn, dto.Telefono, dto.Correo,
                  dto.IdTipoCentroMedico, Activo = Sp.Flag(dto.Activo) });

        return filas == 0 ? NotFound(new { error = "El centro médico no existe." })
                          : Ok(new { mensaje = "Centro médico actualizado correctamente" });
    }

    /// <summary>Elimina un centro médico. No se puede si tiene sedes (elimínelas antes o use Desactivar).</summary>
    [Authorize(Roles = Roles.Administrador)]
    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Eliminar(int id)
    {
        await using var con = await db.OpenAsync();

        if (await con.ExecuteScalarAsync<int>("SELECT COUNT(*) FROM dbo.CentroMedico WHERE idCentroMedico = @id", new { id }) == 0)
            return NotFound(new { error = "El centro médico no existe." });

        if (await con.ExecuteScalarAsync<int>("SELECT COUNT(*) FROM dbo.Sede WHERE idCentroMedico = @id", new { id }) > 0)
            return BadRequest(new { error = "No se puede eliminar: el centro tiene sedes registradas. Elimine primero sus sedes o use Desactivar." });

        try
        {
            await con.ExecuteAsync("DELETE FROM dbo.CentroMedico WHERE idCentroMedico = @id", new { id });
            return Ok(new { mensaje = "Centro médico eliminado correctamente" });
        }
        catch (SqlException ex) when (ex.Number == 547)
        {
            return BadRequest(new { error = Borrado.ErrorRelacionados });
        }
    }
}
