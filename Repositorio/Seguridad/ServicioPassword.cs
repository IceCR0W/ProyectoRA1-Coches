using System.Security.Cryptography;

namespace Repositorio.Seguridad;

/// <summary>
/// Hash de contraseñas con PBKDF2 (incluido en .NET, sin paquetes extra).
///   - salt aleatorio de 16 bytes: dos usuarios con la misma contraseña tienen hashes distintos.
///   - 100.000 iteraciones: hace muy lento probar contraseñas por fuerza bruta.
/// Formato guardado en BBDD:  iteraciones.saltBase64.hashBase64
/// </summary>
public static class ServicioPassword
{
    private const int Iteraciones = 100_000;
    private const int BytesSalt = 16;
    private const int BytesHash = 32;

    public static string Hashear(string password)
    {
        var salt = RandomNumberGenerator.GetBytes(BytesSalt);
        var hash = Rfc2898DeriveBytes.Pbkdf2(password, salt, Iteraciones, HashAlgorithmName.SHA256, BytesHash);
        return $"{Iteraciones}.{Convert.ToBase64String(salt)}.{Convert.ToBase64String(hash)}";
    }

    public static bool Verificar(string password, string almacenado)
    {
        var partes = almacenado.Split('.');
        if (partes.Length != 3 || !int.TryParse(partes[0], out var iteraciones)) return false;

        var salt = Convert.FromBase64String(partes[1]);
        var esperado = Convert.FromBase64String(partes[2]);
        var hash = Rfc2898DeriveBytes.Pbkdf2(password, salt, iteraciones, HashAlgorithmName.SHA256, esperado.Length);

        // Comparación en tiempo constante: evita ataques que miden cuánto tarda en fallar.
        return CryptographicOperations.FixedTimeEquals(hash, esperado);
    }
}
