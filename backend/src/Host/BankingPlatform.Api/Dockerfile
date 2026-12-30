# syntax=docker/dockerfile:1
# Build context: backend/   docker build -f backend/src/Host/BankingPlatform.Api/Dockerfile backend

FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /repo

# Build configuration first, then sources. (Restore runs on every source change; acceptable for this size.)
COPY global.json Directory.Build.props Directory.Packages.props .editorconfig ./
COPY src/ src/
RUN dotnet restore src/Host/BankingPlatform.Api/BankingPlatform.Api.csproj

RUN dotnet publish src/Host/BankingPlatform.Api/BankingPlatform.Api.csproj \
      --configuration Release --no-restore --output /app/publish /p:UseAppHost=false

# chiseled-extra: distroless, non-root (APP_UID 1654), includes ICU which Microsoft.Data.SqlClient requires.
FROM mcr.microsoft.com/dotnet/aspnet:10.0-noble-chiseled-extra AS runtime
WORKDIR /app
COPY --from=build /app/publish .
ENV ASPNETCORE_HTTP_PORTS=8080
EXPOSE 8080
USER $APP_UID
ENTRYPOINT ["dotnet", "BankingPlatform.Api.dll"]
