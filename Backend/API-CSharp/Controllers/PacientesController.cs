using System.Data;
using Dapper;
using MediCentralAPI.Data;
using MediCentralAPI.Models;
using MediCentralAPI.Servicios;
using MediCentralAPI.Seguridad;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;

namespace MediCentralAPI.Controllers;

[ApiController]
[Route("api/pacientes")]
public class PacientesController(Db db, ExpedienteServicio expedientes) : ControllerBase
{
    /// <summary>Lista pacientes (vista v_pacientes_expediente) con búsqueda y paginación.</summary>
    [HttpGet]
    public async Task<IActionResult> Listar([FromQuery] string? buscar, [FromQuery] int pagina = 1, [FromQuery] int tamano = 20)
    {
        pagina = Math.Max(pagina, 1);
        tamano = Math.Clamp(tamano, 1, 100);

        const string sql = @"
            SELECT *
            FROM dbo.v_pacientes_expediente
            WHERE @buscar IS NULL
               OR nombreCompleto       LIKE '%' + @buscar + '%'
               OR numeroIdentificacion LIKE '%' + @buscar + '%'
               OR numeroExpediente     LIKE '%' + @buscar + '%'
            ORDER BY idPaciente
            OFFSET @salto ROWS FETCH NEXT @tamano ROWS ONLY";

        await using var con = await db.OpenAsync();
        var filas = await con.QueryAsync(sql, new { buscar, salto = (pagina - 1) * tamano, tamano });
        return Ok(filas);
    }

    [HttpGet("{id:int}")]
    public async Task<IActionResult> Obtener(int id)
    {
        await using var con = await db.OpenAsync();
        var fila = await con.QueryFirstOrDefaultAsync(
            "SELECT * FROM dbo.v_pacientes_expediente WHERE idPaciente = @id", new { id });
        return fila is null ? NotFound(new { error = "El paciente no existe." }) : Ok(fila);
    }

    /// <summary>Expediente completo del paciente en JSON (datos, alergias, antecedentes, consultas, signos vitales,
    /// diagnósticos, recetas, tratamientos y exámenes). Lo usa la pantalla del expediente.</summary>
    [HttpGet("{id:int}/expediente")]
    public async Task<IActionResult> Expediente(int id)
    {
        var e = await expedientes.ObtenerAsync(id);
        return e is null ? NotFound(new { error = "El paciente no existe o está inactivo." }) : Ok(e);
    }

    /// <summary>Descarga el expediente del paciente en PDF. Lo puede pedir cualquier rol con sesión abierta.</summary>
    [HttpGet("{id:int}/expediente/pdf")]
    public async Task<IActionResult> DescargarExpedientePdf(int id)
    {
        var e = await expedientes.ObtenerAsync(id);
        if (e is null) return NotFound(new { error = "El paciente no existe o está inactivo." });

        var quien = $"{User.FindFirst("nombre")?.Value} ({User.FindFirst("role")?.Value})";
        var bytes = ExpedientePdf.Generar(e, quien);
        return File(bytes, "application/pdf", $"Expediente_{e.Paciente.NumeroExpediente}.pdf");
    }

    /// <summary>Registra un paciente llamando a dbo.SP_REGISTRAR_PACIENTE.</summary>
    [Authorize(Roles = Roles.Administrador)]
    [HttpPost]
    public async Task<IActionResult> Crear([FromBody] PacienteCrear dto)
    {
        var p = new DynamicParameters();
        p.Add("@pcNombres", dto.Nombres);
        p.Add("@pcApellidos", dto.Apellidos);
        p.Add("@pcNumeroIdentificacion", dto.NumeroIdentificacion);
        p.Add("@pfFechaNacimiento", dto.FechaNacimiento.Date, DbType.Date);
        p.Add("@pcSexo", dto.Sexo);
        p.Add("@pnIdTipoIdentificacion", dto.IdTipoIdentificacion);
        p.Add("@pnIdEstadoCivil", dto.IdEstadoCivil);
        p.Add("@pcTelefono", dto.Telefono);
        p.Add("@pcCorreo", dto.Correo);
        p.Add("@pnIdMunicipio", dto.IdMunicipio);
        p.Add("@pcDireccionExacta", dto.DireccionExacta);
        p.Add("@pcObservaciones", dto.Observaciones);
        p.Add("@pnIdPaciente", dbType: DbType.Int32, direction: ParameterDirection.Output);
        p.Add("@pcNumeroExpediente", dbType: DbType.String, size: 30, direction: ParameterDirection.Output);
        p.AgregarMensaje();

        await using var con = await db.OpenAsync();
        await con.ExecuteAsync("dbo.SP_REGISTRAR_PACIENTE", p, commandType: CommandType.StoredProcedure);

        var (tipo, mensaje) = p.LeerMensaje();
        if (tipo != 0) return BadRequest(new { error = mensaje });

        var id = p.Get<int>("@pnIdPaciente");
        var expediente = p.Get<string>("@pcNumeroExpediente");
        return CreatedAtAction(nameof(Obtener), new { id }, new { idPaciente = id, numeroExpediente = expediente, mensaje });
    }

