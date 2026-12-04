# Этап 1: Сборка
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

# Копируем файлы проектов для восстановления пакетов (кэширование слоя)
COPY ["TimeTracker.Api/TimeTracker.Api.csproj", "TimeTracker.Api/"]
COPY ["TimeTracker.Core/TimeTracker.Core.csproj", "TimeTracker.Core/"]
COPY ["TimeTracker.Infrastructure/TimeTracker.Infrastructure.csproj", "TimeTracker.Infrastructure/"]
RUN dotnet restore "TimeTracker.Api/TimeTracker.Api.csproj"

# Копируем весь исходный код и публикуем
COPY . .
WORKDIR "/src/TimeTracker.Api"
RUN dotnet publish "TimeTracker.Api.csproj" -c Release -o /app/publish /p:UseAppHost=false

# Этап 2: Финальный легкий образ для запуска
FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final
WORKDIR /app
COPY --from=build /app/publish .

# Настраиваем порт, который слушает приложение внутри контейнера
ENV ASPNETCORE_HTTP_PORTS=8080
EXPOSE 8080

ENTRYPOINT ["dotnet", "TimeTracker.Api.dll"]