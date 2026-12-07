using Dapper;
using MediCentralAPI.Data;
using MediCentralAPI.Models;
using MediCentralAPI.Seguridad;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient; 

namespace MediCentralAPI.Controllers;

[ApiController]
[Route("api/consultorios")]
public class ConsultoriosController(Db db) : ControllerBase
{
    private const string SelectConsultorios = @"
        SELECT c.idConsultorio, c.numeroConsultorio, c.piso, c.activo,
               c.idSede, s.nombre AS sede, cm.idCentroMedico, cm.nombre AS centroMedico
        FROM dbo.Consultorio c
        JOIN dbo.Sede s          ON s.idSede = c.idSede
        JOIN dbo.CentroMedico cm ON cm.idCentroMedico = s.idCentroMedico";

    /// <summary>Consultorios, filtrables por sede. Por defecto solo activos.</summary>
    [HttpGet]
    public async Task<IActionResult> Listar([FromQuery] int? idSede, [FromQuery] bool incluirInactivos = false)
    {
        await using var con = await db.OpenAsync();
        var filas = await con.QueryAsync(SelectConsultorios + @"
            WHERE (@idSede IS NULL OR c.idSede = @idSede)
              AND (@todos = 1 OR c.activo = '1')
            ORDER BY cm.nombre, s.nombre, c.numeroConsultorio",
            new { idSede, todos = incluirInactivos ? 1 : 0 });
        return Ok(filas);
    }

    [HttpGet("{id:int}")]
    public async Task<IActionResult> Obtener(int id)
    {
        await using var con = await db.OpenAsync();
        var fila = await con.QueryFirstOrDefaultAsync(SelectConsultorios + " WHERE c.idConsultorio = @id", new { id });
        return fila is null ? NotFound(new { error = "El consultorio no existe." }) : Ok(fila);
    }

    /// <summary>Registra un consultorio.</summary>
    [Authorize(Roles = Roles.Administrador)]
    [HttpPost]
    public async Task<IActionResult> Crear([FromBody] ConsultorioCrear dto)
    {
        await using var con = await db.OpenAsync();

        if (await con.ExecuteScalarAsync<int>(
                "SELECT COUNT(*) FROM dbo.Sede WHERE idSede = @IdSede AND activo = '1'", new { dto.IdSede }) == 0)
            return BadRequest(new { error = "La sede no existe o está inactiva." });

        var numeroLimpio = dto.NumeroConsultorio?.Trim() ?? string.Empty;

        try
        {
            var id = await con.ExecuteScalarAsync<int>(@"
                INSERT INTO dbo.Consultorio (idSede, numeroConsultorio, piso, activo)
                OUTPUT INSERTED.idConsultorio
                VALUES (@IdSede, @Numero, @Piso, '1')",
                new { dto.IdSede, Numero = numeroLimpio, dto.Piso });

            return CreatedAtAction(nameof(Obtener), new { id }, new { idConsultorio = id, mensaje = "Consultorio registrado correctamente" });
        }
        catch (SqlException ex) when (ex.Number is 2601 or 2627)
        {
            return Conflict(new { error = $"Ya existe el consultorio '{numeroLimpio}' en la sede {dto.IdSede}." });
        }
    }

    /// <summary>Actualiza un consultorio (también activar o desactivar). No cambia de sede.</summary>
    [Authorize(Roles = Roles.Administrador)]
    [HttpPut("{id:int}")]
    public async Task<IActionResult> Actualizar(int id, [FromBody] ConsultorioActualizar dto)
    {
        await using var con = await db.OpenAsync();

        if (!dto.Activo && await con.ExecuteScalarAsync<int>($@"
                SELECT COUNT(*) FROM dbo.Cita c
                WHERE c.idConsultorio = @id AND c.fechaHora > GETDATE() AND {EstadosCita.SqlVigente("c")}", new { id }) > 0)
            return BadRequest(new { error = "No se puede desactivar: el consultorio tiene citas futuras vigentes." });

        var numeroLimpio = dto.NumeroConsultorio?.Trim() ?? string.Empty;

        try
        {
            var filas = await con.ExecuteAsync(@"
                UPDATE dbo.Consultorio SET numeroConsultorio = @Numero, piso = @Piso, activo = @Activo
                WHERE idConsultorio = @id",
                new { id, Numero = numeroLimpio, dto.Piso, Activo = Sp.Flag(dto.Activo) });

            return filas == 0 ? NotFound(new { error = "El consultorio no existe." })
                              : Ok(new { mensaje = "Consultorio actualizado correctamente" });
        }
        catch (SqlException ex) when (ex.Number is 2601 or 2627)
        {
            return Conflict(new { error = $"Ya existe otro consultorio con el número '{numeroLimpio}' en esta sede." });
        }
    }

    /// <summary>Elimina un consultorio. No se puede si tiene citas (use Desactivar).</summary>
    [Authorize(Roles = Roles.Administrador)]
    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Eliminar(int id)
    {
        await using var con = await db.OpenAsync();

        if (await con.ExecuteScalarAsync<int>("SELECT COUNT(*) FROM dbo.Consultorio WHERE idConsultorio = @id", new { id }) == 0)
            return NotFound(new { error = "El consultorio no existe." });

        if (await con.ExecuteScalarAsync<int>("SELECT COUNT(*) FROM dbo.Cita WHERE idConsultorio = @id", new { id }) > 0)
            return BadRequest(new { error = "No se puede eliminar: el consultorio tiene citas registradas. Use Desactivar." });

        try
        {
            await con.ExecuteAsync("DELETE FROM dbo.Consultorio WHERE idConsultorio = @id", new { id });
            return Ok(new { mensaje = "Consultorio eliminado correctamente" });
        }
        catch (SqlException ex) when (ex.Number == 547)
        {
            return BadRequest(new { error = Borrado.ErrorRelacionados });
        }
    }
}
