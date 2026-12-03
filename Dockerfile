FROM --platform=$BUILDPLATFORM node:22-bookworm-slim AS web
WORKDIR /web
COPY web/package.json web/package-lock.json ./
RUN npm ci
COPY web/ ./
RUN npm run build

FROM --platform=$BUILDPLATFORM mcr.microsoft.com/dotnet/sdk:11.0 AS build
ARG APP_VERSION=dev
WORKDIR /src
COPY global.json ./
COPY src/ src/
COPY --from=web /web/dist/ src/Stowage.Service/wwwroot/
RUN dotnet publish src/Stowage.Service -c Release -o /app -p:UseAppHost=false \
    -p:InformationalVersion="$APP_VERSION" -p:IncludeSourceRevisionInInformationalVersion=false

FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY --from=build /app/ ./
COPY docker/entrypoint.sh /entrypoint.sh
RUN chmod 0755 /entrypoint.sh
ENV ASPNETCORE_HTTP_PORTS=8080 STOWAGE_DATA_ROOT=/data STOWAGE_STATE_DIR=/state
EXPOSE 8080
HEALTHCHECK --interval=30s --timeout=5s --start-period=60s --start-interval=5s --retries=3 \
    CMD ["bash", "-c", "exec 3<>/dev/tcp/127.0.0.1/8080 && printf 'GET /api/health HTTP/1.0\\r\\nHost: localhost\\r\\n\\r\\n' >&3 && head -n 1 <&3 | grep -q ' 200 '"]
ENTRYPOINT ["/entrypoint.sh"]
