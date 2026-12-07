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
[Route("api/personal-medico")]
public class PersonalMedicoController(Db db) : ControllerBase
{
    /// <summary>Doctores y enfermeros (vista v_personal_medico). Filtro opcional: tipo=Doctor|Enfermero.</summary>
    [HttpGet]
    public async Task<IActionResult> Listar([FromQuery] string? tipo)
    {
        await using var con = await db.OpenAsync();
        var filas = await con.QueryAsync(
            "SELECT * FROM dbo.v_personal_medico WHERE @tipo IS NULL OR tipoPersonal = @tipo ORDER BY nombreCompleto",
            new { tipo });
        return Ok(filas);
    }

    /// <summary>Doctores con sus especialidades (vista v_doctores_especialidades).</summary>
    [HttpGet("doctores-especialidades")]
    public async Task<IActionResult> DoctoresEspecialidades([FromQuery] int? idEspecialidad)
    {
        await using var con = await db.OpenAsync();
        var filas = await con.QueryAsync(
            "SELECT * FROM dbo.v_doctores_especialidades WHERE @idEspecialidad IS NULL OR idEspecialidad = @idEspecialidad ORDER BY nombreDoctor",
            new { idEspecialidad });
        return Ok(filas);
    }

    /// <summary>¿Está libre el doctor a esa hora? Usa la función dbo.FN_DOCTOR_DISPONIBLE.</summary>
    [HttpGet("doctores/{idDoctor:int}/disponibilidad")]
    public async Task<IActionResult> Disponibilidad(int idDoctor, [FromQuery] DateTime fechaHora)
    {
        await using var con = await db.OpenAsync();
        var disponible = await con.ExecuteScalarAsync<bool>(
            "SELECT dbo.FN_DOCTOR_DISPONIBLE(@idDoctor, @fechaHora)", new { idDoctor, fechaHora });
        return Ok(new { idDoctor, fechaHora, disponible });
    }

    /// <summary>Registra un doctor o enfermero con dbo.SP_REGISTRAR_PERSONAL_MEDICO.</summary>
    [Authorize(Roles = Roles.Administrador)]
    [HttpPost]
    public async Task<IActionResult> Crear([FromBody] PersonalMedicoCrear dto)
    {
        var p = new DynamicParameters();
        p.Add("@pcTipo", dto.Tipo);
        p.Add("@pcNombres", dto.Nombres);
        p.Add("@pcApellidos", dto.Apellidos);
        p.Add("@pcNumeroIdentificacion", dto.NumeroIdentificacion);
        p.Add("@pfFechaNacimiento", dto.FechaNacimiento.Date, DbType.Date);
        p.Add("@pcSexo", dto.Sexo);
        p.Add("@pnIdTipoIdentificacion", dto.IdTipoIdentificacion);
        p.Add("@pnIdEstadoCivil", dto.IdEstadoCivil);
        p.Add("@pcNumeroRegistro", dto.NumeroRegistro);
        p.Add("@pcIdEspecialidades", dto.IdEspecialidades is { Count: > 0 } ? string.Join(",", dto.IdEspecialidades) : null);
        p.Add("@pnIdProfesional", dbType: DbType.Int32, direction: ParameterDirection.Output);
        p.AgregarMensaje();

        await using var con = await db.OpenAsync();
        await con.ExecuteAsync("dbo.SP_REGISTRAR_PERSONAL_MEDICO", p, commandType: CommandType.StoredProcedure);

        var (tipo, mensaje) = p.LeerMensaje();
        if (tipo != 0) return BadRequest(new { error = mensaje });

        return StatusCode(StatusCodes.Status201Created,
            new { tipo = dto.Tipo, idProfesional = p.Get<int>("@pnIdProfesional"), mensaje });
    }

    // "doctores" o "enfermeros" en la ruta  ->  "Doctor" o "Enfermero" para el procedimiento.
    private static string TipoDesdeRuta(string ruta) => ruta == "doctores" ? "Doctor" : "Enfermero";

    /// <summary>Horario semanal de atención de un doctor (1 = lunes ... 7 = domingo). Por defecto solo los activos.</summary>
    [HttpGet("doctores/{idDoctor:int}/horarios")]
    public async Task<IActionResult> Horarios(int idDoctor, [FromQuery] bool incluirInactivos = false)
    {
        await using var con = await db.OpenAsync();
        var filas = await con.QueryAsync(
            @"SELECT idHorario, diaSemana, horaInicio, horaFin, activo FROM dbo.HorarioDoctor
              WHERE idDoctor = @idDoctor AND (@todos = 1 OR activo = '1') ORDER BY diaSemana, horaInicio",
            new { idDoctor, todos = incluirInactivos ? 1 : 0 });
        return Ok(filas);
    }

