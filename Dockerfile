FROM --platform=$BUILDPLATFORM node:22-bookworm-slim AS web
WORKDIR /web
COPY web/package.json web/package-lock.json ./
RUN npm ci
COPY web/ ./
RUN npm run build

FROM --platform=$BUILDPLATFORM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY src/ src/
COPY --from=web /web/dist/ src/Stowage.Service/wwwroot/
RUN dotnet publish src/Stowage.Service -c Release -o /app -p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY --from=build /app/ ./
COPY docker/entrypoint.sh /entrypoint.sh
RUN chmod 0755 /entrypoint.sh
ENV ASPNETCORE_HTTP_PORTS=8080 STOWAGE_DATA_ROOT=/data STOWAGE_STATE_DIR=/state
EXPOSE 8080
ENTRYPOINT ["/entrypoint.sh"]
