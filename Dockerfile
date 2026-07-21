FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

COPY Directory.Build.props ./
COPY RideShare.sln ./
COPY src/domain/RideShare.Domain.csproj src/domain/
COPY src/application/RideShare.Application.csproj src/application/
COPY src/infrastructure/RideShare.Infrastructure.csproj src/infrastructure/
COPY src/api/RideShare.Api.csproj src/api/

RUN dotnet restore src/api/RideShare.Api.csproj

COPY src/ ./src/
RUN dotnet publish src/api/RideShare.Api.csproj -c Release -o /app/publish /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final
WORKDIR /app
RUN apt-get update && apt-get install -y --no-install-recommends curl && rm -rf /var/lib/apt/lists/*
ENV ASPNETCORE_URLS=http://+:8080
EXPOSE 8080
COPY --from=build /app/publish .
ENTRYPOINT ["dotnet", "RideShare.Api.dll"]