    private static bool LeerHoras(HorarioDoctorGuardar dto, out TimeSpan inicio, out TimeSpan fin, out string error)
    {
        inicio = fin = default;
        error = "";
        if (!TimeSpan.TryParse(dto.HoraInicio, out inicio) || !TimeSpan.TryParse(dto.HoraFin, out fin)
            || inicio < TimeSpan.Zero || fin < TimeSpan.Zero || inicio >= TimeSpan.FromHours(24) || fin >= TimeSpan.FromHours(24))
        { error = "Las horas deben tener formato HH:mm, por ejemplo 08:00."; return false; }
        if (inicio >= fin) { error = "La hora de inicio debe ser menor que la hora de fin."; return false; }
        return true;
    }

    /// <summary>Agrega un bloque de horario a un doctor (solo Administrador).</summary>
    [Authorize(Roles = Roles.Administrador)]
    [HttpPost("doctores/{idDoctor:int}/horarios")]
    public async Task<IActionResult> CrearHorario(int idDoctor, [FromBody] HorarioDoctorGuardar dto)
    {
        if (!LeerHoras(dto, out var inicio, out var fin, out var error)) return BadRequest(new { error });

        await using var con = await db.OpenAsync();

        if (await con.ExecuteScalarAsync<int>(
                "SELECT COUNT(*) FROM dbo.Doctor WHERE idDoctor = @idDoctor AND activo = '1'", new { idDoctor }) == 0)
            return BadRequest(new { error = "El doctor no existe o está inactivo." });

        if (await con.ExecuteScalarAsync<int>(@"
                SELECT COUNT(*) FROM dbo.HorarioDoctor
                WHERE idDoctor = @idDoctor AND activo = '1' AND diaSemana = @dia AND horaInicio < @fin AND horaFin > @inicio",
                new { idDoctor, dia = dto.DiaSemana, inicio, fin }) > 0)
            return BadRequest(new { error = "El bloque se traslapa con otro horario del mismo día." });

        var id = await con.ExecuteScalarAsync<int>(@"
            INSERT INTO dbo.HorarioDoctor (idDoctor, diaSemana, horaInicio, horaFin, activo)
            OUTPUT INSERTED.idHorario
            VALUES (@idDoctor, @dia, @inicio, @fin, '1')",
            new { idDoctor, dia = dto.DiaSemana, inicio, fin });

        return StatusCode(StatusCodes.Status201Created, new { idHorario = id, mensaje = "Horario registrado correctamente" });
    }

    /// <summary>Cambia un bloque de horario (día, horas) o lo activa o desactiva. No se elimina nada.
    /// Ojo: un doctor sin ningún horario activo acepta citas a cualquier hora.</summary>
    [Authorize(Roles = Roles.Administrador)]
    [HttpPut("horarios/{idHorario:int}")]
    public async Task<IActionResult> ActualizarHorario(int idHorario, [FromBody] HorarioDoctorActualizar dto)
    {
        if (!LeerHoras(dto, out var inicio, out var fin, out var error)) return BadRequest(new { error });

        await using var con = await db.OpenAsync();

        var idDoctor = await con.ExecuteScalarAsync<int?>(
            "SELECT idDoctor FROM dbo.HorarioDoctor WHERE idHorario = @idHorario", new { idHorario });
        if (idDoctor is null) return NotFound(new { error = "El horario no existe." });

        if (dto.Activo && await con.ExecuteScalarAsync<int>(@"
                SELECT COUNT(*) FROM dbo.HorarioDoctor
                WHERE idDoctor = @idDoctor AND activo = '1' AND diaSemana = @dia AND idHorario <> @idHorario
                  AND horaInicio < @fin AND horaFin > @inicio",
                new { idDoctor, dia = dto.DiaSemana, idHorario, inicio, fin }) > 0)
            return BadRequest(new { error = "El bloque se traslapa con otro horario del mismo día." });

        await con.ExecuteAsync(@"
            UPDATE dbo.HorarioDoctor SET diaSemana = @dia, horaInicio = @inicio, horaFin = @fin, activo = @activo
            WHERE idHorario = @idHorario",
            new { idHorario, dia = dto.DiaSemana, inicio, fin, activo = Sp.Flag(dto.Activo) });

        return Ok(new { mensaje = "Horario actualizado correctamente" });
    }

    /// <summary>Datos del profesional tal como se editan. La ruta es /doctores/{id} o /enfermeros/{id}.</summary>
    [HttpGet("{ruta:regex(^(doctores|enfermeros)$)}/{id:int}")]
    public async Task<IActionResult> Obtener(string ruta, int id)
    {
        var esDoctor = ruta == "doctores";
        var sql = $@"
            SELECT x.{(esDoctor ? "idDoctor" : "idEnfermero")} AS idProfesional,
                   pe.nombres, pe.apellidos, pe.idTipoIdentificacion, pe.numeroIdentificacion,
                   pe.fechaNacimiento, pe.sexo, pe.idEstadoCivil,
                   x.{(esDoctor ? "numeroColegiacion" : "numeroLicencia")} AS numeroRegistro, x.activo
            FROM dbo.{(esDoctor ? "Doctor" : "Enfermero")} x
            JOIN dbo.Persona pe ON pe.idPersona = x.idPersona
            WHERE x.{(esDoctor ? "idDoctor" : "idEnfermero")} = @id";

        await using var con = await db.OpenAsync();
        var fila = await con.QueryFirstOrDefaultAsync(sql, new { id });
        if (fila is null) return NotFound(new { error = "El profesional no existe." });

        if (!esDoctor) return Ok(new { tipo = "Enfermero", datos = fila });

        var especialidades = await con.QueryAsync<int>(
            "SELECT idEspecialidad FROM dbo.DoctorEspecialidad WHERE idDoctor = @id ORDER BY idEspecialidad", new { id });
        return Ok(new { tipo = "Doctor", datos = fila, idEspecialidades = especialidades });
    }

