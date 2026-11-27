using Modelo.Entidades;

namespace Repositorio.Interfaces;

/// <summary>
/// Acceso a los usuarios del login.
/// Los usuarios siempre se guardan con EF (tabla Usuarios), sea cual sea el modo
/// de persistencia de los coches: la seguridad no debe depender de un DataSet en memoria.
/// </summary>
public interface IUsuarioRepositorio
{
    Task<Usuario?> ObtenerPorNombreAsync(string nombreUsuario, CancellationToken ct = default);
    Task<bool> ExisteAsync(string nombreUsuario, CancellationToken ct = default);
    Task<Usuario> CrearAsync(Usuario usuario, CancellationToken ct = default);
}
