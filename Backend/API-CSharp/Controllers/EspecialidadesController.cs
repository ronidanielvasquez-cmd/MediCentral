using Dapper;
using MediCentralAPI.Data;
using MediCentralAPI.Models;
using MediCentralAPI.Seguridad;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;

namespace MediCentralAPI.Controllers;

[ApiController]
[Route("api/especialidades")]
public class EspecialidadesController(Db db) : ControllerBase
{
    private const string SelectEspecialidades = @"
        SELECT e.idEspecialidad, e.nombreEspecialidad, e.descripcion, e.activo,
               (SELECT COUNT(*) FROM dbo.DoctorEspecialidad de
                JOIN dbo.Doctor d ON d.idDoctor = de.idDoctor AND d.activo = '1'
                WHERE de.idEspecialidad = e.idEspecialidad) AS doctoresActivos
        FROM dbo.EspecialidadMedica e";

    /// <summary>Especialidades. Por defecto solo activas.</summary>
    [HttpGet]
    public async Task<IActionResult> Listar([FromQuery] bool incluirInactivas = false)
    {
        await using var con = await db.OpenAsync();
        var filas = await con.QueryAsync(SelectEspecialidades + " WHERE @todas = 1 OR e.activo = '1' ORDER BY e.nombreEspecialidad",
            new { todas = incluirInactivas ? 1 : 0 });
        return Ok(filas);
    }

    [HttpGet("{id:int}")]
    public async Task<IActionResult> Obtener(int id)
    {
        await using var con = await db.OpenAsync();
        var fila = await con.QueryFirstOrDefaultAsync(SelectEspecialidades + " WHERE e.idEspecialidad = @id", new { id });
        return fila is null ? NotFound(new { error = "La especialidad no existe." }) : Ok(fila);
    }

    /// <summary>Registra una especialidad. El nombre repetido lo controla la base (409).</summary>
    [Authorize(Roles = Roles.Administrador)]
    [HttpPost]
    public async Task<IActionResult> Crear([FromBody] EspecialidadCrear dto)
    {
        await using var con = await db.OpenAsync();
        var id = await con.ExecuteScalarAsync<int>(@"
            INSERT INTO dbo.EspecialidadMedica (nombreEspecialidad, descripcion, activo)
            OUTPUT INSERTED.idEspecialidad
            VALUES (@Nombre, @Descripcion, '1')",
            new { Nombre = dto.NombreEspecialidad.Trim(), dto.Descripcion });

        return CreatedAtAction(nameof(Obtener), new { id }, new { idEspecialidad = id, mensaje = "Especialidad registrada correctamente" });
    }

    /// <summary>Actualiza una especialidad (también activar o desactivar).</summary>
    [Authorize(Roles = Roles.Administrador)]
    [HttpPut("{id:int}")]
    public async Task<IActionResult> Actualizar(int id, [FromBody] EspecialidadActualizar dto)
    {
        await using var con = await db.OpenAsync();

        if (!dto.Activo && await con.ExecuteScalarAsync<int>(@"
                SELECT COUNT(*) FROM dbo.DoctorEspecialidad de
                JOIN dbo.Doctor d ON d.idDoctor = de.idDoctor AND d.activo = '1'
                WHERE de.idEspecialidad = @id", new { id }) > 0)
            return BadRequest(new { error = "No se puede desactivar: hay doctores activos con esa especialidad." });

        var filas = await con.ExecuteAsync(@"
            UPDATE dbo.EspecialidadMedica SET nombreEspecialidad = @Nombre, descripcion = @Descripcion, activo = @Activo
            WHERE idEspecialidad = @id",
            new { id, Nombre = dto.NombreEspecialidad.Trim(), dto.Descripcion, Activo = Sp.Flag(dto.Activo) });

        return filas == 0 ? NotFound(new { error = "La especialidad no existe." })
                          : Ok(new { mensaje = "Especialidad actualizada correctamente" });
    }

    /// <summary>Elimina una especialidad. No se puede si algún doctor la tiene asignada.</summary>
    [Authorize(Roles = Roles.Administrador)]
    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Eliminar(int id)
    {
        await using var con = await db.OpenAsync();

        if (await con.ExecuteScalarAsync<int>("SELECT COUNT(*) FROM dbo.EspecialidadMedica WHERE idEspecialidad = @id", new { id }) == 0)
            return NotFound(new { error = "La especialidad no existe." });

        if (await con.ExecuteScalarAsync<int>("SELECT COUNT(*) FROM dbo.DoctorEspecialidad WHERE idEspecialidad = @id", new { id }) > 0)
            return BadRequest(new { error = "No se puede eliminar: hay doctores con esa especialidad asignada. Quítela de los doctores o use Desactivar." });

        try
        {
            await con.ExecuteAsync("DELETE FROM dbo.EspecialidadMedica WHERE idEspecialidad = @id", new { id });
            return Ok(new { mensaje = "Especialidad eliminada correctamente" });
        }
        catch (SqlException ex) when (ex.Number == 547)
        {
            return BadRequest(new { error = Borrado.ErrorRelacionados });
        }
    }
}
