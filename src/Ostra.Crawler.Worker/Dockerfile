FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS base
USER $APP_UID
WORKDIR /app
EXPOSE 8080

FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
ARG BUILD_CONFIGURATION=Release
WORKDIR /src
COPY ["Directory.Build.props", "Directory.Packages.props", "./"]
COPY ["src/Ostra.Crawler.Analyzers/Ostra.Crawler.Analyzers.csproj", "src/Ostra.Crawler.Analyzers/"]
COPY ["src/Ostra.Crawler.Worker/Ostra.Crawler.Worker.csproj", "src/Ostra.Crawler.Worker/"]
COPY ["src/Ostra.Crawler.Adapters/Ostra.Crawler.Adapters.csproj", "src/Ostra.Crawler.Adapters/"]
COPY ["src/Ostra.Crawler.Core/Ostra.Crawler.Core.csproj", "src/Ostra.Crawler.Core/"]
COPY ["src/Ostra.Crawler.Hosting/Ostra.Crawler.Hosting.csproj", "src/Ostra.Crawler.Hosting/"]
RUN dotnet restore "src/Ostra.Crawler.Worker/Ostra.Crawler.Worker.csproj"
COPY . .
WORKDIR "/src/src/Ostra.Crawler.Worker"
RUN dotnet build "./Ostra.Crawler.Worker.csproj" -c $BUILD_CONFIGURATION -o /app/build

FROM build AS publish
ARG BUILD_CONFIGURATION=Release
RUN dotnet publish "./Ostra.Crawler.Worker.csproj" -c $BUILD_CONFIGURATION -o /app/publish /p:UseAppHost=false

FROM base AS final
WORKDIR /app
COPY --from=publish /app/publish .
USER root
RUN chmod -R a+rx /app/.playwright
USER $APP_UID
ENTRYPOINT ["dotnet", "Ostra.Crawler.Worker.dll"]
