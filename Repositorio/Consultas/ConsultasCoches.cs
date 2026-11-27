using Modelo.Dtos;
using Modelo.Entidades;

namespace Repositorio.Consultas;

/// <summary>
/// Consultas LINQ COMPARTIDAS por los dos repositorios.
///
/// Truco importante: las escribimos sobre IQueryable&lt;Coche&gt;.
///   - Con EF, IQueryable se traduce a SQL (WHERE, ORDER BY...) y se ejecuta en MySQL.
///   - Con el DataSet, hacemos .AsQueryable() sobre la lista en memoria y
///     la MISMA consulta se ejecuta en C# (LINQ to Objects).
/// Así la lógica de filtrado existe una sola vez.
/// </summary>
public static class ConsultasCoches
{
    public static IQueryable<Coche> AplicarFiltro(this IQueryable<Coche> consulta, FiltroCoches filtro)
    {
        if (!string.IsNullOrWhiteSpace(filtro.Texto))
        {
            // ToLower() en los dos lados: funciona igual en SQL (LOWER) y en memoria.
            var texto = filtro.Texto.Trim().ToLower();
            var esNumero = int.TryParse(texto, out var id);

            consulta = consulta.Where(c =>
                (esNumero && c.Id == id) ||
                c.Marca.ToLower().Contains(texto) ||
                c.ModeloCoche.ToLower().Contains(texto) ||
                (c.Carroceria != null && c.Carroceria.ToLower().Contains(texto)));
        }

        if (!string.IsNullOrWhiteSpace(filtro.Marca))
        {
            var marca = filtro.Marca.Trim().ToLower();
            consulta = consulta.Where(c => c.Marca.ToLower() == marca);
        }

        if (!string.IsNullOrWhiteSpace(filtro.Carroceria))
        {
            var carroceria = filtro.Carroceria.Trim().ToLower();
            consulta = consulta.Where(c => c.Carroceria != null && c.Carroceria.ToLower() == carroceria);
        }

        return consulta;
    }

    public static IOrderedQueryable<Coche> OrdenarPorDefecto(this IQueryable<Coche> consulta) =>
        consulta.OrderBy(c => c.Marca)
                .ThenBy(c => c.ModeloCoche)
                .ThenByDescending(c => c.Anio)
                .ThenBy(c => c.Id);

    public static IQueryable<Coche> Paginar(this IQueryable<Coche> consulta, FiltroCoches filtro) =>
        consulta.Skip((filtro.PaginaValida - 1) * filtro.TamanioValido)
                .Take(filtro.TamanioValido);
}
