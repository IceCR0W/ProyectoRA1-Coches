using Microsoft.EntityFrameworkCore;
using Modelo.Entidades;
using Repositorio.Interfaces;

namespace Repositorio.RepositorioEF;

public class UsuarioRepositorioEF(AppDbContext db) : IUsuarioRepositorio
{
    public Task<Usuario?> ObtenerPorNombreAsync(string nombreUsuario, CancellationToken ct = default) =>
        db.Usuarios.AsNoTracking().FirstOrDefaultAsync(u => u.NombreUsuario == nombreUsuario.Trim(), ct);

    public Task<bool> ExisteAsync(string nombreUsuario, CancellationToken ct = default) =>
        db.Usuarios.AnyAsync(u => u.NombreUsuario == nombreUsuario.Trim(), ct);

    public async Task<Usuario> CrearAsync(Usuario usuario, CancellationToken ct = default)
    {
        db.Usuarios.Add(usuario);
        await db.SaveChangesAsync(ct);
        return usuario;
    }
}
