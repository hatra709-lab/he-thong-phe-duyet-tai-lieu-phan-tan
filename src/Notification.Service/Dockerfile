# Giai đoạn 1: Build Notification.Service
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build

WORKDIR /source

COPY . .

RUN dotnet publish src/Notification.Service/Notification.Service.csproj -c Release -o /app/publish -p:UseAppHost=false

# Giai đoạn 2: Chạy Notification.Service
FROM mcr.microsoft.com/dotnet/runtime:10.0

WORKDIR /app

COPY --from=build /app/publish .

ENTRYPOINT ["dotnet", "Notification.Service.dll"]