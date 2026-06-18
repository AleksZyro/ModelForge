FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src

COPY ModelForge.Api/ModelForge.Api.csproj ModelForge.Api/
RUN dotnet restore ModelForge.Api/ModelForge.Api.csproj

COPY ModelForge.Api/. ModelForge.Api/
WORKDIR /src/ModelForge.Api
RUN dotnet publish ModelForge.Api.csproj -c Release -o /app/publish /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS runtime
WORKDIR /app

COPY --from=build /app/publish .

ENV ASPNETCORE_URLS=http://+:8080
EXPOSE 8080

ENTRYPOINT ["dotnet", "ModelForge.Api.dll"]
