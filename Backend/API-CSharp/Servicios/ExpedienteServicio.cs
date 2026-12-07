using System.Data;
using Dapper;
using MediCentralAPI.Data;
using MediCentralAPI.Models;

namespace MediCentralAPI.Servicios;

public class ExpedienteServicio(Db db)
{
    public async Task<Expediente?> ObtenerAsync(int idPaciente)
    {
        await using var con = await db.OpenAsync();

        var existe = await con.ExecuteScalarAsync<int>(
            "SELECT COUNT(*) FROM dbo.Paciente WHERE idPaciente = @idPaciente AND activo = '1'", new { idPaciente });
        if (existe == 0) return null;

        var p = new DynamicParameters();
        p.Add("@pnIdPaciente", idPaciente);
        p.AgregarMensaje();

        using var g = await con.QueryMultipleAsync("dbo.SP_OBTENER_EXPEDIENTE", p, commandType: CommandType.StoredProcedure);

        var expediente = new Expediente
        {
            Paciente = (await g.ReadAsync<ExpedientePaciente>()).First(),
            Alergias = (await g.ReadAsync<ExpedienteAlergia>()).ToList(),
            Antecedentes = (await g.ReadAsync<ExpedienteAntecedente>()).ToList(),
            Consultas = (await g.ReadAsync<ExpedienteConsulta>()).ToList(),
            SignosVitales = (await g.ReadAsync<ExpedienteSignoVital>()).ToList(),
            Diagnosticos = (await g.ReadAsync<ExpedienteDiagnostico>()).ToList(),
            Recetas = (await g.ReadAsync<ExpedienteReceta>()).ToList(),
            Tratamientos = (await g.ReadAsync<ExpedienteTratamiento>()).ToList(),
            Examenes = (await g.ReadAsync<ExpedienteExamen>()).ToList()
        };

        if (p.Get<int?>("@pnTipoMensaje") == 1)
            throw new InvalidOperationException(p.Get<string?>("@pcMensaje") ?? "No se pudo obtener el expediente.");

        return expediente;
    }
}
