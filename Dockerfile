# ---- Build stage: has the full .NET SDK, only used to compile ----
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

# Restore first so this layer is cached when only source files change.
COPY ["BoardX/BoardX.csproj", "BoardX/"]
RUN dotnet restore "BoardX/BoardX.csproj"

COPY . .
WORKDIR /src/BoardX
# No --no-restore: restoring again with the full source lets the SDK resolve Blazor's framework files.
RUN dotnet publish "BoardX.csproj" -c Release -o /app/publish /p:UseAppHost=false

# Fail the image build if Blazor's script is missing; without it pages load but nothing is interactive.
RUN test -f /app/publish/BoardX.staticwebassets.endpoints.json \
 && ls /app/publish/wwwroot/_framework/blazor.web*.js

# ---- Runtime stage: small image with only the ASP.NET runtime ----
FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final
WORKDIR /app

# The base image already listens on port 8080 (ASPNETCORE_HTTP_PORTS); also setting URLs only causes a warning.
ENV ASPNETCORE_FORWARDEDHEADERS_ENABLED=true \
    BOARDX_DATA_PATH=/app/data

# The data folder must exist and belong to the non-root "app" user before the volume is mounted.
RUN mkdir -p /app/data && chown app:app /app/data
VOLUME /app/data

COPY --from=build /app/publish .

USER app
EXPOSE 8080

ENTRYPOINT ["dotnet", "BoardX.dll"]
