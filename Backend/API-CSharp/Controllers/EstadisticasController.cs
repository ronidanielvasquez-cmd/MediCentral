using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;

namespace MediCentral.Api.Controllers; // AJUSTE: use el namespace de sus otros controladores

[ApiController]
[Route("api/estadisticas")]
[Authorize(Roles = "Administrador,Doctor")]
public class EstadisticasController : ControllerBase
{
    private readonly string _cs;

    // AJUSTE: si su proyecto ya tiene una clase de conexión (Dapper, DbContext, etc.), úsela aquí.
    public EstadisticasController(IConfiguration config)
        => _cs = config.GetConnectionString("DefaultConnection")
                 // Si su cadena tiene otro nombre, se usa la primera de la sección ConnectionStrings
                 ?? config.GetSection("ConnectionStrings").GetChildren().FirstOrDefault(c => !string.IsNullOrWhiteSpace(c.Value))?.Value
                 ?? throw new InvalidOperationException("No hay ninguna cadena en ConnectionStrings de appsettings.json.");

    [HttpGet]
    public async Task<IActionResult> Obtener()
    {
        await using var cn = new SqlConnection(_cs);
        await cn.OpenAsync();

        async Task<int> Escalar(string sql)
        {
            await using var cmd = new SqlCommand(sql, cn);
            return Convert.ToInt32(await cmd.ExecuteScalarAsync());
        }

        var citasHoy = await Escalar("SELECT COUNT(*) FROM Cita WHERE CAST(fechaHora AS DATE) = CAST(GETDATE() AS DATE)");
        var pacientesNuevosMes = await Escalar(@"SELECT COUNT(*) FROM Paciente
            WHERE YEAR(fechaRegistro) = YEAR(GETDATE()) AND MONTH(fechaRegistro) = MONTH(GETDATE())");
        var consultasMes = await Escalar(@"SELECT COUNT(*) FROM ConsultaMedica
            WHERE YEAR(fechaHoraConsulta) = YEAR(GETDATE()) AND MONTH(fechaHoraConsulta) = MONTH(GETDATE())");
        var pacientesActivos = await Escalar("SELECT COUNT(*) FROM Paciente WHERE activo = '1'");

        // Las dos listas salen de vistas SQL (cuentan como objetos de base de datos)
        var diagnosticos = new List<object>();
        await using (var cmd = new SqlCommand(
            "SELECT TOP 5 nombreDiagnostico, total FROM v_estadisticas_diagnosticos ORDER BY total DESC, nombreDiagnostico", cn))
        await using (var rd = await cmd.ExecuteReaderAsync())
            while (await rd.ReadAsync())
                diagnosticos.Add(new { nombre = rd.GetString(0), total = rd.GetInt32(1) });

        var doctores = new List<object>();
        await using (var cmd = new SqlCommand(
            "SELECT TOP 5 doctor, totalConsultas FROM v_estadisticas_doctores ORDER BY totalConsultas DESC, doctor", cn))
        await using (var rd = await cmd.ExecuteReaderAsync())
            while (await rd.ReadAsync())
                doctores.Add(new { doctor = rd.GetString(0), total = rd.GetInt32(1) });

        return Ok(new
        {
            citasHoy,
            pacientesNuevosMes,
            consultasMes,
            pacientesActivos,
            diagnosticosFrecuentes = diagnosticos,
            doctoresTop = doctores
        });
    }
}
