FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src
COPY src/FactoryFlow.Api/FactoryFlow.Api.csproj src/FactoryFlow.Api/
RUN dotnet restore src/FactoryFlow.Api/FactoryFlow.Api.csproj
COPY src/ src/
RUN dotnet publish src/FactoryFlow.Api/FactoryFlow.Api.csproj -c Release -o /app --no-restore

# Alpine (musl) runtime: small, patched quickly, non-root "app" user (UID 1654).
# Replaces the Debian image whose OS packages Trivy flagged (security finding FF-SEC-05).
FROM mcr.microsoft.com/dotnet/aspnet:8.0-alpine
# Base images lag behind the distro's security fixes: pull them in at build time.
RUN apk upgrade --no-cache
WORKDIR /app
COPY --from=build /app .
USER app
EXPOSE 8080
ENTRYPOINT ["dotnet", "FactoryFlow.Api.dll"]
