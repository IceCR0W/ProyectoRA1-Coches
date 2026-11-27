using System.Security.Claims;
using System.Text;
using BackendController.Configuracion;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using Modelo.Dtos;
using Modelo.Entidades;

namespace BackendController.Servicios;

/// <summary>
/// Genera los JWT.
/// Un JWT tiene 3 partes separadas por puntos:  cabecera.payload.firma
///   - cabecera: algoritmo (HS256)
///   - payload:  claims -> quién es (sub, name), emisor (iss), audiencia (aud), caducidad (exp)
///   - firma:    HMAC de lo anterior con la clave secreta.
/// El servidor NO guarda el token: al recibirlo recalcula la firma; si alguien
/// ha tocado el payload, la firma no cuadra y se rechaza (401).
/// </summary>
public sealed class ServicioToken(IOptions<JwtOptions> opciones)
{
    public TokenResponse Generar(Usuario usuario)
    {
        var o = opciones.Value;
        var expira = DateTime.UtcNow.AddMinutes(o.MinutosExpiracion);
        var clave = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(o.Clave));

        var descriptor = new SecurityTokenDescriptor
        {
            Subject = new ClaimsIdentity(new Claim[]
            {
                new(JwtRegisteredClaimNames.Sub, usuario.Id.ToString()),
                new(JwtRegisteredClaimNames.UniqueName, usuario.NombreUsuario),
                new(ClaimTypes.Name, usuario.NombreUsuario)
            }),
            Issuer = o.Emisor,
            Audience = o.Audiencia,
            Expires = expira,
            SigningCredentials = new SigningCredentials(clave, SecurityAlgorithms.HmacSha256)
        };

        var token = new JsonWebTokenHandler().CreateToken(descriptor);
        return new TokenResponse(token, expira, usuario.NombreUsuario);
    }
}
