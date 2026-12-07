# syntax=docker/dockerfile:1
# API do VittaNexo (ASP.NET Core .NET 10). Contexto de build: vittanexo/backend

# ---- build ----
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

# Restaura primeiro só com os .csproj, para reaproveitar a camada enquanto as dependências não mudam.
COPY VittaNexo.Api/VittaNexo.Api.csproj VittaNexo.Api/
COPY VittaNexo.Application/VittaNexo.Application.csproj VittaNexo.Application/
COPY VittaNexo.Domain/VittaNexo.Domain.csproj VittaNexo.Domain/
COPY VittaNexo.Infrastructure/VittaNexo.Infrastructure.csproj VittaNexo.Infrastructure/
RUN dotnet restore VittaNexo.Api/VittaNexo.Api.csproj

COPY VittaNexo.Api/ VittaNexo.Api/
COPY VittaNexo.Application/ VittaNexo.Application/
COPY VittaNexo.Domain/ VittaNexo.Domain/
COPY VittaNexo.Infrastructure/ VittaNexo.Infrastructure/
RUN dotnet publish VittaNexo.Api/VittaNexo.Api.csproj -c Release -o /app/publish --no-restore /p:UseAppHost=false

# ---- runtime ----
FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app

# Fuso horário: a regra de semana usa America/Sao_Paulo. tzdata garante a base IANA na imagem.
RUN apt-get update \
    && apt-get install -y --no-install-recommends tzdata \
    && rm -rf /var/lib/apt/lists/*

ENV ASPNETCORE_ENVIRONMENT=Production \
    ASPNETCORE_HTTP_PORTS=8080 \
    DOTNET_RUNNING_IN_CONTAINER=true

COPY --from=build /app/publish .

# Usuário sem privilégios, já definido na imagem oficial (APP_UID).
USER $APP_UID

# O Render injeta PORT; sem ela, a API escuta na 8080.
EXPOSE 8080
ENTRYPOINT ["dotnet", "VittaNexo.Api.dll"]
