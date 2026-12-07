using System.Text;
using Microsoft.IdentityModel.Tokens;

namespace MediCentralAPI.Seguridad;

/// va en appsettings.Development.json 
public class JwtOpciones
{
    public string Clave { get; init; } = "";
    public string Emisor { get; init; } = "MediCentralAPI";
    public string Audiencia { get; init; } = "MediCentral";
    public int Minutos { get; init; } = 0;

    public static JwtOpciones Cargar(IConfiguration config)
    {
        var s = config.GetSection("Jwt");
        var o = new JwtOpciones
        {
            Clave = s["Clave"] ?? "",
            Emisor = s["Emisor"] ?? "MediCentralAPI",
            Audiencia = s["Audiencia"] ?? "MediCentral",
            Minutos = int.TryParse(s["Minutos"], out var m) && m >= 0 ? m : 0
        };
        if (o.Clave.Length < 32)
            throw new InvalidOperationException(
                "Falta la clave del token. Defina Jwt:Clave (mínimo 32 caracteres) en appsettings.Development.json, " +
                "con dotnet user-secrets o en la variable de entorno Jwt__Clave. No la suba a GitHub.");
        return o;
    }

    public SymmetricSecurityKey LlaveFirma => new(Encoding.UTF8.GetBytes(Clave));

    public TokenValidationParameters ParametrosValidacion() => new()
    {
        ValidateIssuer = true, ValidIssuer = Emisor,
        ValidateAudience = true, ValidAudience = Audiencia,
        ValidateIssuerSigningKey = true, IssuerSigningKey = LlaveFirma,
        ValidateLifetime = true, RequireExpirationTime = Minutos > 0, ClockSkew = TimeSpan.FromSeconds(30),
        RoleClaimType = "role", NameClaimType = "unique_name"
    };
}
