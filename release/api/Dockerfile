FROM mcr.microsoft.com/dotnet/sdk:11.0@sha256:d50f6bd1a60bcc7a16eb0ea542e5663a7ddba5308a35f106c53e5c4465873831 AS build
WORKDIR /src
COPY global.json Directory.Build.props dotnet-tools.json ./
RUN dotnet tool restore
COPY src/CastIronAndCursive.ServiceDefaults/ src/CastIronAndCursive.ServiceDefaults/
COPY src/CastIronAndCursive.Family/ src/CastIronAndCursive.Family/
COPY src/CastIronAndCursive.Recipes/ src/CastIronAndCursive.Recipes/
COPY src/CastIronAndCursive.Database/ src/CastIronAndCursive.Database/
COPY src/CastIronAndCursive.Web/ src/CastIronAndCursive.Web/
RUN dotnet publish src/CastIronAndCursive.Web -c Release --use-current-runtime --no-self-contained \
    -p:UseAppHost=false -p:DebugType=None -o /out
RUN dotnet ef migrations bundle --project src/CastIronAndCursive.Database \
    --configuration Release --output /out/efbundle

FROM mcr.microsoft.com/dotnet/aspnet:11.0-resolute-chiseled-composite-extra@sha256:e34d53e420ec1a75060b6b48f1c1807bb714e12563ca7ba78cbf9fdd3fd19bff
WORKDIR /app
COPY --from=build /out/ ./
ENTRYPOINT []
CMD ["dotnet", "CastIronAndCursive.Web.dll"]
