
# ========================================
# TUAN 6 - DOCUMENT.WEB
# ========================================

# Giai doan 1: Build ung dung Blazor
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build

WORKDIR /source

COPY . .

RUN dotnet publish src/Document.Web/Document.Web.csproj \
    -c Release \
    -o /app/publish \
    -p:UseAppHost=false

# ========================================
# Giai doan 2: Chay website
# ========================================

FROM mcr.microsoft.com/dotnet/aspnet:10.0

WORKDIR /app

COPY --from=build /app/publish .

ENV ASPNETCORE_URLS=http://+:8080

EXPOSE 8080

ENTRYPOINT ["dotnet", "Document.Web.dll"]
