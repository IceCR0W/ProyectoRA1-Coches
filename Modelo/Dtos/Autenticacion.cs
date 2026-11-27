using System.ComponentModel.DataAnnotations;

namespace Modelo.Dtos;

// DTO = Data Transfer Object: lo que viaja en el JSON entre cliente y API.
// Usamos "record" porque son objetos inmutables que solo transportan datos.

/// <summary>Cuerpo de POST /api/auth/login.</summary>
public record LoginRequest(
    [Required] string NombreUsuario,
    [Required] string Password);

/// <summary>Cuerpo de POST /api/auth/registro.</summary>
public record RegistroRequest(
    [Required, StringLength(50, MinimumLength = 3)] string NombreUsuario,
    [Required, MinLength(6)] string Password);

/// <summary>
/// Respuesta del login: el token JWT y CUÁNDO caduca
/// (el enunciado pide "un token con fecha de expiración").
/// </summary>
public record TokenResponse(string Token, DateTime ExpiraUtc, string NombreUsuario);
