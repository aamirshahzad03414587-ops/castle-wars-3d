# Castle Wars API — ASP.NET 8 + the shared simulation rules.
# Build:  docker build -t castlewars-api .
# Run:    docker run -p 8080:8080 -e PORT=8080 \
#           -e ConnectionStrings__Postgres="postgresql://user:pass@host:5432/db" \
#           -e Auth__SigningKey="<32+ random characters>" castlewars-api
# Render sets PORT itself and passes the database URL from render.yaml. Schema migrations run at start-up.

FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src
# restore first so package downloads are cached while code changes
COPY global.json ./
COPY shared/CastleWars.Simulation/CastleWars.Simulation.csproj shared/CastleWars.Simulation/Directory.Build.props shared/CastleWars.Simulation/
COPY server/CastleWars.Server/CastleWars.Server.csproj server/CastleWars.Server/
RUN dotnet restore server/CastleWars.Server/CastleWars.Server.csproj
COPY shared/CastleWars.Simulation/ shared/CastleWars.Simulation/
COPY server/CastleWars.Server/ server/CastleWars.Server/
RUN dotnet publish server/CastleWars.Server/CastleWars.Server.csproj -c Release -o /app --no-restore /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS runtime
WORKDIR /app
COPY --from=build /app ./
ENV ASPNETCORE_ENVIRONMENT=Production \
    DOTNET_RUNNING_IN_CONTAINER=true \
    DOTNET_gcServer=0 \
    PORT=8080 \
    ASPNETCORE_HTTP_PORTS=
EXPOSE 8080
# the aspnet image ships a non-root "app" user (uid 1654). Health: GET /health (Render healthCheckPath).
USER app
ENTRYPOINT ["dotnet", "CastleWars.Server.dll"]
