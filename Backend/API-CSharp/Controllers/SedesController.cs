using Dapper;
using MediCentralAPI.Data;
using MediCentralAPI.Models;
using MediCentralAPI.Seguridad;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;

namespace MediCentralAPI.Controllers;

[ApiController]
[Route("api/sedes")]
public class SedesController(Db db) : ControllerBase
{
    private const string SelectSedes = @"
        SELECT s.idSede, s.nombre, s.direccion, s.telefono, s.correo, s.activo,
               s.idCentroMedico, cm.nombre AS centroMedico,
               s.idMunicipio, m.nombre AS municipio, d.nombre AS departamento,
               (SELECT COUNT(*) FROM dbo.Consultorio c WHERE c.idSede = s.idSede AND c.activo = '1') AS consultoriosActivos
        FROM dbo.Sede s
        JOIN dbo.CentroMedico cm ON cm.idCentroMedico = s.idCentroMedico
        JOIN dbo.Municipio m     ON m.idMunicipio = s.idMunicipio
        JOIN dbo.Departamento d  ON d.idDepartamento = m.idDepartamento";

    /// <summary>Sedes, filtrables por centro médico. Por defecto solo activas.</summary>
    [HttpGet]
    public async Task<IActionResult> Listar([FromQuery] int? idCentroMedico, [FromQuery] bool incluirInactivas = false)
    {
        await using var con = await db.OpenAsync();
        var filas = await con.QueryAsync(SelectSedes + @"
            WHERE (@idCentroMedico IS NULL OR s.idCentroMedico = @idCentroMedico)
              AND (@todas = 1 OR s.activo = '1')
            ORDER BY cm.nombre, s.nombre",
            new { idCentroMedico, todas = incluirInactivas ? 1 : 0 });
        return Ok(filas);
    }

    [HttpGet("{id:int}")]
    public async Task<IActionResult> Obtener(int id)
    {
        await using var con = await db.OpenAsync();
        var fila = await con.QueryFirstOrDefaultAsync(SelectSedes + " WHERE s.idSede = @id", new { id });
        return fila is null ? NotFound(new { error = "La sede no existe." }) : Ok(fila);
    }

    /// <summary>Registra una sede. El nombre repetido dentro del centro lo controla la base (409).</summary>
    [Authorize(Roles = Roles.Administrador)]
    [HttpPost]
    public async Task<IActionResult> Crear([FromBody] SedeCrear dto)
    {
        await using var con = await db.OpenAsync();

        if (await con.ExecuteScalarAsync<int>(
                "SELECT COUNT(*) FROM dbo.CentroMedico WHERE idCentroMedico = @IdCentroMedico AND activo = '1'", new { dto.IdCentroMedico }) == 0)
            return BadRequest(new { error = "El centro médico no existe o está inactivo." });

        var id = await con.ExecuteScalarAsync<int>(@"
            INSERT INTO dbo.Sede (nombre, direccion, telefono, correo, idCentroMedico, idMunicipio, activo)
            OUTPUT INSERTED.idSede
            VALUES (@Nombre, @Direccion, @Telefono, @Correo, @IdCentroMedico, @IdMunicipio, '1')",
            new { Nombre = dto.Nombre.Trim(), dto.Direccion, dto.Telefono, dto.Correo, dto.IdCentroMedico, dto.IdMunicipio });

        return CreatedAtAction(nameof(Obtener), new { id }, new { idSede = id, mensaje = "Sede registrada correctamente" });
    }

    /// <summary>Actualiza una sede (también activar o desactivar). No cambia de centro médico.</summary>
    [Authorize(Roles = Roles.Administrador)]
    [HttpPut("{id:int}")]
    public async Task<IActionResult> Actualizar(int id, [FromBody] SedeActualizar dto)
    {
        await using var con = await db.OpenAsync();

        if (!dto.Activo && await con.ExecuteScalarAsync<int>(
                "SELECT COUNT(*) FROM dbo.Consultorio WHERE idSede = @id AND activo = '1'", new { id }) > 0)
            return BadRequest(new { error = "No se puede desactivar: la sede tiene consultorios activos." });

        var filas = await con.ExecuteAsync(@"
            UPDATE dbo.Sede
            SET nombre = @Nombre, direccion = @Direccion, telefono = @Telefono, correo = @Correo,
                idMunicipio = @IdMunicipio, activo = @Activo
            WHERE idSede = @id",
            new { id, Nombre = dto.Nombre.Trim(), dto.Direccion, dto.Telefono, dto.Correo, dto.IdMunicipio, Activo = Sp.Flag(dto.Activo) });

        return filas == 0 ? NotFound(new { error = "La sede no existe." })
                          : Ok(new { mensaje = "Sede actualizada correctamente" });
    }

    /// <summary>Elimina una sede. No se puede si tiene consultorios (elimínelos antes o use Desactivar).</summary>
    [Authorize(Roles = Roles.Administrador)]
    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Eliminar(int id)
    {
        await using var con = await db.OpenAsync();

        if (await con.ExecuteScalarAsync<int>("SELECT COUNT(*) FROM dbo.Sede WHERE idSede = @id", new { id }) == 0)
            return NotFound(new { error = "La sede no existe." });

        if (await con.ExecuteScalarAsync<int>("SELECT COUNT(*) FROM dbo.Consultorio WHERE idSede = @id", new { id }) > 0)
            return BadRequest(new { error = "No se puede eliminar: la sede tiene consultorios registrados. Elimine primero sus consultorios o use Desactivar." });

        try
        {
            await con.ExecuteAsync("DELETE FROM dbo.Sede WHERE idSede = @id", new { id });
            return Ok(new { mensaje = "Sede eliminada correctamente" });
        }
        catch (SqlException ex) when (ex.Number == 547)
        {
            return BadRequest(new { error = Borrado.ErrorRelacionados });
        }
    }
}
