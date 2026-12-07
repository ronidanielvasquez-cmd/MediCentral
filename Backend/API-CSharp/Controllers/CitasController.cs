using System.Data;
using Dapper;
using MediCentralAPI.Data;
using MediCentralAPI.Models;
using MediCentralAPI.Seguridad;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;

namespace MediCentralAPI.Controllers;

[ApiController]
[Route("api/citas")]
public class CitasController(Db db) : ControllerBase
{
    private const string SelectCitas = @"
        SELECT c.idCita, c.fechaHora,
               pa.idPaciente, pa.numeroExpediente,
               pp.nombres + N' ' + pp.apellidos AS paciente,
               d.idDoctor,
               dp.nombres + N' ' + dp.apellidos AS doctor,
               co.idConsultorio, co.numeroConsultorio, s.nombre AS sede,
               ec.idEstadoCita, ec.nombreEstado AS estado,
               tc.idTipoCita, tc.nombreTipo AS tipo
        FROM dbo.Cita c
        JOIN dbo.Paciente pa    ON pa.idPaciente = c.idPaciente
        JOIN dbo.Persona  pp    ON pp.idPersona  = pa.idPersona
        JOIN dbo.Doctor   d     ON d.idDoctor    = c.idDoctor
        JOIN dbo.Persona  dp    ON dp.idPersona  = d.idPersona
        JOIN dbo.Consultorio co ON co.idConsultorio = c.idConsultorio
        JOIN dbo.Sede     s     ON s.idSede = co.idSede
        JOIN dbo.EstadoCita ec  ON ec.idEstadoCita = c.idEstadoCita
        JOIN dbo.TipoCita tc    ON tc.idTipoCita = c.idTipoCita";

    /// <summary>Agenda de citas, filtrable por fecha, doctor, paciente y estado.</summary>
    [HttpGet]
    public async Task<IActionResult> Listar([FromQuery] DateTime? fecha, [FromQuery] int? idDoctor,
        [FromQuery] int? idPaciente, [FromQuery] int? idEstadoCita)
    {
        var sql = SelectCitas + @"
            WHERE (@fecha IS NULL OR CAST(c.fechaHora AS DATE) = @fecha)
              AND (@idDoctor IS NULL OR c.idDoctor = @idDoctor)
              AND (@idPaciente IS NULL OR c.idPaciente = @idPaciente)
              AND (@idEstadoCita IS NULL OR c.idEstadoCita = @idEstadoCita)
            ORDER BY c.fechaHora";

        await using var con = await db.OpenAsync();
        var filas = await con.QueryAsync(sql, new
        {
            fecha = fecha?.Date,
            idDoctor,
            idPaciente,
            idEstadoCita
        });
        return Ok(filas);
    }

    [HttpGet("{id:int}")]
    public async Task<IActionResult> Obtener(int id)
    {
        await using var con = await db.OpenAsync();
        var fila = await con.QueryFirstOrDefaultAsync(SelectCitas + " WHERE c.idCita = @id", new { id });
        return fila is null ? NotFound(new { error = "La cita no existe." }) : Ok(fila);
    }

    /// <summary>Agenda una cita con dbo.SP_AGENDAR_CITA.</summary>
    [Authorize(Roles = Roles.AdminDoctorEnfermero)]
    [HttpPost]
    public async Task<IActionResult> Agendar([FromBody] CitaCrear dto)
    {
        var p = new DynamicParameters();
        p.Add("@pnIdPaciente", dto.IdPaciente);
        p.Add("@pnIdDoctor", dto.IdDoctor);
        p.Add("@pnIdConsultorio", dto.IdConsultorio);
        p.Add("@pnIdTipoCita", dto.IdTipoCita);
        p.Add("@pfFechaHora", dto.FechaHora, DbType.DateTime);
        p.Add("@pnIdCita", dbType: DbType.Int32, direction: ParameterDirection.Output);
        p.AgregarMensaje();

        await using var con = await db.OpenAsync();
        await con.ExecuteAsync("dbo.SP_AGENDAR_CITA", p, commandType: CommandType.StoredProcedure);

        var (tipo, mensaje) = p.LeerMensaje();
        if (tipo != 0) return BadRequest(new { error = mensaje });

        var id = p.Get<int>("@pnIdCita");
        return CreatedAtAction(nameof(Obtener), new { id }, new { idCita = id, mensaje });
    }

    /// <summary>Cambia el estado de una cita con dbo.SP_CAMBIAR_ESTADO_CITA.</summary>
    [Authorize(Roles = Roles.AdminDoctor)]
    [HttpPut("{id:int}/estado")]
    public async Task<IActionResult> CambiarEstado(int id, [FromBody] CitaCambiarEstado dto)
    {
        var p = new DynamicParameters();
        p.Add("@pnIdCita", id);
        p.Add("@pnIdEstadoCita", dto.IdEstadoCita);
        p.AgregarMensaje();

        await using var con = await db.OpenAsync();
        await con.ExecuteAsync("dbo.SP_CAMBIAR_ESTADO_CITA", p, commandType: CommandType.StoredProcedure);

        var (tipo, mensaje) = p.LeerMensaje();
        return tipo != 0 ? BadRequest(new { error = mensaje }) : Ok(new { mensaje });
    }

    /// <summary>Reprograma una cita (nueva fecha y, si se quiere, otro doctor o consultorio) con dbo.SP_REPROGRAMAR_CITA.</summary>
    [Authorize(Roles = Roles.AdminDoctor)]
    [HttpPut("{id:int}")]
    public async Task<IActionResult> Reprogramar(int id, [FromBody] CitaReprogramar dto)
    {
        var p = new DynamicParameters();
        p.Add("@pnIdCita", id);
        p.Add("@pfFechaHora", dto.FechaHora, DbType.DateTime);
        p.Add("@pnIdDoctor", dto.IdDoctor);
        p.Add("@pnIdConsultorio", dto.IdConsultorio);

        var (tipo, mensaje) = await db.EjecutarAsync("dbo.SP_REPROGRAMAR_CITA", p);
        return tipo != 0 ? BadRequest(new { error = mensaje }) : Ok(new { mensaje });
    }

    /// <summary>Elimina una cita. No se puede si ya tiene consulta médica (use Cancelar).</summary>
    [Authorize(Roles = Roles.Administrador)]
    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Eliminar(int id)
    {
        await using var con = await db.OpenAsync();

        if (await con.ExecuteScalarAsync<int>("SELECT COUNT(*) FROM dbo.Cita WHERE idCita = @id", new { id }) == 0)
            return NotFound(new { error = "La cita no existe." });

        if (await con.ExecuteScalarAsync<int>("SELECT COUNT(*) FROM dbo.ConsultaMedica WHERE idCita = @id", new { id }) > 0)
            return BadRequest(new { error = "No se puede eliminar: la cita ya tiene una consulta médica. Use Cancelar cita." });

        try
        {
            using var tx = con.BeginTransaction();
            await con.ExecuteAsync("DELETE FROM dbo.RecordatorioCita WHERE idCita = @id", new { id }, tx);
            await con.ExecuteAsync("DELETE FROM dbo.Cita WHERE idCita = @id", new { id }, tx);
            tx.Commit();
            return Ok(new { mensaje = "Cita eliminada correctamente" });
        }
        catch (SqlException ex) when (ex.Number == 547)
        {
            return BadRequest(new { error = Borrado.ErrorRelacionados });
        }
    }
}
