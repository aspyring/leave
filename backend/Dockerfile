FROM mcr.microsoft.com/dotnet/sdk:10.0.405 AS build
WORKDIR /src
COPY global.json ./
COPY backend/Leave.Api.csproj backend/packages.lock.json ./backend/
RUN dotnet restore backend/Leave.Api.csproj --locked-mode
COPY backend/ ./backend/
RUN dotnet publish backend/Leave.Api.csproj --configuration Release --no-restore --output /app

FROM mcr.microsoft.com/dotnet/aspnet:10.0.16
WORKDIR /app
COPY --from=build /app ./
ENV ASPNETCORE_HTTP_PORTS=8080
EXPOSE 8080
USER $APP_UID
ENTRYPOINT ["dotnet", "Leave.Api.dll"]
