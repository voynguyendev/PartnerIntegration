FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS base
WORKDIR /app
EXPOSE 8080

FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
ARG BUILD_CONFIGURATION=Release
WORKDIR /src

COPY ["src/PartnerIntegration.Api/PartnerIntegration.Api.csproj", "src/PartnerIntegration.Api/"]
COPY ["src/PartnerIntegration.Application/PartnerIntegration.Application.csproj", "src/PartnerIntegration.Application/"]
COPY ["src/PartnerIntegration.Infrastructure/PartnerIntegration.Infrastructure.csproj", "src/PartnerIntegration.Infrastructure/"]
RUN dotnet restore "src/PartnerIntegration.Api/PartnerIntegration.Api.csproj"

COPY . .
RUN dotnet publish "src/PartnerIntegration.Api/PartnerIntegration.Api.csproj" \
    -c $BUILD_CONFIGURATION -o /app/publish --no-restore

FROM base AS final
WORKDIR /app
COPY --from=build /app/publish .
ENTRYPOINT ["dotnet", "PartnerIntegration.Api.dll"]
