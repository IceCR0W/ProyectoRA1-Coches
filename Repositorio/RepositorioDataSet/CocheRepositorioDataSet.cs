using System.Data;
using Microsoft.Extensions.Options;
using Modelo.Dtos;
using Modelo.Entidades;
using MySqlConnector;
using Repositorio.Configuracion;
using Repositorio.Consultas;
using Repositorio.Interfaces;

namespace Repositorio.RepositorioDataSet;

/// <summary>
/// MODO DESCONECTADO (ADO.NET clásico), siguiendo el ClienteDAO visto en clase.
///
///   1. Fill:   el MySqlDataAdapter abre la conexión, copia la tabla Coches a un
///              DataTable en memoria y CIERRA la conexión.
///   2. Trabajo: altas, bajas, cambios y consultas LINQ se hacen sobre el DataTable,
///              sin conexión abierta. Cada fila recuerda su estado
///              (Added / Modified / Deleted).
///   3. Update: el adaptador vuelve a conectar y envía a MySQL solo las filas
///              cambiadas, usando InsertCommand / UpdateCommand / DeleteCommand.
///
/// Se registra como Singleton: el DataSet vive en memoria mientras la API está arrancada.
/// Como varias peticiones HTTP pueden llegar a la vez y un DataTable NO es
/// thread-safe, todas las operaciones pasan por un SemaphoreSlim (un "cerrojo" async).
/// </summary>
public sealed class CocheRepositorioDataSet(IOptions<PersistenciaOptions> opciones) : ICocheRepositorio
{
    private const string NombreTabla = "Coches";

    // Mismos nombres que las columnas que crea EF a partir de la clase Coche.
    private static readonly string[] Columnas =
    [
        "Marca", "ModeloCoche", "Anio", "Combustible", "PotenciaHp", "Cilindros",
        "Transmision", "Traccion", "Puertas", "CategoriaMercado", "Tamanio",
        "Carroceria", "ConsumoCarretera", "ConsumoCiudad", "Popularidad", "Precio"
    ];

    private readonly DataSet _dataSet = new("ProyectoRA1");
    private readonly SemaphoreSlim _cerrojo = new(1, 1);
    private volatile bool _cargado;

    private string Cadena => opciones.Value.CadenaConexion;
    private DataTable Tabla => _dataSet.Tables[NombreTabla]!;

    /// <summary>
    /// Marca los datos en memoria como caducados; la próxima operación
    /// volverá a hacer Fill. Se usa cuando otro mecanismo (EF) cambia la tabla.
    /// </summary>
    public void Invalidar() => _cargado = false;

    // ---------------------------------------------------------------- lecturas (LINQ)

    public Task<PaginaResultado<Coche>> BuscarAsync(FiltroCoches filtro, CancellationToken ct = default) =>
        ConCerrojoAsync(() =>
        {
            // LINQ to DataSet: DataTable -> IEnumerable<DataRow> -> Coche -> misma consulta que EF.
            var consulta = FilasVivas().Select(DesdeFila).AsQueryable().AplicarFiltro(filtro);

            var total = consulta.Count();
            var elementos = consulta.OrdenarPorDefecto().Paginar(filtro).ToList();

            return Task.FromResult(new PaginaResultado<Coche>(elementos, total, filtro.PaginaValida, filtro.TamanioValido));
        }, ct);

    public Task<IReadOnlyList<Coche>> ObtenerTodosAsync(CancellationToken ct = default) =>
        ConCerrojoAsync(() =>
        {
            IReadOnlyList<Coche> todos = FilasVivas().Select(DesdeFila).AsQueryable().OrdenarPorDefecto().ToList();
            return Task.FromResult(todos);
        }, ct);

    public Task<Coche?> ObtenerPorIdAsync(int id, CancellationToken ct = default) =>
        ConCerrojoAsync(() =>
        {
            var fila = BuscarFila(id);
            return Task.FromResult<Coche?>(fila is null ? null : DesdeFila(fila));
        }, ct);