    /// <summary>Datos del paciente tal como se editan (ids de catálogos, teléfono, correo y dirección principales).</summary>
    [HttpGet("{id:int}/datos")]
    public async Task<IActionResult> DatosParaEditar(int id)
    {
        const string sql = @"
            SELECT pa.idPaciente, pa.numeroExpediente, pe.nombres, pe.apellidos,
                   pe.idTipoIdentificacion, pe.numeroIdentificacion, pe.fechaNacimiento, pe.sexo, pe.idEstadoCivil,
                   t.numeroTelefono AS telefono, c.correo, d.idMunicipio, d.direccionExacta,
                   pa.observaciones, pa.activo
            FROM dbo.Paciente pa
            JOIN dbo.Persona pe ON pe.idPersona = pa.idPersona
            LEFT JOIN dbo.TelefonoPersona  t ON t.idPersona = pe.idPersona AND t.principal = '1'
            LEFT JOIN dbo.CorreoPersona    c ON c.idPersona = pe.idPersona AND c.principal = '1'
            LEFT JOIN dbo.DireccionPersona d ON d.idPersona = pe.idPersona AND d.principal = '1'
            WHERE pa.idPaciente = @id";

        await using var con = await db.OpenAsync();
        var fila = await con.QueryFirstOrDefaultAsync(sql, new { id });
        return fila is null ? NotFound(new { error = "El paciente no existe." }) : Ok(fila);
    }

    /// <summary>Actualiza un paciente (también activar o desactivar) con dbo.SP_ACTUALIZAR_PACIENTE.
    /// Teléfono, correo, municipio y dirección en null no se cambian.</summary>
    [Authorize(Roles = Roles.Administrador)]
    [HttpPut("{id:int}")]
    public async Task<IActionResult> Actualizar(int id, [FromBody] PacienteActualizar dto)
    {
        var p = new DynamicParameters();
        p.Add("@pnIdPaciente", id);
        p.Add("@pcNombres", dto.Nombres);
        p.Add("@pcApellidos", dto.Apellidos);
        p.Add("@pcNumeroIdentificacion", dto.NumeroIdentificacion);
        p.Add("@pfFechaNacimiento", dto.FechaNacimiento.Date, DbType.Date);
        p.Add("@pcSexo", dto.Sexo);
        p.Add("@pnIdTipoIdentificacion", dto.IdTipoIdentificacion);
        p.Add("@pnIdEstadoCivil", dto.IdEstadoCivil);
        p.Add("@pcTelefono", dto.Telefono);
        p.Add("@pcCorreo", dto.Correo);
        p.Add("@pnIdMunicipio", dto.IdMunicipio);
        p.Add("@pcDireccionExacta", dto.DireccionExacta);
        p.Add("@pcObservaciones", dto.Observaciones);
        p.Add("@pcActivo", Sp.Flag(dto.Activo));

        var (tipo, mensaje) = await db.EjecutarAsync("dbo.SP_ACTUALIZAR_PACIENTE", p);
        return tipo != 0 ? BadRequest(new { error = mensaje }) : Ok(new { mensaje });
    }

    /// <summary>Elimina un paciente. No se puede si tiene citas o consultas (use Desactivar para conservar el historial).
    /// Borra también sus alergias, antecedentes y resúmenes, y su Persona si ya no tiene otro rol ni usuario.</summary>
    [Authorize(Roles = Roles.Administrador)]
    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Eliminar(int id)
    {
        await using var con = await db.OpenAsync();

        var idPersona = await con.ExecuteScalarAsync<int?>("SELECT idPersona FROM dbo.Paciente WHERE idPaciente = @id", new { id });
        if (idPersona is null) return NotFound(new { error = "El paciente no existe." });

        if (await con.ExecuteScalarAsync<int>("SELECT COUNT(*) FROM dbo.Cita WHERE idPaciente = @id", new { id }) > 0)
            return BadRequest(new { error = "No se puede eliminar: el paciente tiene citas o consultas registradas. Use Desactivar paciente para conservar su historial." });

        try
        {
            using var tx = con.BeginTransaction();
            await con.ExecuteAsync("DELETE FROM dbo.PacienteAlergia   WHERE idPaciente = @id", new { id }, tx);
            await con.ExecuteAsync("DELETE FROM dbo.AntecedenteMedico WHERE idPaciente = @id", new { id }, tx);
            await con.ExecuteAsync("DELETE FROM dbo.ResumenIA         WHERE idPaciente = @id", new { id }, tx);
            await con.ExecuteAsync("DELETE FROM dbo.Paciente          WHERE idPaciente = @id", new { id }, tx);
            await con.BorrarPersonaSiHuerfanaAsync(tx, idPersona.Value);
            tx.Commit();
            return Ok(new { mensaje = "Paciente eliminado correctamente" });
        }
        catch (SqlException ex) when (ex.Number == 547)
        {
            return BadRequest(new { error = Borrado.ErrorRelacionados });
        }
    }
}
