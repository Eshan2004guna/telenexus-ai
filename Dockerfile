# syntax=docker/dockerfile:1
FROM node:24-bookworm-slim AS web
WORKDIR /web
COPY apps/web/package.json apps/web/package-lock.json ./
RUN npm ci --no-audit --no-fund
COPY apps/web/ ./
RUN npm run build

FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /source
COPY src/TeleNexus.Domain/TeleNexus.Domain.csproj src/TeleNexus.Domain/
COPY src/TeleNexus.Application/TeleNexus.Application.csproj src/TeleNexus.Application/
COPY src/TeleNexus.Infrastructure/TeleNexus.Infrastructure.csproj src/TeleNexus.Infrastructure/
COPY src/TeleNexus.Api/TeleNexus.Api.csproj src/TeleNexus.Api/
RUN dotnet restore src/TeleNexus.Api/TeleNexus.Api.csproj
COPY src/ ./src/
RUN dotnet publish src/TeleNexus.Api/TeleNexus.Api.csproj --no-restore -c Release -o /publish

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app
COPY --from=build /publish/ ./
COPY --from=web /web/dist/ ./wwwroot/
ENV ASPNETCORE_HTTP_PORTS=8080
EXPOSE 8080 8443
USER $APP_UID
ENTRYPOINT ["dotnet", "TeleNexus.Api.dll"]
