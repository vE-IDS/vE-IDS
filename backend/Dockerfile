FROM mcr.microsoft.com/dotnet/sdk:10.0 AS restore
WORKDIR /src
COPY VeIds.slnx ./
COPY src/VeIds.Api/VeIds.Api.csproj ./src/VeIds.Api/
RUN dotnet restore src/VeIds.Api/VeIds.Api.csproj

FROM restore AS dev
WORKDIR /src/src/VeIds.Api
ENV ASPNETCORE_ENVIRONMENT=Development
ENV ASPNETCORE_URLS=http://0.0.0.0:3001
ENV DOTNET_USE_POLLING_FILE_WATCHER=1
ENV DOTNET_WATCH_SUPPRESS_LAUNCH_BROWSER=1
ENV OpenApiGenerateDocuments=false
CMD ["dotnet", "watch", "run", "--no-launch-profile", "--no-restore", "--non-interactive"]

FROM restore AS build
COPY src/VeIds.Api ./src/VeIds.Api
RUN dotnet publish src/VeIds.Api/VeIds.Api.csproj -c Release -o /app/publish --no-restore -p:OpenApiGenerateDocuments=false

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app
ENV ASPNETCORE_URLS=http://0.0.0.0:3001
COPY --from=build /app/publish .
USER $APP_UID
ENTRYPOINT ["dotnet", "VeIds.Api.dll"]
