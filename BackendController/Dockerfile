# =============================================================================
#  IMAGEN DOCKER DEL BACKEND (API REST + servidor MCP)
#  Se construye desde la carpeta de la solución:
#      docker compose up --build
#
#  Build en DOS ETAPAS (multi-stage):
#    1) "build": imagen grande con el SDK de .NET para compilar.
#    2) final:   imagen pequeña solo con el runtime de ASP.NET para ejecutar.
#  Así la imagen final no lleva el compilador ni el código fuente.
# =============================================================================

# ---------- Etapa 1: compilar ----------
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

# Primero solo los .csproj y el restore: Docker cachea esta capa y, si no
# cambian los paquetes, no vuelve a descargarlos en cada build.
COPY Modelo/Modelo.csproj Modelo/
COPY Repositorio/Repositorio.csproj Repositorio/
COPY MCPServer/MCPServer.csproj MCPServer/
COPY BackendController/BackendController.csproj BackendController/
RUN dotnet restore BackendController/BackendController.csproj

# Ahora el código fuente y la publicación de la API y del servidor MCP.
COPY Modelo/ Modelo/
COPY Repositorio/ Repositorio/
COPY MCPServer/ MCPServer/
COPY BackendController/ BackendController/
# SinReferenciaMcp=true: no arrastrar los ficheros de MCPServer a la carpeta de la API (se publica justo debajo).
RUN dotnet publish BackendController/BackendController.csproj -c Release -o /app/api -p:SinReferenciaMcp=true
RUN dotnet publish MCPServer/MCPServer.csproj -c Release -o /app/mcp

# ---------- Etapa 2: ejecutar ----------
FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app

COPY --from=build /app/api .
# El servidor MCP va en una subcarpeta: el cliente MCP lo arranca con "dotnet /app/mcp/MCPServer.dll".
COPY --from=build /app/mcp ./mcp

ENV ASPNETCORE_HTTP_PORTS=8080 \
    Mcp__RutaServidor=/app/mcp/MCPServer.dll

EXPOSE 8080
ENTRYPOINT ["dotnet", "BackendController.dll"]
