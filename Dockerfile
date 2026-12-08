FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

COPY ["BoardX/BoardX.csproj", "BoardX/"]

RUN dotnet restore "BoardX/BoardX.csproj"

COPY . .

WORKDIR "/src/BoardX"
RUN dotnet publish "BoardX.csproj" -c Release -o /app/publish /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final
WORKDIR /app
EXPOSE 8080

ENV ASPNETCORE_URLS=http://+:8080

COPY --from=build /app/publish .

ENTRYPOINT ["dotnet", "BoardX.dll"]
