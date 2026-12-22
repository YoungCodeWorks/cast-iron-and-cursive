FROM node:24-bookworm-slim@sha256:57701ab7c5e907b8a28c043c4ae5dad66156fc2016bc05602f07d688cf2c0202 AS node
FROM mcr.microsoft.com/dotnet/sdk:11.0@sha256:d50f6bd1a60bcc7a16eb0ea542e5663a7ddba5308a35f106c53e5c4465873831 AS build
COPY --from=node /usr/local/ /usr/local/
WORKDIR /src
COPY src/client/package*.json src/client/
RUN npm ci --prefix src/client
COPY global.json Directory.Build.props ./
COPY src/CastIronAndCursive.ServiceDefaults/ src/CastIronAndCursive.ServiceDefaults/
COPY src/CastIronAndCursive.Frontend/ src/CastIronAndCursive.Frontend/
COPY src/client/ src/client/
RUN dotnet publish src/CastIronAndCursive.Frontend -c Release \
    -p:UseAppHost=false -p:DebugType=None -o /out

FROM mcr.microsoft.com/dotnet/aspnet:11.0-resolute-chiseled-composite@sha256:b24d7f092d14f1589bd63b82e671bb178df7b760114f02564d4b9aef0d4a1eb3
WORKDIR /app
COPY --from=build /out/ ./
ENTRYPOINT []
CMD ["dotnet", "CastIronAndCursive.Frontend.dll"]
