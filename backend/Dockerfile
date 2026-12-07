# Build context: ./backend
FROM mcr.microsoft.com/dotnet/sdk:9.0 AS build
WORKDIR /src
COPY src/ClinicHub.Api/ClinicHub.Api.csproj src/ClinicHub.Api/
RUN dotnet restore src/ClinicHub.Api/ClinicHub.Api.csproj
COPY src/ src/
RUN dotnet publish src/ClinicHub.Api/ClinicHub.Api.csproj -c Release -o /app/publish --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:9.0 AS runtime
WORKDIR /app
COPY --from=build /app/publish .
ENV ASPNETCORE_URLS=http://+:8080
EXPOSE 8080
ENTRYPOINT ["dotnet", "ClinicHub.Api.dll"]
