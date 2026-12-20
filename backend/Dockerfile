# Use a pinned SDK patch compatible with the feature band selected by global.json.
FROM mcr.microsoft.com/dotnet/sdk:10.0.405 AS build
WORKDIR /src
COPY global.json ./
# Restore the locked dependency graph in a layer reusable when only source files change.
COPY backend/Leave.Api.csproj backend/packages.lock.json ./backend/
RUN dotnet restore backend/Leave.Api.csproj --locked-mode
COPY backend/ ./backend/
RUN dotnet publish backend/Leave.Api.csproj --configuration Release --no-restore --output /app

# Ship only published output and the pinned ASP.NET runtime. Database setup runs at application startup,
# not while building the image.
FROM mcr.microsoft.com/dotnet/aspnet:10.0.16
WORKDIR /app
COPY --from=build /app ./
ENV ASPNETCORE_HTTP_PORTS=8080
EXPOSE 8080
# Use the non-root account provided by the runtime image.
USER $APP_UID
ENTRYPOINT ["dotnet", "Leave.Api.dll"]
