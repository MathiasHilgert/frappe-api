# syntax=docker/dockerfile:1.7
# One Dockerfile for the four hosts: docker build --build-arg HOST=Api|Worker|Jobs|Migrator .
ARG SDK_IMAGE=mcr.microsoft.com/dotnet/sdk:11.0.100
ARG RUNTIME_IMAGE=mcr.microsoft.com/dotnet/aspnet:11.0.1-resolute-chiseled-extra

FROM --platform=$BUILDPLATFORM ${SDK_IMAGE} AS build
ARG HOST
ARG TARGETARCH
ENV CI=true DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1
WORKDIR /source

# Sources are bind-mounted and the NuGet cache is a cache mount: a source change never downloads a package again,
# and nothing the build writes into the source tree reaches a layer. The four hosts build at once and share that
# cache, so it is locked: two restores unpacking the same new package into it at the same time corrupt each other.
RUN --mount=type=bind,target=/source,rw \
    --mount=type=cache,id=frappe-nuget,target=/root/.nuget/packages,sharing=locked \
    test -n "${HOST}" \
    && RID="linux-$([ "${TARGETARCH}" = "amd64" ] && echo x64 || echo "${TARGETARCH}")" \
    && dotnet restore "src/Hosts/Frappe.${HOST}/Frappe.${HOST}.csproj" -p:PublishReadyToRun=true \
    && dotnet publish "src/Hosts/Frappe.${HOST}/Frappe.${HOST}.csproj" -c Release --no-restore -r "${RID}" \
         --self-contained false -p:PublishReadyToRun=true -o /app \
    && ln -s "Frappe.${HOST}" /app/host

# Chiseled: no shell and no package manager. -extra adds ICU and tzdata, which localization and business time
# zones need. The image's default user is the non-root `app`.
FROM ${RUNTIME_IMAGE} AS final
WORKDIR /app
COPY --from=build /app .
ENV ASPNETCORE_HTTP_PORTS=8080 \
    DOTNET_EnableDiagnostics=0
EXPOSE 8080
USER $APP_UID
ENTRYPOINT ["/app/host"]
