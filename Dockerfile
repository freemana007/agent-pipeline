FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src

COPY global.json Directory.Build.props ./
COPY src/TaskList.Domain/TaskList.Domain.csproj src/TaskList.Domain/
COPY src/TaskList.Infrastructure/TaskList.Infrastructure.csproj src/TaskList.Infrastructure/
COPY src/TaskList.Api/TaskList.Api.csproj src/TaskList.Api/
RUN dotnet restore src/TaskList.Api/TaskList.Api.csproj

COPY src/ src/
RUN dotnet publish src/TaskList.Api/TaskList.Api.csproj -c Release -o /app/publish /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS runtime
WORKDIR /app
COPY --from=build /app/publish .

USER $APP_UID
ENV ASPNETCORE_URLS=http://+:8080
ENV ASPNETCORE_ENVIRONMENT=Production
ENV Database__Provider=Sqlite
ENV Database__ConnectionString="Data Source=/tmp/tasklist.db"
ENV Database__ApplyMigrationsOnStartup=true

EXPOSE 8080
ENTRYPOINT ["dotnet", "TaskList.Api.dll"]
