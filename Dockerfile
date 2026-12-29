FROM mcr.microsoft.com/dotnet/sdk:11.0 AS build
WORKDIR /src

COPY Directory.Build.props ./
COPY Law.slnx ./
COPY src/Law.Api/Law.Api.csproj src/Law.Api/
COPY src/Law.Application/Law.Application.csproj src/Law.Application/
COPY src/Law.Domain/Law.Domain.csproj src/Law.Domain/
COPY src/Law.Infrastructure/Law.Infrastructure.csproj src/Law.Infrastructure/

RUN dotnet restore src/Law.Api/Law.Api.csproj \
    -p:AllowMissingPrunePackageData=true

COPY src/ ./src/
RUN dotnet publish src/Law.Api/Law.Api.csproj \
    -c Release \
    -o /app/publish \
    --no-restore \
    /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:11.0 AS final
WORKDIR /app

ENV ASPNETCORE_URLS=http://+:8080
ENV ASPNETCORE_ENVIRONMENT=Production

EXPOSE 8080

COPY --from=build /app/publish ./

USER $APP_UID

ENTRYPOINT ["dotnet", "Law.Api.dll"]
