using System.Security.Cryptography;

namespace MediCentralAPI.Seguridad;

/// Hash de contraseñas con PBKDF2-SHA256. 
public static class Contrasenas
{
    private const int Iteraciones = 600_000;
    private const int BytesSalt = 16;
    private const int BytesHash = 32;

    public static readonly string HashFalso = Hash("contrasena-falsa-para-igualar-tiempos");

    public static string Hash(string contrasena)
    {
        var salt = RandomNumberGenerator.GetBytes(BytesSalt);
        var hash = Rfc2898DeriveBytes.Pbkdf2(contrasena, salt, Iteraciones, HashAlgorithmName.SHA256, BytesHash);
        return $"PBKDF2${Iteraciones}${Convert.ToBase64String(salt)}${Convert.ToBase64String(hash)}";
    }

    public static bool Verificar(string contrasena, string almacenado)
    {
        try
        {
            var partes = almacenado.Split('$');
            if (partes.Length != 4 || partes[0] != "PBKDF2") return false;

            var iteraciones = int.Parse(partes[1]);
            var salt = Convert.FromBase64String(partes[2]);
            var esperado = Convert.FromBase64String(partes[3]);
            var calculado = Rfc2898DeriveBytes.Pbkdf2(contrasena, salt, iteraciones, HashAlgorithmName.SHA256, esperado.Length);
            return CryptographicOperations.FixedTimeEquals(calculado, esperado);
        }
        catch (FormatException) { return false; }
    }
}
