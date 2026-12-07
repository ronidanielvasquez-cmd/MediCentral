using Microsoft.Data.SqlClient;

namespace MediCentralAPI.Data;

public class Db
{
    private readonly string _connectionString;

    public Db(IConfiguration config)
    {
        _connectionString = config.GetConnectionString("MediCentral")
            ?? throw new InvalidOperationException("Falta la cadena de conexión 'MediCentral' en appsettings.json.");
    }

    public async Task<SqlConnection> OpenAsync()
    {
        var con = new SqlConnection(_connectionString);
        await con.OpenAsync();
        return con;
    }
}