    /// <summary>Actualiza un doctor o enfermero (también activar o desactivar) con dbo.SP_ACTUALIZAR_PERSONAL_MEDICO.
    /// La ruta es /doctores/{id} o /enfermeros/{id}.</summary>
    [Authorize(Roles = Roles.Administrador)]
    [HttpPut("{ruta:regex(^(doctores|enfermeros)$)}/{id:int}")]
    public async Task<IActionResult> Actualizar(string ruta, int id, [FromBody] PersonalMedicoActualizar dto)
    {
        var p = new DynamicParameters();
        p.Add("@pcTipo", TipoDesdeRuta(ruta));
        p.Add("@pnIdProfesional", id);
        p.Add("@pcNombres", dto.Nombres);
        p.Add("@pcApellidos", dto.Apellidos);
        p.Add("@pcNumeroIdentificacion", dto.NumeroIdentificacion);
        p.Add("@pfFechaNacimiento", dto.FechaNacimiento.Date, DbType.Date);
        p.Add("@pcSexo", dto.Sexo);
        p.Add("@pnIdTipoIdentificacion", dto.IdTipoIdentificacion);
        p.Add("@pnIdEstadoCivil", dto.IdEstadoCivil);
        p.Add("@pcNumeroRegistro", dto.NumeroRegistro);
        p.Add("@pcIdEspecialidades", dto.IdEspecialidades is null ? null : string.Join(",", dto.IdEspecialidades));
        p.Add("@pcActivo", Sp.Flag(dto.Activo));

        var (tipo, mensaje) = await db.EjecutarAsync("dbo.SP_ACTUALIZAR_PERSONAL_MEDICO", p);
        return tipo != 0 ? BadRequest(new { error = mensaje }) : Ok(new { mensaje });
    }

    /// <summary>Elimina un doctor o enfermero. La ruta es /doctores/{id} o /enfermeros/{id}.
    /// Un doctor con citas o consultas no se puede eliminar (use Desactivar). Borra también sus especialidades
    /// asignadas y horarios, y su Persona si ya no tiene otro rol ni usuario.</summary>
    [Authorize(Roles = Roles.Administrador)]
    [HttpDelete("{ruta:regex(^(doctores|enfermeros)$)}/{id:int}")]
    public async Task<IActionResult> Eliminar(string ruta, int id)
    {
        var esDoctor = ruta == "doctores";
        await using var con = await db.OpenAsync();

        var idPersona = await con.ExecuteScalarAsync<int?>(esDoctor
            ? "SELECT idPersona FROM dbo.Doctor WHERE idDoctor = @id"
            : "SELECT idPersona FROM dbo.Enfermero WHERE idEnfermero = @id", new { id });
        if (idPersona is null) return NotFound(new { error = esDoctor ? "El doctor no existe." : "El enfermero no existe." });

        if (esDoctor && await con.ExecuteScalarAsync<int>(@"
                SELECT (SELECT COUNT(*) FROM dbo.Cita WHERE idDoctor = @id)
                     + (SELECT COUNT(*) FROM dbo.ConsultaMedica WHERE idDoctor = @id)", new { id }) > 0)
            return BadRequest(new { error = "No se puede eliminar: el doctor tiene citas o consultas registradas. Use Desactivar para conservar el historial." });

        try
        {
            using var tx = con.BeginTransaction();
            if (esDoctor)
            {
                await con.ExecuteAsync("DELETE FROM dbo.DoctorEspecialidad WHERE idDoctor = @id", new { id }, tx);
                await con.ExecuteAsync("DELETE FROM dbo.HorarioDoctor      WHERE idDoctor = @id", new { id }, tx);
                await con.ExecuteAsync("DELETE FROM dbo.Doctor             WHERE idDoctor = @id", new { id }, tx);
            }
            else
            {
                await con.ExecuteAsync("DELETE FROM dbo.Enfermero WHERE idEnfermero = @id", new { id }, tx);
            }
            await con.BorrarPersonaSiHuerfanaAsync(tx, idPersona.Value);
            tx.Commit();
            return Ok(new { mensaje = esDoctor ? "Doctor eliminado correctamente" : "Enfermero eliminado correctamente" });
        }
        catch (SqlException ex) when (ex.Number == 547)
        {
            return BadRequest(new { error = Borrado.ErrorRelacionados });
        }
    }
}