    public Task<IReadOnlyList<string>> ObtenerMarcasAsync(CancellationToken ct = default) =>
        ConCerrojoAsync(() =>
        {
            IReadOnlyList<string> marcas = FilasVivas()
                .Select(f => f.Field<string>("Marca")!)
                .Distinct()
                .OrderBy(m => m)
                .ToList();
            return Task.FromResult(marcas);
        }, ct);

    // ---------------------------------------------------------------- escrituras

    public Task<Coche> CrearAsync(Coche coche, CancellationToken ct = default) =>
        ConCerrojoAsync(async () =>
        {
            var fila = Tabla.NewRow();          // Id temporal negativo (ver ConfigurarColumnaId)
            RellenarFila(fila, coche);
            Tabla.Rows.Add(fila);               // RowState = Added
            await GuardarCambiosAsync(ct);      // INSERT; el Id real vuelve de MySQL
            return DesdeFila(fila);
        }, ct);

    public Task<bool> ActualizarAsync(Coche coche, CancellationToken ct = default) =>
        ConCerrojoAsync(async () =>
        {
            var fila = BuscarFila(coche.Id);
            if (fila is null) return false;
            RellenarFila(fila, coche);          // RowState = Modified
            await GuardarCambiosAsync(ct);      // UPDATE
            return true;
        }, ct);

    public Task<bool> EliminarAsync(int id, CancellationToken ct = default) =>
        ConCerrojoAsync(async () =>
        {
            var fila = BuscarFila(id);
            if (fila is null) return false;
            fila.Delete();                      // RowState = Deleted (aún no se ha borrado en MySQL)
            await GuardarCambiosAsync(ct);      // DELETE
            return true;
        }, ct);

    public Task<int> ImportarAsync(IEnumerable<Coche> coches, bool reemplazar, CancellationToken ct = default) =>
        ConCerrojoAsync(async () =>
        {
            if (reemplazar)
            {
                await using var cn = new MySqlConnection(Cadena);
                await cn.OpenAsync(ct);
                await using var cmd = new MySqlCommand($"DELETE FROM {NombreTabla}", cn);
                await cmd.ExecuteNonQueryAsync(ct);
                Tabla.Clear();
                Tabla.AcceptChanges();
            }

            // 1) Todo se añade EN MEMORIA (rápido, sin conexión)...
            var total = 0;
            foreach (var coche in coches)
            {
                var fila = Tabla.NewRow();
                RellenarFila(fila, coche);
                Tabla.Rows.Add(fila);
                total++;
            }

            // 2) ...luego se sincroniza con MySQL en una sola transacción, por lotes...
            await GuardarCambiosAsync(ct, masivo: true);

            // 3) ...y se recarga (Fill) para tener en memoria los Id reales que ha puesto MySQL.
            await CargarAsync(ct);
            return total;
        }, ct);

    // ---------------------------------------------------------------- conexión: Fill y Update

    private async Task CargarAsync(CancellationToken ct)
    {
        await using var cn = new MySqlConnection(Cadena);
        using var adaptador = CrearAdaptador(cn, transaccion: null);

        if (_dataSet.Tables.Contains(NombreTabla))
            Tabla.Clear();

        // Fill es síncrono en ADO.NET; lo mandamos a otro hilo con Task.Run
        // para no bloquear el hilo que atiende la petición.
        // Fill abre la conexión, lee y la cierra él solo: ¡eso es el modo desconectado!
        await Task.Run(() => adaptador.Fill(_dataSet, NombreTabla), ct);

        ConfigurarColumnaId();
        _cargado = true;
    }

