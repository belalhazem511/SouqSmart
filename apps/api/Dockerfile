# syntax=docker/dockerfile:1
# Build context is apps/api: docker build -f apps/api/Dockerfile apps/api

FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

# Restore first, as a separate layer, so package restore is cached independently of source edits.
COPY global.json Directory.Build.props SouqSmart.slnx ./
COPY src/Core/SouqSmart.Domain/SouqSmart.Domain.csproj src/Core/SouqSmart.Domain/
COPY src/Core/SouqSmart.Application/SouqSmart.Application.csproj src/Core/SouqSmart.Application/
COPY src/Infrastructure/SouqSmart.Infrastructure/SouqSmart.Infrastructure.csproj src/Infrastructure/SouqSmart.Infrastructure/
COPY src/Presentation/SouqSmart.API/SouqSmart.API.csproj src/Presentation/SouqSmart.API/
COPY tests/SouqSmart.Tests/SouqSmart.Tests.csproj tests/SouqSmart.Tests/

RUN dotnet restore src/Presentation/SouqSmart.API/SouqSmart.API.csproj

COPY . .

RUN dotnet publish src/Presentation/SouqSmart.API/SouqSmart.API.csproj \
    -c Release \
    -o /app/publish \
    --no-restore \
    /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app

# curl is required by the HEALTHCHECK below; the base image does not ship it.
RUN apt-get update \
    && apt-get install -y --no-install-recommends curl \
    && rm -rf /var/lib/apt/lists/*

RUN mkdir -p /app/logs && chown -R app:app /app

ENV ASPNETCORE_ENVIRONMENT=Production \
    ASPNETCORE_URLS=http://+:4000 \
    PORT=4000 \
    DOTNET_RUNNING_IN_CONTAINER=true

EXPOSE 4000

COPY --from=build --chown=app:app /app/publish .

USER app

HEALTHCHECK --interval=30s --timeout=3s --start-period=20s --retries=3 \
    CMD curl -fsS http://127.0.0.1:4000/api/v1/health || exit 1

ENTRYPOINT ["dotnet", "SouqSmart.API.dll"]
