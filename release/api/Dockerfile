FROM mcr.microsoft.com/dotnet/aspnet:11.0@sha256:7307feb1b08419ff3d001b9f0280fbc090f5ec31f8de3caddac5b460e9e284a9
WORKDIR /app
COPY . .
RUN chmod 755 /app/efbundle
USER $APP_UID
CMD ["sh", "-c", "export ASPNETCORE_HTTP_PORTS=${PORT:?} && exec dotnet CastIronAndCursive.Web.dll"]
