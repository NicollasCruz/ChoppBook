# ---------- build ----------
FROM mcr.microsoft.com/dotnet/sdk:9.0 AS build
WORKDIR /src

# Restaura dependências primeiro para aproveitar o cache de camadas.
COPY ChoppBook.sln ./
COPY ChoppBook.Domain/ChoppBook.Domain.csproj ChoppBook.Domain/
COPY ChoppBook.Application/ChoppBook.Application.csproj ChoppBook.Application/
COPY ChoppBook.Infrastructure/ChoppBook.Infrastructure.csproj ChoppBook.Infrastructure/
COPY ChoppBook.Api/ChoppBook.Api.csproj ChoppBook.Api/
RUN dotnet restore ChoppBook.Api/ChoppBook.Api.csproj

COPY ChoppBook.Domain/ ChoppBook.Domain/
COPY ChoppBook.Application/ ChoppBook.Application/
COPY ChoppBook.Infrastructure/ ChoppBook.Infrastructure/
COPY ChoppBook.Api/ ChoppBook.Api/
RUN dotnet publish ChoppBook.Api/ChoppBook.Api.csproj -c Release -o /app/publish --no-restore /p:UseAppHost=false

# ---------- runtime ----------
FROM mcr.microsoft.com/dotnet/aspnet:9.0 AS runtime
WORKDIR /app

# Pastas persistentes (montadas como volume no Compose) graváveis pelo usuário sem privilégios.
RUN mkdir -p /app/data/uploads /app/data/keys && chown -R $APP_UID /app/data

COPY --from=build /app/publish .

ENV ASPNETCORE_URLS=http://+:8080 \
    Storage__UploadsPath=/app/data/uploads \
    Storage__KeysPath=/app/data/keys

USER $APP_UID
EXPOSE 8080
ENTRYPOINT ["dotnet", "ChoppBook.Api.dll"]
