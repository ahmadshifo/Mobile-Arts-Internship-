# syntax=docker/dockerfile:1
FROM mcr.microsoft.com/dotnet/sdk:10.0-alpine AS restore
WORKDIR /src

COPY global.json dotnet-tools.json ./
COPY src/MobiBoxLite.API/MobiBoxLite.API.csproj src/MobiBoxLite.API/
COPY src/MobiBoxLite.Infrastructure/MobiBoxLite.Infrastructure.csproj src/MobiBoxLite.Infrastructure/
COPY src/MobiBoxLite.Application/MobiBoxLite.Application.csproj src/MobiBoxLite.Application/
COPY src/MobiBoxLite.Domain/MobiBoxLite.Domain.csproj src/MobiBoxLite.Domain/
RUN dotnet restore src/MobiBoxLite.API/MobiBoxLite.API.csproj

FROM restore AS build
COPY src/ src/
RUN dotnet build src/MobiBoxLite.API/MobiBoxLite.API.csproj -c Release --no-restore

FROM build AS publish
RUN dotnet publish src/MobiBoxLite.API/MobiBoxLite.API.csproj -c Release --no-build \
    -p:UseAppHost=false -o /out/api

FROM build AS bundle
RUN dotnet tool restore --tool-manifest dotnet-tools.json \
    && dotnet ef migrations bundle --configuration Release --no-build \
        --project src/MobiBoxLite.Infrastructure --startup-project src/MobiBoxLite.API \
        --output /out/efbundle

FROM mcr.microsoft.com/dotnet/aspnet:10.0-alpine AS runtime
RUN apk add --no-cache icu-data-full icu-libs tzdata
ENV DOTNET_SYSTEM_GLOBALIZATION_INVARIANT=false
WORKDIR /app

FROM runtime AS migrator
COPY --from=bundle /out/efbundle ./efbundle
COPY src/MobiBoxLite.API/appsettings.json ./
USER $APP_UID
ENTRYPOINT ["./efbundle"]

FROM runtime AS api
RUN install -d -m 0700 -o "$APP_UID" /var/lib/mobibox/keys
COPY --from=publish /out/api/ ./
ENV ASPNETCORE_HTTP_PORTS=8080
EXPOSE 8080
USER $APP_UID
ENTRYPOINT ["dotnet", "MobiBoxLite.API.dll"]
