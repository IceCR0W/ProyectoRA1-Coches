using BackendController.Servicios;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Modelo.Dtos;
using Modelo.Entidades;
using Repositorio.Interfaces;
using Repositorio.Seguridad;

namespace BackendController.Controllers;

/// <summary>
/// "Controlador Login JWT" del diagrama. Es el único controlador público
/// ([AllowAnonymous]): sin token solo se puede hacer login o registrarse.
/// </summary>
[ApiController]
[Route("api/[controller]")]
[AllowAnonymous]
public class AuthController(IUsuarioRepositorio usuarios, ServicioToken tokens) : ControllerBase
{
    /// <summary>POST api/auth/login -> devuelve el JWT y su fecha de caducidad.</summary>
    [HttpPost("login")]
    public async Task<ActionResult<TokenResponse>> Login(LoginRequest peticion, CancellationToken ct)
    {
        var usuario = await usuarios.ObtenerPorNombreAsync(peticion.NombreUsuario, ct);

        // Mismo mensaje si falla el usuario o la contraseña: no damos pistas a un atacante.
        if (usuario is null || !ServicioPassword.Verificar(peticion.Password, usuario.PasswordHash))
            return Unauthorized(new ProblemDetails { Title = "Usuario o contraseña incorrectos" });

        return Ok(tokens.Generar(usuario));
    }

    /// <summary>POST api/auth/registro -> crea el usuario y ya devuelve su token (botón "Registrarse").</summary>
    [HttpPost("registro")]
    public async Task<ActionResult<TokenResponse>> Registro(RegistroRequest peticion, CancellationToken ct)
    {
        if (await usuarios.ExisteAsync(peticion.NombreUsuario, ct))
            return Conflict(new ProblemDetails { Title = "Ese nombre de usuario ya existe" });

        var usuario = await usuarios.CrearAsync(new Usuario
        {
            NombreUsuario = peticion.NombreUsuario.Trim(),
            PasswordHash = ServicioPassword.Hashear(peticion.Password),
            FechaAlta = DateTime.UtcNow
        }, ct);

        return Ok(tokens.Generar(usuario));
    }
}
