
# Этап 1. Восстановление зависимостей
FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build

WORKDIR /src

COPY FitnessClub.Web/FitnessClub.Web.csproj FitnessClub.Web/

RUN dotnet restore FitnessClub.Web/FitnessClub.Web.csproj

# Этап 2. Сборка приложения
COPY FitnessClub.Web/ FitnessClub.Web/

WORKDIR /src/FitnessClub.Web

RUN dotnet publish FitnessClub.Web.csproj \
    -c Release \
    -o /app/publish \
    --no-restore

# Этап 3. Запуск приложения
FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS final

WORKDIR /app

COPY --from=build /app/publish .

ENV ASPNETCORE_HTTP_PORTS=8080
ENV ASPNETCORE_ENVIRONMENT=Production

EXPOSE 8080

ENTRYPOINT ["dotnet", "FitnessClub.Web.dll"]
