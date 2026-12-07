using System.Data;
using Dapper;

namespace MediCentralAPI.Data;

/// Convención de los procedimientos: todos devuelven @pnTipoMensaje (0 = correcto, 1 = error)
public static class Sp
{
    public static void AgregarMensaje(this DynamicParameters p)
    {
        p.Add("@pnTipoMensaje", dbType: DbType.Int32, direction: ParameterDirection.Output);
        p.Add("@pcMensaje", dbType: DbType.String, size: 100, direction: ParameterDirection.Output);
    }

    public static (int Tipo, string Mensaje) LeerMensaje(this DynamicParameters p) =>
        (p.Get<int?>("@pnTipoMensaje") ?? 1, p.Get<string?>("@pcMensaje") ?? "El procedimiento no devolvió mensaje.");

    public static string Flag(bool activo) => activo ? "1" : "0";

    /// parámetros de salida y devuelve (0 = correcto | 1 = error, mensaje). 
    public static async Task<(int Tipo, string Mensaje)> EjecutarAsync(this Db db, string procedimiento, DynamicParameters p)
    {
        p.AgregarMensaje();
        await using var con = await db.OpenAsync();
        await con.ExecuteAsync(procedimiento, p, commandType: CommandType.StoredProcedure);
        return p.LeerMensaje();
    }
}
