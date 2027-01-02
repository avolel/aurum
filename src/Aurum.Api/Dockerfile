# Build context is the repo root so the solution's project references resolve.
FROM mcr.microsoft.com/dotnet/sdk:10.0.405@sha256:20ea3ff66cb468380b277c332b64cf816a385e44179a11f43fbd9385de4b0f60 AS build
WORKDIR /src

# Restore against the project files alone, so a source-only edit reuses the cached layer.
#
# Every project Aurum.Api references has to be copied here, not just Aurum.Api itself: restore
# walks ProjectReference and fails on a .csproj that is not in the build context. The test project
# is deliberately absent — nothing in the published output needs it, and pulling it in would put
# Testcontainers and the xunit runner into the restore for a production image.
COPY src/Aurum.Api/Aurum.Api.csproj src/Aurum.Api/
COPY src/Aurum.App.Application/Aurum.App.Application.csproj src/Aurum.App.Application/
COPY src/Aurum.App.DTOs/Aurum.App.DTOs.csproj src/Aurum.App.DTOs/
COPY src/Aurum.App.Infrastructure.AI/Aurum.App.Infrastructure.AI.csproj src/Aurum.App.Infrastructure.AI/
COPY src/Aurum.App.Infrastructure.Auth/Aurum.App.Infrastructure.Auth.csproj src/Aurum.App.Infrastructure.Auth/
COPY src/Aurum.App.Infrastructure.Data/Aurum.App.Infrastructure.Data.csproj src/Aurum.App.Infrastructure.Data/
COPY src/Aurum.App.Infrastructure.Pricing/Aurum.App.Infrastructure.Pricing.csproj src/Aurum.App.Infrastructure.Pricing/
COPY src/Aurum.App.Logging/Aurum.App.Logging.csproj src/Aurum.App.Logging/
COPY src/Aurum.App.ServiceRegistration/Aurum.App.ServiceRegistration.csproj src/Aurum.App.ServiceRegistration/
COPY src/Aurum.App.SharedKernel/Aurum.App.SharedKernel.csproj src/Aurum.App.SharedKernel/
RUN dotnet restore src/Aurum.Api/Aurum.Api.csproj

COPY src/Aurum.Api/ src/Aurum.Api/
COPY src/Aurum.App.Application/ src/Aurum.App.Application/
COPY src/Aurum.App.DTOs/ src/Aurum.App.DTOs/
COPY src/Aurum.App.Infrastructure.AI/ src/Aurum.App.Infrastructure.AI/
COPY src/Aurum.App.Infrastructure.Auth/ src/Aurum.App.Infrastructure.Auth/
COPY src/Aurum.App.Infrastructure.Data/ src/Aurum.App.Infrastructure.Data/
COPY src/Aurum.App.Infrastructure.Pricing/ src/Aurum.App.Infrastructure.Pricing/
COPY src/Aurum.App.Logging/ src/Aurum.App.Logging/
COPY src/Aurum.App.ServiceRegistration/ src/Aurum.App.ServiceRegistration/
COPY src/Aurum.App.SharedKernel/ src/Aurum.App.SharedKernel/
# Infrastructure.AI's csproj copies ../../ops/prompts/*.md into the output. Without this line the
# wildcard matches nothing, publish still succeeds, and PromptTemplate.Load fails at runtime.
COPY ops/prompts/ ops/prompts/
RUN dotnet publish src/Aurum.Api/Aurum.Api.csproj -c Release -o /app/publish --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:10.0.16@sha256:482bca7e7729e4a3231f67968b91a9ae167943e8d9f1c9b3e8f4ec0216c3afeb AS final
WORKDIR /app
# wget backs the compose healthcheck; the aspnet image ships neither it nor curl.
RUN apt-get update \
    && apt-get install --no-install-recommends -y wget \
    && rm -rf /var/lib/apt/lists/*
COPY --from=build /app/publish .
USER $APP_UID
EXPOSE 8080
ENTRYPOINT ["dotnet", "Aurum.Api.dll"]
