using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Modelo.Dtos;
using Modelo.Entidades;
using Repositorio.Configuracion;
using Repositorio.Consultas;
using Repositorio.Interfaces;

namespace Repositorio.RepositorioEF;

/// <summary>
/// MODO CONECTADO: cada operación abre conexión con MySQL a través de EF Core.
/// Las consultas LINQ se traducen a SQL y se ejecutan en el servidor.
/// Se registra como Scoped: un DbContext por petición HTTP.
/// </summary>
public class CocheRepositorioEF(AppDbContext db, IOptions<PersistenciaOptions> opciones) : ICocheRepositorio
{
    public async Task<PaginaResultado<Coche>> BuscarAsync(FiltroCoches filtro, CancellationToken ct = default)
    {
        // AsNoTracking: solo leemos, EF no necesita vigilar cambios -> más rápido.
        var consulta = db.Coches.AsNoTracking().AplicarFiltro(filtro);

        var total = await consulta.CountAsync(ct);                   // SELECT COUNT(*) ...
        var elementos = await consulta.OrdenarPorDefecto()
                                      .Paginar(filtro)
                                      .ToListAsync(ct);              // SELECT ... LIMIT ... OFFSET ...

        return new PaginaResultado<Coche>(elementos, total, filtro.PaginaValida, filtro.TamanioValido);
    }

    public async Task<IReadOnlyList<Coche>> ObtenerTodosAsync(CancellationToken ct = default) =>
        await db.Coches.AsNoTracking().OrdenarPorDefecto().ToListAsync(ct);

    public Task<Coche?> ObtenerPorIdAsync(int id, CancellationToken ct = default) =>
        db.Coches.AsNoTracking().FirstOrDefaultAsync(c => c.Id == id, ct);

    public async Task<IReadOnlyList<string>> ObtenerMarcasAsync(CancellationToken ct = default) =>
        await db.Coches.Select(c => c.Marca).Distinct().OrderBy(m => m).ToListAsync(ct);

    public async Task<Coche> CrearAsync(Coche coche, CancellationToken ct = default)
    {
        coche.Id = 0;                      // el Id lo pone MySQL (AUTO_INCREMENT)
        db.Coches.Add(coche);
        await db.SaveChangesAsync(ct);     // INSERT; EF rellena coche.Id
        return coche;
    }

    public async Task<bool> ActualizarAsync(Coche coche, CancellationToken ct = default)
    {
        var existente = await db.Coches.FindAsync([coche.Id], ct);
        if (existente is null) return false;

        // Copia los valores nuevos sobre la entidad rastreada: EF solo
        // genera UPDATE de las columnas que realmente cambian.
        db.Entry(existente).CurrentValues.SetValues(coche);
        await db.SaveChangesAsync(ct);
        return true;
    }

    public async Task<bool> EliminarAsync(int id, CancellationToken ct = default)
    {
        // ExecuteDeleteAsync lanza un DELETE directo, sin cargar la entidad antes.
        var borrados = await db.Coches.Where(c => c.Id == id).ExecuteDeleteAsync(ct);
        return borrados > 0;
    }

    public async Task<int> ImportarAsync(IEnumerable<Coche> coches, bool reemplazar, CancellationToken ct = default)
    {
        if (reemplazar)
            await db.Coches.ExecuteDeleteAsync(ct);   // DELETE FROM Coches

        var lote = opciones.Value.TamanioLoteImportacion;
        var total = 0;

        // Insertamos por lotes: 11.000 filas de golpe gastarían mucha memoria
        // en el ChangeTracker; así hacemos un SaveChanges cada N filas.
        foreach (var grupo in coches.Chunk(lote))
        {
            foreach (var c in grupo) c.Id = 0;
            db.Coches.AddRange(grupo);
            await db.SaveChangesAsync(ct);
            db.ChangeTracker.Clear();
            total += grupo.Length;
        }

        return total;
    }
}
