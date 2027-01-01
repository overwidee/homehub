FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src
COPY HomeHub.csproj ./
RUN dotnet restore HomeHub.csproj
COPY . ./
RUN dotnet publish HomeHub.csproj -c Release -o /app/publish /p:UseAppHost=false --nologo

FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS runtime
WORKDIR /app
ENV ASPNETCORE_URLS=http://+:8080 \
    HUB_DATA_DIR=/data \
    DOTNET_EnableDiagnostics=0
COPY --from=build /app/publish ./
RUN mkdir -p /data
VOLUME ["/data"]
EXPOSE 8080
ENTRYPOINT ["dotnet", "HomeHub.Hub.dll"]
