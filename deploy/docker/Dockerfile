# syntax=docker/dockerfile:1.7
# One Dockerfile for the four hosts: docker build --build-arg HOST=Api|Worker|Jobs|Migrator .
ARG SDK_IMAGE=mcr.microsoft.com/dotnet/sdk:11.0.100
ARG RUNTIME_IMAGE=mcr.microsoft.com/dotnet/aspnet:11.0.1-resolute-chiseled-extra

FROM --platform=$BUILDPLATFORM ${SDK_IMAGE} AS build
ARG TARGETARCH
ENV CI=true DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1
WORKDIR /source

# Sources are bind-mounted and the NuGet cache is a cache mount: a source change never downloads a package again,
# and nothing the build writes into the source tree reaches a layer. This stage does not know which host an image
# is for, so the four images share it: it runs once, and what the hosts have in common is compiled once. The cache
# is locked all the same: an image for another architecture is another build of this stage, and two restores
# unpacking the same new package into the cache at the same time corrupt each other.
RUN --mount=type=bind,target=/source,rw \
    --mount=type=cache,id=frappe-nuget,target=/root/.nuget/packages,sharing=locked \
    RID="linux-$([ "${TARGETARCH}" = "amd64" ] && echo x64 || echo "${TARGETARCH}")" \
    && for host in Api Worker Jobs Migrator; do \
         dotnet restore "src/Hosts/Frappe.${host}/Frappe.${host}.csproj" -p:PublishReadyToRun=true \
         && dotnet publish "src/Hosts/Frappe.${host}/Frappe.${host}.csproj" -c Release --no-restore -r "${RID}" \
              --self-contained false -p:PublishReadyToRun=true -o "/app/${host}" \
         && ln -s "Frappe.${host}" "/app/${host}/host" \
         || exit 1; \
       done

# Chiseled: no shell and no package manager. -extra adds ICU and tzdata, which localization and business time
# zones need. The image's default user is the non-root `app`.
FROM ${RUNTIME_IMAGE} AS final
ARG HOST
WORKDIR /app
COPY --from=build /app/${HOST} .
ENV ASPNETCORE_HTTP_PORTS=8080 \
    DOTNET_EnableDiagnostics=0
EXPOSE 8080
USER $APP_UID
ENTRYPOINT ["/app/host"]
