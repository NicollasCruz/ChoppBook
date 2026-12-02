# Imagem única (API + frontend) para hospedagem em um só serviço, como o Render.
# O Docker Compose continua usando backend/Dockerfile e frontend/Dockerfile (nginx separado).

# ---------- frontend ----------
FROM node:22-alpine AS web
WORKDIR /web
COPY frontend/package.json frontend/package-lock.json ./
RUN npm ci
COPY frontend/ ./
RUN npm run build

# ---------- backend ----------
FROM mcr.microsoft.com/dotnet/sdk:9.0 AS api
WORKDIR /src
COPY backend/ChoppBook.sln ./
COPY backend/ChoppBook.Domain/ChoppBook.Domain.csproj ChoppBook.Domain/
COPY backend/ChoppBook.Application/ChoppBook.Application.csproj ChoppBook.Application/
COPY backend/ChoppBook.Infrastructure/ChoppBook.Infrastructure.csproj ChoppBook.Infrastructure/
COPY backend/ChoppBook.Api/ChoppBook.Api.csproj ChoppBook.Api/
RUN dotnet restore ChoppBook.Api/ChoppBook.Api.csproj
COPY backend/ChoppBook.Domain/ ChoppBook.Domain/
COPY backend/ChoppBook.Application/ ChoppBook.Application/
COPY backend/ChoppBook.Infrastructure/ ChoppBook.Infrastructure/
COPY backend/ChoppBook.Api/ ChoppBook.Api/
RUN dotnet publish ChoppBook.Api/ChoppBook.Api.csproj -c Release -o /app/publish --no-restore /p:UseAppHost=false

# ---------- runtime ----------
FROM mcr.microsoft.com/dotnet/aspnet:9.0 AS runtime
WORKDIR /app
RUN mkdir -p /app/data/uploads /app/data/keys && chown -R $APP_UID /app/data
COPY --from=api /app/publish .
COPY --from=web /web/dist/frontend/browser ./wwwroot

ENV ASPNETCORE_URLS=http://+:8080 \
    Storage__UploadsPath=/app/data/uploads \
    Storage__KeysPath=/app/data/keys

USER $APP_UID
EXPOSE 8080
ENTRYPOINT ["dotnet", "ChoppBook.Api.dll"]
