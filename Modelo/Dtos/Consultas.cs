namespace Modelo.Dtos;

/// <summary>
/// Filtro y paginación de la vista Master
/// (buscador + combo de marca + "Página 1 de 26" del boceto).
/// Llega por query string: GET /api/coches?texto=bmw&amp;pagina=2
/// </summary>
public class FiltroCoches
{
    public string? Texto { get; set; }
    public string? Marca { get; set; }
    public string? Carroceria { get; set; }
    public int Pagina { get; set; } = 1;
    public int Tamanio { get; set; } = 20;

    // Valores saneados para que nadie pida la página -3 o 1.000.000 filas.
    public int PaginaValida => Math.Max(1, Pagina);
    public int TamanioValido => Math.Clamp(Tamanio, 1, 200);
}

/// <summary>Una página de resultados más el total, para pintar el paginador.</summary>
public record PaginaResultado<T>(IReadOnlyList<T> Elementos, int Total, int Pagina, int Tamanio)
{
    public int TotalPaginas => Tamanio <= 0 ? 0 : (int)Math.Ceiling(Total / (double)Tamanio);
}

/// <summary>Dónde importar el CSV de Kaggle.</summary>
public enum DestinoImportacion
{
    /// <summary>Modo desconectado: DataSet en memoria que luego se sincroniza con MySQL.</summary>
    Memoria,
    /// <summary>Modo conectado: Entity Framework escribiendo directamente en MySQL.</summary>
    MySql
}

/// <summary>Resultado de una importación, para mostrarlo en la GUI.</summary>
public record ResultadoImportacion(int Importados, string Destino, double Segundos);

/// <summary>Modo de persistencia activo (pantalla de configuración).</summary>
public record EstadoConfiguracion(string ModoPersistencia, string Enrutador);
