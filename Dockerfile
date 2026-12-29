# Один контейнер для хостинга (Railway): API + собранный фронтенд. Локально удобнее docker-compose.yml.
FROM node:24-alpine AS web
WORKDIR /app
COPY frontend/package.json frontend/package-lock.json ./
RUN npm ci
COPY frontend/index.html frontend/tsconfig.json frontend/vite.config.ts ./
COPY frontend/public public/
COPY frontend/src src/
RUN npm run build

FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY Directory.Build.props SkillProof.slnx ./
COPY src/ src/
RUN dotnet publish src/Api/Api.csproj -c Release -o /app/publish /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final
WORKDIR /app
RUN mkdir -p /app/uploads && chown -R $APP_UID /app/uploads
COPY --from=build /app/publish .
COPY --from=web /app/dist wwwroot/
ENV ASPNETCORE_ENVIRONMENT=Production \
    ASPNETCORE_FORWARDEDHEADERS_ENABLED=true \
    FileStorage__RootPath=/app/uploads
USER $APP_UID
EXPOSE 8080
# Порт и адрес сайта (для ссылок в письмах и CORS) сообщает хостинг.
# Без Jwt__SigningKey создаётся случайный ключ на время жизни контейнера: сессии продлеваются refresh-токеном из базы.
# При нескольких репликах ключ нужно задать явно, общий для всех.
CMD ["sh", "-c", "export ASPNETCORE_URLS=http://+:${PORT:-8080}; if [ -z \"$Jwt__SigningKey\" ]; then export Jwt__SigningKey=\"$(head -c 48 /dev/urandom | base64 | tr -d '\\n')\"; fi; if [ -n \"$RAILWAY_PUBLIC_DOMAIN\" ]; then export Auth__FrontendBaseUrl=https://$RAILWAY_PUBLIC_DOMAIN Cors__AllowedOrigins__0=https://$RAILWAY_PUBLIC_DOMAIN; fi; exec dotnet SkillProof.Api.dll"]
