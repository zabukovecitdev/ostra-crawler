FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS base
USER $APP_UID
WORKDIR /app

FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
ARG BUILD_CONFIGURATION=Release
WORKDIR /src
COPY ["Directory.Build.props", "Directory.Packages.props", "./"]
COPY ["src/Ostra.Crawler.Analyzers/Ostra.Crawler.Analyzers.csproj", "src/Ostra.Crawler.Analyzers/"]
COPY ["src/Ostra.Crawler.Migrations/Ostra.Crawler.Migrations.csproj", "src/Ostra.Crawler.Migrations/"]
RUN dotnet restore "src/Ostra.Crawler.Migrations/Ostra.Crawler.Migrations.csproj"
COPY . .
WORKDIR "/src/src/Ostra.Crawler.Migrations"
RUN dotnet build "./Ostra.Crawler.Migrations.csproj" -c $BUILD_CONFIGURATION -o /app/build

FROM build AS publish
ARG BUILD_CONFIGURATION=Release
WORKDIR "/src/src/Ostra.Crawler.Migrations"
RUN dotnet publish "./Ostra.Crawler.Migrations.csproj" -c $BUILD_CONFIGURATION -o /app/publish /p:UseAppHost=false

FROM base AS final
WORKDIR /app
COPY --from=publish /app/publish .
ENTRYPOINT ["dotnet", "Ostra.Crawler.Migrations.dll"]
