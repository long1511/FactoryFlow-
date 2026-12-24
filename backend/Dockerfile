FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src
COPY src/FactoryFlow.Api/FactoryFlow.Api.csproj src/FactoryFlow.Api/
RUN dotnet restore src/FactoryFlow.Api/FactoryFlow.Api.csproj
COPY src/ src/
RUN dotnet publish src/FactoryFlow.Api/FactoryFlow.Api.csproj -c Release -o /app --no-restore

# Chiseled = distroless Ubuntu: no shell, no package manager, non-root by default.
# Removes the OS packages Trivy flagged in the Debian-based image (security finding FF-SEC-05).
FROM mcr.microsoft.com/dotnet/aspnet:8.0-noble-chiseled
WORKDIR /app
COPY --from=build /app .
USER app
EXPOSE 8080
ENTRYPOINT ["dotnet", "FactoryFlow.Api.dll"]
