using System.Security.Claims;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace MediCentralAPI.Seguridad;

/// Crea el token JWT (HS256). Sin vencimiento si Jwt:Minutos es 0. Claims: sub = idUsuario, unique_name = nombreUsuario, role = rol, nombre = nombre completo.
public class TokenService(JwtOpciones opciones)
{
    public (string Token, DateTime? ExpiraUtc) Crear(int idUsuario, string nombreUsuario, string rol, string nombreCompleto)
    {
        var ahora = DateTime.UtcNow;
        DateTime? expira = opciones.Minutos > 0 ? ahora.AddMinutes(opciones.Minutos) : null;   // null = sin vencimiento
        var descriptor = new SecurityTokenDescriptor
        {
            Subject = new ClaimsIdentity(new[]
            {
                new Claim("sub", idUsuario.ToString()),
                new Claim("unique_name", nombreUsuario),
                new Claim("role", rol),
                new Claim("nombre", nombreCompleto)
            }),
            Issuer = opciones.Emisor,
            Audience = opciones.Audiencia,
            IssuedAt = ahora,
            Expires = expira,
            SigningCredentials = new SigningCredentials(opciones.LlaveFirma, SecurityAlgorithms.HmacSha256)
        };
        return (new JsonWebTokenHandler().CreateToken(descriptor), expira);
    }
}
