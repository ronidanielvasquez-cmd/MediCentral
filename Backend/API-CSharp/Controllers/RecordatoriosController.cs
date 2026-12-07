using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using System.Data;

namespace MediCentral.Api.Controllers; // AJUSTE: use el namespace de sus otros controladores

[ApiController]
[Route("api/recordatorios")]
[Authorize(Roles = "Administrador,Doctor,Enfermero")]
public class RecordatoriosController : ControllerBase
{
    private readonly string _cs;

    public RecordatoriosController(IConfiguration config)
        => _cs = config.GetConnectionString("DefaultConnection")
                 // Si su cadena tiene otro nombre, se usa la primera de la sección ConnectionStrings
                 ?? config.GetSection("ConnectionStrings").GetChildren().FirstOrDefault(c => !string.IsNullOrWhiteSpace(c.Value))?.Value
                 ?? throw new InvalidOperationException("No hay ninguna cadena en ConnectionStrings de appsettings.json.");

    // GET /api/recordatorios?estado=Pendiente
    [HttpGet]
    public async Task<IActionResult> Listar([FromQuery] string? estado)
    {
        const string sql = @"
            SELECT r.idRecordatorio, r.idCita, r.canal, r.fechaProgramada, r.fechaEnvio,
                   r.estadoEnvio, r.detalleError, c.fechaHora AS fechaHoraCita,
                   pp.nombres + ' ' + pp.apellidos AS paciente,
                   pd.nombres + ' ' + pd.apellidos AS doctor
            FROM RecordatorioCita r
            INNER JOIN Cita c ON c.idCita = r.idCita
            INNER JOIN Paciente pa ON pa.idPaciente = c.idPaciente
            INNER JOIN Persona pp ON pp.idPersona = pa.idPersona
            INNER JOIN Doctor d ON d.idDoctor = c.idDoctor
            INNER JOIN Persona pd ON pd.idPersona = d.idPersona
            WHERE (@estado IS NULL OR r.estadoEnvio = @estado)
            ORDER BY c.fechaHora DESC, r.idRecordatorio DESC;";

        await using var cn = new SqlConnection(_cs);
        await cn.OpenAsync();
        await using var cmd = new SqlCommand(sql, cn);
        cmd.Parameters.AddWithValue("@estado", string.IsNullOrWhiteSpace(estado) ? DBNull.Value : estado);

        var filas = new List<object>();
        await using var rd = await cmd.ExecuteReaderAsync();
        while (await rd.ReadAsync())
        {
            filas.Add(new
            {
                idRecordatorio = rd.GetInt32(rd.GetOrdinal("idRecordatorio")),
                idCita = rd.GetInt32(rd.GetOrdinal("idCita")),
                canal = rd.GetString(rd.GetOrdinal("canal")),
                fechaProgramada = rd.GetDateTime(rd.GetOrdinal("fechaProgramada")),
                fechaEnvio = rd.IsDBNull(rd.GetOrdinal("fechaEnvio")) ? (DateTime?)null : rd.GetDateTime(rd.GetOrdinal("fechaEnvio")),
                estadoEnvio = rd.GetString(rd.GetOrdinal("estadoEnvio")),
                detalleError = rd.IsDBNull(rd.GetOrdinal("detalleError")) ? null : rd.GetString(rd.GetOrdinal("detalleError")),
                fechaHoraCita = rd.GetDateTime(rd.GetOrdinal("fechaHoraCita")),
                paciente = rd.GetString(rd.GetOrdinal("paciente")),
                doctor = rd.GetString(rd.GetOrdinal("doctor"))
            });
        }
        return Ok(filas);
    }

    // POST /api/recordatorios/generar  -> SP_GENERAR_RECORDATORIOS
    [HttpPost("generar")]
    [Authorize(Roles = "Administrador,Doctor")]
    public async Task<IActionResult> Generar()
    {
        await using var cn = new SqlConnection(_cs);
        await cn.OpenAsync();
        await using var cmd = new SqlCommand("dbo.SP_GENERAR_RECORDATORIOS", cn) { CommandType = CommandType.StoredProcedure };
        await using var rd = await cmd.ExecuteReaderAsync();
        if (await rd.ReadAsync())
            return Ok(new { generados = rd.GetInt32(0), mensaje = rd.GetString(1) });
        return Ok(new { generados = 0, mensaje = "Sin cambios." });
    }

    // PATCH /api/recordatorios/{id}/enviar  -> envío simulado
    [HttpPatch("{id:int}/enviar")]
    [Authorize(Roles = "Administrador,Doctor,Enfermero")]
    public async Task<IActionResult> Enviar(int id)
    {
        await using var cn = new SqlConnection(_cs);
        await cn.OpenAsync();
        await using var cmd = new SqlCommand(@"
            UPDATE RecordatorioCita
            SET estadoEnvio = 'Enviado', fechaEnvio = GETDATE(), detalleError = NULL
            WHERE idRecordatorio = @id;", cn);
        cmd.Parameters.AddWithValue("@id", id);
        var filas = await cmd.ExecuteNonQueryAsync();
        return filas == 0 ? NotFound(new { error = "No se encontró el recordatorio." })
                          : Ok(new { mensaje = "Recordatorio marcado como enviado." });
    }
}
