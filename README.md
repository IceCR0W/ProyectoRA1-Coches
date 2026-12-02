# Proyecto RA1 – Coches (.NET 10, API REST, JWT, EF + DataSet, MCP)

Dataset: **Car Features and MSRP** (Kaggle) – unos 11.900 coches.

## Arquitectura

| Proyecto | Tipo | Responsabilidad |
| --- | --- | --- |
| `Modelo` | Biblioteca | Entidades (`Coche`, `Usuario`) y DTOs. No depende de nada. |
| `Repositorio` | Biblioteca | `ICocheRepositorio` + dos implementaciones: EF Core (conectado) y DataSet (desconectado). Options, LINQ, lector CSV. |
| `BackendController` | ASP.NET Core Web API | Controladores REST, login JWT, importación, configuración, **cliente MCP + enrutadores** (reglas / LLM / híbrido). |
| `MCPServer` | Consola (stdio) | Servidor MCP: 10 tools (CRUD, consultas, esquema `information_schema`, SQL de solo lectura), 1 resource y 1 prompt. |
| `ClienteApi` | Biblioteca | Cliente HTTP compartido: login, token JWT en memoria y llamadas a la API. |
| `FrontendConsola` | Consola | Login/registro, CRUD paginado, importación Kaggle, cambio de persistencia y chatbot MCP. |
| `FrontendWPF` | WPF MDI | Login, ventana MDI con ventanas hijas, Master, Detail, Configuración/importación y Chatbot. |

## Puesta en marcha (fase 1)

1. Copia `data.csv` de Kaggle en `BackendController/Datos/`.
2. Revisa `BackendController/appsettings.json` → `Persistencia:CadenaConexion` (usuario y contraseña de MySQL).
3. Abre `ProyectoRA1.slnx` con Visual Studio 2026 y compila (*Build → Build Solution*).
4. Crea la migración inicial (*View → Terminal*, en la carpeta de la solución):

   ```powershell
   dotnet ef migrations add Inicial --project Repositorio --startup-project BackendController --output-dir RepositorioEF/Migraciones
   ```

5. Arranca `BackendController` (F5). Al arrancar aplica la migración (crea las tablas `Coches` y `Usuarios`) y crea el usuario **admin / Admin123!**.
6. Abre `BackendController/BackendController.http` y lanza las peticiones en orden con *Send request*.

## Endpoints

| Método | Ruta | Auth | Descripción |
| --- | --- | --- | --- |
| POST | `/api/auth/login` | No | Devuelve JWT + caducidad |
| POST | `/api/auth/registro` | No | Crea usuario y devuelve JWT |
| GET | `/api/coches?texto=&marca=&carroceria=&pagina=&tamanio=` | Sí | Listado filtrado y paginado |
| GET | `/api/coches/{id}` | Sí | Detalle |
| GET | `/api/coches/marcas` | Sí | Marcas distintas |
| POST | `/api/coches` | Sí | Alta |
| PUT | `/api/coches/{id}` | Sí | Modificación |
| DELETE | `/api/coches/{id}` | Sí | Baja |
| POST | `/api/importacion?destino=Memoria\|MySql&reemplazar=true` | Sí | Importa el CSV de Kaggle |
| GET | `/api/configuracion` | Sí | Modo de persistencia y enrutador activos |
| PUT | `/api/configuracion/persistencia?modo=Conectado\|Desconectado` | Sí | Cambia el modo en caliente |

## Fase 2: chatbot MCP

```
Cliente (WPF/Consola) --HTTP--> McpController --> ServicioChat
                                                    |-- EnrutadorReglas (regex)  --+
                                                    |-- EnrutadorLlm (Ollama)    --+--> ClienteMcp --stdio--> MCPServer --> ICocheRepositorio / MySQL
```

- `Mcp:Enrutador` en `appsettings.json`: `Reglas`, `Llm` o `Hibrido` (reglas primero; si no encaja, LLM).
- Requisitos: Ollama instalado y `ollama pull qwen2.5:7b`.
- El MCPServer se compila automáticamente antes que la API y lo arranca el cliente MCP en la primera pregunta.
- Endpoints: `POST /api/mcp/preguntar`, `GET /api/mcp/herramientas`.

## Fase 3: clientes

- Perfiles de arranque múltiple (`ProyectoRA1.slnLaunch`): **API + WPF**, **API + Consola** y **API + WPF + Consola**.
- La URL de la API se configura en el `appsettings.json` de cada cliente (sección `Api`).
- WPF no incluye MDI: `Controles/VentanaMdi.cs` implementa ventanas hijas que se mueven, redimensionan, pasan al frente y se cierran dentro de un `Canvas`.

## Docker (opcional)

Requisitos: Docker Desktop y el `data.csv` en `BackendController/Datos/`.

```powershell
docker compose up --build
```

- Arranca **MySQL 8.4** y la **API** (con el servidor MCP dentro) en contenedores.
- La API queda en `http://localhost:5080`, así que los clientes WPF y consola funcionan sin cambios. Para antes la API de Visual Studio, porque usan el mismo puerto.
- Al arrancar, la API aplica las migraciones y crea el usuario `admin / Admin123!`; después hay que importar el CSV desde la aplicación.
- El LLM sigue siendo Ollama en el PC: el contenedor lo alcanza en `host.docker.internal:11434`.
- La configuración se sobrescribe con variables de entorno en `docker-compose.yml` (por ejemplo `Persistencia__CadenaConexion`).
