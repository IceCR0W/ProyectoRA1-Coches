namespace ClienteApi;

/// <summary>Error devuelto por la API, con un mensaje listo para enseñar al usuario.</summary>
public sealed class ApiException(int codigoHttp, string mensaje) : Exception(mensaje)
{
    public int CodigoHttp { get; } = codigoHttp;

    /// <summary>401: token ausente, inválido o caducado -> hay que volver a hacer login.</summary>
    public bool EsNoAutorizado => CodigoHttp == 401;
}
