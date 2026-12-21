# syntax=docker/dockerfile:1

FROM mcr.microsoft.com/dotnet/sdk:10.0.405 AS build
WORKDIR /src

COPY Directory.Build.props Directory.Packages.props ./
COPY tools/local-event-grid/LocalEventGrid.csproj tools/local-event-grid/
RUN dotnet restore tools/local-event-grid/LocalEventGrid.csproj

COPY tools/local-event-grid/ tools/local-event-grid/
RUN dotnet publish tools/local-event-grid/LocalEventGrid.csproj \
    --configuration Release \
    --no-restore \
    --output /app/publish

FROM mcr.microsoft.com/dotnet/runtime:10.0.16 AS runtime
WORKDIR /app

COPY --from=build /app/publish .

ENV MQTT_PORT=1883
ENV EVENTHUB_NAME=feeder-telemetry

EXPOSE 1883

USER $APP_UID

ENTRYPOINT ["dotnet", "LocalEventGrid.dll"]
