using Dapper;
using MediCentralAPI.Data;
using Microsoft.AspNetCore.Mvc;

namespace MediCentralAPI.Controllers;

/// <summary>Catálogos y datos de referencia para llenar combos en React y Flutter.</summary>
[ApiController]
[Route("api/catalogos")]
public class CatalogosController(Db db) : ControllerBase
{
    private async Task<IActionResult> Consultar(string sql, object? parametros = null)
    {
        await using var con = await db.OpenAsync();
        return Ok(await con.QueryAsync(sql, parametros));
    }

    [HttpGet("roles")]
    public Task<IActionResult> RolesActivos() =>
        Consultar("SELECT idRol, nombreRol, descripcion FROM dbo.Rol WHERE activo = '1' ORDER BY idRol");

    [HttpGet("tipos-identificacion")]
    public Task<IActionResult> TiposIdentificacion() =>
        Consultar("SELECT idTipoIdentificacion, nombre FROM dbo.TipoIdentificacion WHERE activo = '1' ORDER BY nombre");

    [HttpGet("estados-civiles")]
    public Task<IActionResult> EstadosCiviles() =>
        Consultar("SELECT idEstadoCivil, nombre FROM dbo.EstadoCivil WHERE activo = '1' ORDER BY nombre");

    [HttpGet("estados-cita")]
    public Task<IActionResult> EstadosCita() =>
        Consultar("SELECT idEstadoCita, nombreEstado FROM dbo.EstadoCita WHERE activo = '1' ORDER BY idEstadoCita");

    [HttpGet("tipos-cita")]
    public Task<IActionResult> TiposCita() =>
        Consultar("SELECT idTipoCita, nombreTipo FROM dbo.TipoCita WHERE activo = '1' ORDER BY idTipoCita");

    [HttpGet("especialidades")]
    public Task<IActionResult> Especialidades() =>
        Consultar("SELECT idEspecialidad, nombreEspecialidad, descripcion FROM dbo.EspecialidadMedica WHERE activo = '1' ORDER BY nombreEspecialidad");

    [HttpGet("municipios")]
    public Task<IActionResult> Municipios([FromQuery] int? idDepartamento) =>
        Consultar(@"SELECT m.idMunicipio, m.nombre, d.idDepartamento, d.nombre AS departamento
                    FROM dbo.Municipio m JOIN dbo.Departamento d ON d.idDepartamento = m.idDepartamento
                    WHERE m.activo = '1' AND (@idDepartamento IS NULL OR d.idDepartamento = @idDepartamento)
                    ORDER BY d.nombre, m.nombre", new { idDepartamento });

    [HttpGet("centros-sedes")]
    public Task<IActionResult> CentrosSedes() =>
        Consultar("SELECT * FROM dbo.v_centros_sedes ORDER BY centroMedico, sede");

    [HttpGet("consultorios")]
    public Task<IActionResult> Consultorios([FromQuery] int? idSede) =>
        Consultar(@"SELECT idConsultorio, idSede, numeroConsultorio, piso FROM dbo.Consultorio
                    WHERE activo = '1' AND (@idSede IS NULL OR idSede = @idSede)
                    ORDER BY idSede, numeroConsultorio", new { idSede });

    [HttpGet("tipos-centro-medico")]
    public Task<IActionResult> TiposCentroMedico() =>
        Consultar("SELECT idTipoCentroMedico, nombre, descripcion FROM dbo.TipoCentroMedico WHERE activo = '1' ORDER BY nombre");

    [HttpGet("departamentos")]
    public Task<IActionResult> Departamentos() =>
        Consultar("SELECT idDepartamento, nombre FROM dbo.Departamento WHERE activo = '1' ORDER BY nombre");
}
