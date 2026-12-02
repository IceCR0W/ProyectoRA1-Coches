namespace Modelo.Utilidades;

/// <summary>
/// Conversión entre las unidades del dataset (mercado de EE. UU.: dólares y MPG)
/// y las españolas (euros y L/100 km). La base de datos SIEMPRE guarda dólares y MPG;
/// estas funciones solo se usan para MOSTRAR y para LEER lo que escribe el usuario.
/// La comparten el MCPServer (respuestas del chatbot) y el WPF (editor Detail).
/// </summary>
public static class Unidades
{
    /// <summary>MPG × L/100 km = 235,21 (1 galón = 3,785 L; 1 milla = 1,609 km).</summary>
    public const decimal FactorMpg = 235.21m;

    /// <summary>Euros por dólar. Se configura en appsettings.json.</summary>
    public static decimal EurPorUsd { get; set; } = 0.86m;

    public static decimal UsdAEur(decimal dolares) => dolares * EurPorUsd;

    public static decimal EurAUsd(decimal euros) => EurPorUsd <= 0 ? euros : euros / EurPorUsd;

    /// <summary>MPG -> L/100 km. 0 si el consumo es desconocido.</summary>
    public static decimal MpgAL100(int mpg) => mpg <= 0 ? 0 : FactorMpg / mpg;

    /// <summary>L/100 km -> MPG entero (la columna de la BD es entera).</summary>
    public static int L100AMpg(decimal litros) =>
        litros <= 0 ? 0 : (int)Math.Round(FactorMpg / litros, MidpointRounding.AwayFromZero);
}
