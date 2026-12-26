FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /repo
COPY global.json ./
COPY src src
RUN dotnet publish src/FO3.Server -c Release -o /app && mkdir -p /data/certs

FROM mcr.microsoft.com/dotnet/aspnet:10.0-noble-chiseled
WORKDIR /app
COPY --from=build /app .
# the certificate made at the first start is kept here; the server does not run as root
COPY --from=build --chown=$APP_UID /data /data
ENV Fo3__Https__CertPem=/data/certs/server.pem
EXPOSE 443 8088 28002
ENTRYPOINT ["dotnet", "FO3.Server.dll"]
