# The API image. Build from the repository root:
#   docker build -f src/SuperX.Api/Dockerfile -t superx-api .

# Build stage: the full SDK, thrown away after publishing.
# It runs on the build machine's platform and publishes for the target's, so building an arm64 image
# on an amd64 machine needs no emulation. TARGETARCH (amd64, arm64) is set by Docker.
FROM --platform=$BUILDPLATFORM mcr.microsoft.com/dotnet/sdk:10.0 AS build
ARG TARGETARCH
WORKDIR /src

# Restore from the project files only, so this layer stays cached until a dependency changes.
COPY Directory.Build.props Directory.Packages.props .editorconfig ./
COPY src/SuperX.Domain/SuperX.Domain.csproj src/SuperX.Domain/
COPY src/SuperX.Application/SuperX.Application.csproj src/SuperX.Application/
COPY src/SuperX.Infrastructure/SuperX.Infrastructure.csproj src/SuperX.Infrastructure/
COPY src/SuperX.Api/SuperX.Api.csproj src/SuperX.Api/
RUN dotnet restore src/SuperX.Api/SuperX.Api.csproj --arch $TARGETARCH

COPY src/ src/
RUN dotnet publish src/SuperX.Api/SuperX.Api.csproj --configuration Release --arch $TARGETARCH --no-restore --output /app

# Runtime stage: a "chiseled" Ubuntu image with only the .NET runtime and what it needs. No shell and
# no package manager, and it runs as a non-root user. "extra" adds ICU and time zones.
FROM mcr.microsoft.com/dotnet/aspnet:10.0-noble-chiseled-extra AS runtime
WORKDIR /app
COPY --from=build /app .

EXPOSE 8080
HEALTHCHECK --interval=10s --timeout=5s --start-period=15s --retries=3 CMD ["dotnet", "SuperX.Api.dll", "health"]
ENTRYPOINT ["dotnet", "SuperX.Api.dll"]
