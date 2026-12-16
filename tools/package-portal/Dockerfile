# RPA Package Portal. Build context: the tools/ folder (see docker-compose.yml).
FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src
COPY package-portal/src/ ./
RUN dotnet publish -c Release -o /app -nologo
# Warm the NuGet cache with the .NET Framework 4.6.2 reference assemblies, so activity packages
# build later without internet.
COPY activity-sdk/template/Package.csproj /warm/Warm.csproj
RUN mkdir -p /tmp/emptylib && dotnet restore /warm/Warm.csproj -p:PackageId=Warm -p:SdkLib=/tmp/emptylib -nologo

FROM mcr.microsoft.com/dotnet/sdk:8.0
COPY --from=build /app /app
COPY --from=build /root/.nuget/packages /root/.nuget/packages
ENV PORTAL_DATA=/data \
    PORTAL_SDK=/sdk \
    ASPNETCORE_URLS=http://+:8080 \
    DOTNET_CLI_TELEMETRY_OPTOUT=1 \
    DOTNET_NOLOGO=1
WORKDIR /app
EXPOSE 8080
HEALTHCHECK --interval=30s --timeout=5s CMD curl -fs http://localhost:8080/health || exit 1
ENTRYPOINT ["dotnet", "PackagePortal.dll"]
