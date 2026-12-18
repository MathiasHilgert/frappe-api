# Builds the images of the four hosts together: they share the stage that compiles them, which runs once.
#
#   docker buildx bake --file deploy/docker/docker-bake.hcl --load     local images, named as Compose names them
#
# CI sets REGISTRY to share the layer cache, and PUBLISH and VERSION to push a release.

variable "REGISTRY" { default = "" }
variable "VERSION" { default = "" }
variable "PUBLISH" { default = false }
variable "WRITE_CACHE" { default = false }

group "default" {
  targets = ["host"]
}

target "host" {
  name       = host
  matrix     = { host = ["api", "worker", "jobs", "migrator"] }
  context    = "."
  dockerfile = "deploy/docker/Dockerfile"
  args       = { HOST = title(host) }
  tags       = PUBLISH ? ["${REGISTRY}/${host}:${VERSION}"] : ["frappe-${host}:latest"]
  cache-from = REGISTRY != "" ? ["type=registry,ref=${REGISTRY}/cache:${host}"] : []
  cache-to   = WRITE_CACHE ? ["type=registry,ref=${REGISTRY}/cache:${host},mode=max"] : []
  # What is inside a published image, and which commit and workflow built it.
  attest = PUBLISH ? ["type=sbom", "type=provenance,mode=max"] : []
  labels = VERSION != "" ? { "org.opencontainers.image.version" = VERSION } : {}
}
