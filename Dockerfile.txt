# ============================================================
# Build stage
# ============================================================

FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build

WORKDIR /src

# Browser WASM build workload.
RUN dotnet workload install wasm-tools

# Copy repository, including VibeEngine2 assemblies.
COPY . .

# ------------------------------------------------------------
# Publish browser client
# ------------------------------------------------------------

RUN dotnet publish BomberMan.csproj \
    --configuration Release \
    --output /out/browser

# serve.ps1 performs the same operation:
# copy published game assets into browser wwwroot.
RUN mkdir -p /out/browser/wwwroot/Assets \
    && cp -a /out/browser/Assets/. /out/browser/wwwroot/Assets/

# ------------------------------------------------------------
# Publish dedicated server
# ------------------------------------------------------------

RUN dotnet publish BomberMan.Server/BomberMan.Server.csproj \
    --configuration Release \
    --output /out/server

# Put browser files into the server's web root.
RUN mkdir -p /out/server/wwwroot \
    && cp -a /out/browser/wwwroot/. /out/server/wwwroot/


# ============================================================
# Runtime stage
# ============================================================

FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS final

WORKDIR /app

COPY --from=build /out/server/ ./

# Kestrel must listen on all container interfaces.
ENV ASPNETCORE_URLS=http://0.0.0.0:8080
ENV ASPNETCORE_ENVIRONMENT=Production

EXPOSE 8080

ENTRYPOINT ["dotnet", "BomberMan.Server.dll"]