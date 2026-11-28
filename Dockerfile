FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src

COPY . .
RUN dotnet publish src/SMaRTTransfer.Web/SMaRTTransfer.Web.csproj \
    --configuration Release \
    --output /app/publish \
    /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS runtime
WORKDIR /app

COPY --from=build /app/publish .
EXPOSE 10000

ENTRYPOINT ["sh", "-c", "exec dotnet SMaRTTransfer.Web.dll --Kestrel:Endpoints:Http:Url=http://0.0.0.0:${PORT:-10000}"]
