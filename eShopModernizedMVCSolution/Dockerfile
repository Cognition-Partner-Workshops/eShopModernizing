FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src

COPY src/eShopModernized.Utilities/eShopModernized.Utilities.csproj src/eShopModernized.Utilities/
COPY src/eShopModernizedMVC/eShopModernizedMVC.csproj src/eShopModernizedMVC/
RUN dotnet restore src/eShopModernizedMVC/eShopModernizedMVC.csproj

COPY src/ src/
RUN dotnet publish src/eShopModernizedMVC/eShopModernizedMVC.csproj \
    -c Release \
    -o /app/publish \
    /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS runtime
WORKDIR /app

ENV ASPNETCORE_URLS=http://+:8080
ENV UseMockData=true
EXPOSE 8080

COPY --from=build /app/publish .
USER $APP_UID

ENTRYPOINT ["dotnet", "eShopModernizedMVC.dll"]
