# syntax=docker/dockerfile:1
# Build from the repository root:  docker build -f backend/Dockerfile -t clinichub-api .

FROM mcr.microsoft.com/dotnet/sdk:11.0 AS build
WORKDIR /src

# Restore first, from the project/props files only, so the layer is cached until dependencies change.
COPY .editorconfig ./
COPY backend/Directory.Build.props backend/Directory.Packages.props backend/
COPY backend/src/ClinicHub.Api/ClinicHub.Api.csproj backend/src/ClinicHub.Api/
RUN dotnet restore backend/src/ClinicHub.Api/ClinicHub.Api.csproj

COPY backend/src/ backend/src/
RUN dotnet publish backend/src/ClinicHub.Api/ClinicHub.Api.csproj -c Release -o /app/publish --no-restore -p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:9.0 AS runtime
WORKDIR /app
COPY --from=build /app/publish .

ENV ASPNETCORE_HTTP_PORTS=8080 \
    DOTNET_gcServer=0
EXPOSE 8080

# The base image ships a non-root "app" user (UID in $APP_UID); never run the API as root.
USER $APP_UID

# No curl/wget in the runtime image: probe readiness with bash's /dev/tcp instead of adding packages.
HEALTHCHECK --interval=15s --timeout=5s --start-period=30s --retries=5 \
  CMD ["bash", "-c", "exec 3<>/dev/tcp/127.0.0.1/8080 && printf 'GET /health/ready HTTP/1.1\r\nHost: localhost\r\nConnection: close\r\n\r\n' >&3 && head -1 <&3 | grep -q ' 200 '"]

ENTRYPOINT ["dotnet", "ClinicHub.Api.dll"]
