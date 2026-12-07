using Dapper;
using MediCentralAPI.Data;
using MediCentralAPI.Seguridad;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace MediCentralAPI.Controllers;

[ApiController]
[Route("api/health")]
public class HealthController(Db db) : ControllerBase
{
    /// <summary>Verifica que la API llegue a SQL Server.</summary>
    [AllowAnonymous]
    [HttpGet]
    public async Task<IActionResult> Get()
    {
        await using var con = await db.OpenAsync();
        var baseDatos = await con.ExecuteScalarAsync<string>("SELECT DB_NAME()");
        return Ok(new { estado = "ok", baseDatos });
    }
}
