# Контекст сборки — корень решения (SkillProof-Backend)
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY Directory.Build.props SkillProof.slnx ./
COPY src/Domain/Domain.csproj src/Domain/
COPY src/Application/Application.csproj src/Application/
COPY src/Infrastructure/Infrastructure.csproj src/Infrastructure/
COPY src/Api/Api.csproj src/Api/
RUN dotnet restore src/Api/Api.csproj
COPY src/ src/
RUN dotnet publish src/Api/Api.csproj -c Release -o /app/publish --no-restore /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final
WORKDIR /app
# curl нужен для HEALTHCHECK в docker-compose
RUN apt-get update \
    && apt-get install -y --no-install-recommends curl \
    && apt-get clean \
    && mkdir -p /app/uploads \
    && chown -R $APP_UID /app/uploads
COPY --from=build /app/publish .
ENV ASPNETCORE_URLS=http://+:8080 \
    ASPNETCORE_ENVIRONMENT=Production \
    FileStorage__RootPath=/app/uploads
USER $APP_UID
EXPOSE 8080
ENTRYPOINT ["dotnet", "SkillProof.Api.dll"]