    /// <param name="masivo">
    /// true en la importación: INSERT por lotes de 500 filas (mucho más rápido),
    /// sin recuperar el Id de cada fila (luego se recarga la tabla entera).
    /// </param>
    private async Task GuardarCambiosAsync(CancellationToken ct, bool masivo = false)
    {
        if (!_dataSet.HasChanges()) return;

        await using var cn = new MySqlConnection(Cadena);
        await cn.OpenAsync(ct);
        await using var transaccion = await cn.BeginTransactionAsync(ct);

        try
        {
            using var adaptador = CrearAdaptador(cn, transaccion, masivo);

            // Update recorre las filas cambiadas y lanza el comando que toque según su RowState.
            await Task.Run(() => adaptador.Update(_dataSet, NombreTabla), ct);
            await transaccion.CommitAsync(ct);
        }
        catch
        {
            // Si algo falla, MySQL hace rollback y la memoria puede haber quedado
            // a medias: deshacemos los cambios y forzamos recargar desde la BBDD.
            Tabla.RejectChanges();
            _cargado = false;
            throw;
        }
    }

    /// <summary>
    /// Crea el MySqlDataAdapter con sus cuatro comandos.
    /// En clase se usó MySqlCommandBuilder para generarlos solos; aquí los escribimos
    /// a mano para (1) recuperar el Id autonumérico tras el INSERT y (2) que el
    /// UPDATE/DELETE use solo la clave primaria en el WHERE.
    /// </summary>
    private static MySqlDataAdapter CrearAdaptador(MySqlConnection cn, MySqlTransaction? transaccion, bool masivo = false)
    {
        var listaColumnas = string.Join(", ", Columnas);
        var listaParametros = string.Join(", ", Columnas.Select(c => "@" + c));
        var listaSet = string.Join(", ", Columnas.Select(c => $"{c} = @{c}"));

        var adaptador = new MySqlDataAdapter
        {
            // AddWithKey: además de los datos, trae la clave primaria y el AUTO_INCREMENT.
            MissingSchemaAction = MissingSchemaAction.AddWithKey,
            SelectCommand = new MySqlCommand($"SELECT Id, {listaColumnas} FROM {NombreTabla}", cn, transaccion)
        };

        // INSERT + SELECT LAST_INSERT_ID(): MySQL devuelve el Id generado y el
        // adaptador lo copia a la fila (FirstReturnedRecord) sustituyendo el Id temporal.
        //
        // Pero ADO.NET NO permite FirstReturnedRecord cuando el adaptador agrupa
        // comandos en lotes (UpdateBatchSize > 1). Por eso hay dos modos:
        //   - normal (alta de un coche): lote de 1 fila y recuperamos el Id.
        //   - masivo (importación):      lotes de 500 filas, sin recuperar Ids.
        var insert = masivo
            ? new MySqlCommand($"INSERT INTO {NombreTabla} ({listaColumnas}) VALUES ({listaParametros})", cn, transaccion)
              {
                  UpdatedRowSource = UpdateRowSource.None
              }
            : new MySqlCommand(
                $"INSERT INTO {NombreTabla} ({listaColumnas}) VALUES ({listaParametros}); " +
                "SELECT CAST(LAST_INSERT_ID() AS SIGNED) AS Id;", cn, transaccion)
              {
                  UpdatedRowSource = UpdateRowSource.FirstReturnedRecord
              };
        AnadirParametros(insert);

        var update = new MySqlCommand($"UPDATE {NombreTabla} SET {listaSet} WHERE Id = @Id", cn, transaccion);
        AnadirParametros(update);
        update.Parameters.Add(new MySqlParameter { ParameterName = "@Id", SourceColumn = "Id", SourceVersion = DataRowVersion.Original });

        var delete = new MySqlCommand($"DELETE FROM {NombreTabla} WHERE Id = @Id", cn, transaccion);
        delete.Parameters.Add(new MySqlParameter { ParameterName = "@Id", SourceColumn = "Id", SourceVersion = DataRowVersion.Original });

        adaptador.UpdateBatchSize = masivo ? 500 : 1;
        update.UpdatedRowSource = UpdateRowSource.None;
        delete.UpdatedRowSource = UpdateRowSource.None;

        adaptador.InsertCommand = insert;
        adaptador.UpdateCommand = update;
        adaptador.DeleteCommand = delete;
        return adaptador;
    }

