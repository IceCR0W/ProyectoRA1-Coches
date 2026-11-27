using System.ComponentModel.DataAnnotations;

namespace Modelo.Entidades;

/// <summary>
/// Un coche del dataset "Car Features and MSRP" de Kaggle.
/// Es una clase POCO (Plain Old CLR Object): solo propiedades, sin lógica.
/// EF Core (Code First) crea la tabla "Coches" a partir de esta clase,
/// y el repositorio DataSet usa los mismos nombres de columna.
///
/// Nota: la propiedad se llama ModeloCoche (y no "Modelo") porque el
/// proyecto/namespace ya se llama Modelo y el compilador los confundiría.
/// </summary>
public class Coche
{
    public int Id { get; set; }

    [Required, MaxLength(50)]
    public string Marca { get; set; } = string.Empty;          // Make

    [Required, MaxLength(100)]
    public string ModeloCoche { get; set; } = string.Empty;    // Model

    [Range(1900, 2100)]
    public int Anio { get; set; }                              // Year

    [MaxLength(60)]
    public string? Combustible { get; set; }                   // Engine Fuel Type

    [Range(0, 2000)]
    public int? PotenciaHp { get; set; }                       // Engine HP (caballos)

    [Range(0, 16)]
    public int? Cilindros { get; set; }                        // Engine Cylinders

    [MaxLength(30)]
    public string? Transmision { get; set; }                   // Transmission Type

    [MaxLength(30)]
    public string? Traccion { get; set; }                      // Driven_Wheels

    [Range(0, 6)]
    public int? Puertas { get; set; }                          // Number of Doors

    [MaxLength(120)]
    public string? CategoriaMercado { get; set; }              // Market Category

    [MaxLength(20)]
    public string? Tamanio { get; set; }                       // Vehicle Size

    [MaxLength(40)]
    public string? Carroceria { get; set; }                    // Vehicle Style

    [Range(0, 500)]
    public int ConsumoCarretera { get; set; }                  // highway MPG (millas por galón)

    [Range(0, 500)]
    public int ConsumoCiudad { get; set; }                     // city mpg

    [Range(0, 100000)]
    public int Popularidad { get; set; }                       // Popularity

    [Range(0, 10_000_000)]
    public decimal Precio { get; set; }                        // MSRP (dólares)
}
