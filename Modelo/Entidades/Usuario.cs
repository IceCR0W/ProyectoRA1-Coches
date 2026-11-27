using System.ComponentModel.DataAnnotations;

namespace Modelo.Entidades;

/// <summary>
/// Usuario que puede iniciar sesión en la API.
/// Nunca guardamos la contraseña: solo su hash (PBKDF2 + salt).
/// </summary>
public class Usuario
{
    public int Id { get; set; }

    [Required, MaxLength(50)]
    public string NombreUsuario { get; set; } = string.Empty;

    [Required, MaxLength(200)]
    public string PasswordHash { get; set; } = string.Empty;

    public DateTime FechaAlta { get; set; }
}