    // SourceColumn enlaza cada parámetro con su columna del DataTable:
    // el adaptador copia el valor de la fila al parámetro antes de ejecutar.
    private static void AnadirParametros(MySqlCommand comando)
    {
        foreach (var columna in Columnas)
            comando.Parameters.Add(new MySqlParameter { ParameterName = "@" + columna, SourceColumn = columna });
    }

    private void ConfigurarColumnaId()
    {
        // Las filas nuevas reciben Ids temporales negativos (-1, -2...) para no
        // chocar con los reales; al hacer Update se sustituyen por el de MySQL.
        var id = Tabla.Columns["Id"]!;
        id.AutoIncrement = true;
        id.AutoIncrementSeed = -1;
        id.AutoIncrementStep = -1;
        id.ReadOnly = false;
    }

    // ---------------------------------------------------------------- utilidades

    private async Task<T> ConCerrojoAsync<T>(Func<Task<T>> accion, CancellationToken ct)
    {
        await _cerrojo.WaitAsync(ct);
        try
        {
            if (!_cargado) await CargarAsync(ct);   // primer uso o datos invalidados
            return await accion();
        }
        finally
        {
            _cerrojo.Release();
        }
    }

    private IEnumerable<DataRow> FilasVivas() =>
        Tabla.AsEnumerable().Where(f => f.RowState != DataRowState.Deleted);

    private DataRow? BuscarFila(int id) =>
        FilasVivas().FirstOrDefault(f => f.Field<int>("Id") == id);

    private static Coche DesdeFila(DataRow f) => new()
    {
        Id = f.Field<int>("Id"),
        Marca = f.Field<string>("Marca") ?? string.Empty,
        ModeloCoche = f.Field<string>("ModeloCoche") ?? string.Empty,
        Anio = f.Field<int>("Anio"),
        Combustible = f.Field<string?>("Combustible"),
        PotenciaHp = f.Field<int?>("PotenciaHp"),
        Cilindros = f.Field<int?>("Cilindros"),
        Transmision = f.Field<string?>("Transmision"),
        Traccion = f.Field<string?>("Traccion"),
        Puertas = f.Field<int?>("Puertas"),
        CategoriaMercado = f.Field<string?>("CategoriaMercado"),
        Tamanio = f.Field<string?>("Tamanio"),
        Carroceria = f.Field<string?>("Carroceria"),
        ConsumoCarretera = f.Field<int>("ConsumoCarretera"),
        ConsumoCiudad = f.Field<int>("ConsumoCiudad"),
        Popularidad = f.Field<int>("Popularidad"),
        Precio = f.Field<decimal>("Precio")
    };

    private static void RellenarFila(DataRow f, Coche c)
    {
        f["Marca"] = c.Marca;
        f["ModeloCoche"] = c.ModeloCoche;
        f["Anio"] = c.Anio;
        f["Combustible"] = ValorBd(c.Combustible);
        f["PotenciaHp"] = ValorBd(c.PotenciaHp);
        f["Cilindros"] = ValorBd(c.Cilindros);
        f["Transmision"] = ValorBd(c.Transmision);
        f["Traccion"] = ValorBd(c.Traccion);
        f["Puertas"] = ValorBd(c.Puertas);
        f["CategoriaMercado"] = ValorBd(c.CategoriaMercado);
        f["Tamanio"] = ValorBd(c.Tamanio);
        f["Carroceria"] = ValorBd(c.Carroceria);
        f["ConsumoCarretera"] = c.ConsumoCarretera;
        f["ConsumoCiudad"] = c.ConsumoCiudad;
        f["Popularidad"] = c.Popularidad;
        f["Precio"] = c.Precio;
    }

    // En un DataRow, "nulo" se representa con DBNull.Value, no con null.
    private static object ValorBd(object? valor) => valor ?? DBNull.Value;

    // NOTA: esta clase NO implementa IDisposable a propósito.
    // Se entrega como ICocheRepositorio desde un registro Scoped con fábrica,
    // y el contenedor de DI hace Dispose de todo lo que devuelve una fábrica
    // al terminar la petición: nos destruiría el singleton (y su SemaphoreSlim).
    // Como vive toda la vida de la aplicación, no necesita liberarse antes.
}
