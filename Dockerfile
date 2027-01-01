FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /repo
COPY global.json ./
COPY src src
RUN dotnet publish src/FO3.Server -c Release -o /app && mkdir -p /data/certs /data/clientdata

FROM mcr.microsoft.com/dotnet/aspnet:10.0-noble-chiseled
WORKDIR /app
COPY --from=build /app .
# what the server answers with: files, and the pictures of the game's dead CDN
COPY responses responses
COPY externalAssets externalAssets
COPY assets assets
COPY cdn cdn
# the certificate made at the first start and the client's data are kept here; the server does not run as root
COPY --from=build --chown=$APP_UID /data /data
ENV Fo3__Https__CertPem=/data/certs/server.pem Fo3__ClientData=/data/clientdata
EXPOSE 443 8088 28002
ENTRYPOINT ["dotnet", "FO3.Server.dll"]
