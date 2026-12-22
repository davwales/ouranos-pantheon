# 7. Deployment View

## 7.1 Deployment Artifacts

Exactly two container images are built and published (`.github/workflows/ci.yml`,
`publish` job: built on every run, pushed from `main` only; [ADR 0011](../adr/0011-container-images-on-ghcr.md)):

| Image | Base | Port | User | Health check | Source |
|-------|------|------|------|--------------|--------|
| `ghcr.io/davwales/ouranos-pantheon/gateway` | `aspnet:11.0` | 8300 | `app` | `GET /health` | `src/apps/gateway/Dockerfile` |
| `ghcr.io/davwales/ouranos-pantheon/interface` | `node:26-alpine` (Next.js standalone) | 3000 | `node` | `GET /` | `src/apps/interface/Dockerfile` |

Each `main` build is tagged `latest` and `sha-<short commit>`; the SHA tag is the rollback target. A
merge superseded before its build finishes gets no image of its own ([Section 7.4](#74-cicd)).
Both images are multi-stage and run as a non-root user. The gateway image sets
`ASPNETCORE_HTTP_PORTS=8300` itself. The gateway health check fails while `GET /health` reports
Unhealthy ([Shared module](../../src/modules/shared/docs/README.md)), so an outage of any checked
dependency, including the separate OuranosMl host, marks the container unhealthy. `.dockerignore` keeps local settings
(`appsettings.Development.json`, `.env*`), build logs and non-build folders out of the build
context.

Pushes use buildx with a registry cache (`:cache` tag) and `GITHUB_TOKEN`, so there are no registry
secrets.

## 7.2 Environment Topology

Infrastructure (PostgreSQL/TimescaleDB, RabbitMQ, Flagsmith, Loki, Grafana Alloy) is
provisioned by the separate [`ouranos-infrastructure`](https://github.com/davwales/ouranos-infrastructure)
repository as Podman Quadlets. This repository assumes those services exist and configures
connections through `appsettings.*.json`; service hostnames (e.g. the Loki sink target
`loki-gateway:3100`) come from that stack's network names. OuranosMl is not part of
that stack: it is a separate system on its own host.

For local development, `compose.dev.yaml` in this repository starts PostgreSQL/TimescaleDB, RabbitMQ
and (behind the `flagsmith` profile) Flagsmith as ordinary containers on their default ports. It
pins the same TimescaleDB version as the host and is never used for deployment
([ADR 0011](../adr/0011-container-images-on-ghcr.md)).

```mermaid
graph TB
    user(["Owner (browser)"])

    subgraph lan["Homelab LAN"]
        subgraph host["Homelab host: ouranos.local (ouranos-infrastructure Quadlets)"]
            subgraph apps["Application containers"]
                ifc["Interface container<br/>:3000"]
                gw["Gateway container<br/>:8300"]
            end

            subgraph infra["Backing services"]
                pg[("PostgreSQL +<br/>TimescaleDB")]
                mq[["RabbitMQ"]]
                fs["Flagsmith"]
                loki["Grafana Loki"]
                alloy["Grafana Alloy<br/>(OTLP receiver)"]
            end
        end

        ml["OuranosMl<br/>(separate inference host)"]
    end

    subgraph external["External APIs (internet)"]
        uni["Universalis (WSS)"]
        osrs["OSRS Wiki API"]
        alp["Alpaca IEX (WSS)"]
        xiv["XIVAPI item data<br/>(static GitHub dump)"]
        web["Recipe websites"]
    end

    user -- "loads UI" --> ifc
    user -- "REST / SSE (CORS)" --> gw

    gw --> pg
    gw --> mq
    gw --> fs
    gw -- "Serilog sink" --> loki
    gw -- "OTLP gRPC" --> alloy
    gw -- "HTTP" --> ml
    gw --> external
```

## 7.3 Configuration Surface

| Concern | Mechanism |
|---------|-----------|
| Connections (Postgres, RabbitMQ, OuranosMl, Flagsmith, Loki) | `appsettings.*.json` per environment, overridable by environment variables |
| CORS allow-list | `CorsAllowedHosts` array (policy `AllowLocalAndServer`) |
| Wolverine retry policy | `Ouranos:RabbitMq:RetryCount` (the policy is registered only when it is set): cooldown retries for unexpected exceptions, none for user errors and bugs (see [§8](08-crosscutting-concepts.md)) |
| Query defaults | `Ouranos:Query` section (`QueryOptions`: paging/sorting limits behind the common query contract) |
| Module settings | `Ouranos:<Module>` section per module (e.g. Plutus data-loader enable flags), documented in each module's README ([Section 5.3](05-building-block-view.md#53-blackboxes-modules)) |
| Feature flags | Flagsmith environments (dev at `ouranos.local:8001`), see [ADR 0012](../adr/0012-feature-flags-via-flagsmith.md) |
| Trace and metric export | `Ouranos:Observability` section (`ObservabilityOptions`): endpoint/protocol/sampling, see [ADR 0009](../adr/0009-opentelemetry-observability-via-otlp.md) |
| Frontend API base | Browser: port 8300 on the host that served the page. Server rendering: `API_BASE` at runtime (default `http://localhost:8300`; in a container, the gateway's network name). `NEXT_PUBLIC_API_BASE` / `NEXT_PUBLIC_API_HOST`, inlined at build time, override both (local development only) |

## 7.4 CI/CD

```mermaid
graph LR
    lint["lint: csharpier check +<br/>dotnet format (verify-no-changes)<br/>+ dependency audit"] --> publish["publish (push on main):<br/>GHCR images"]
    build["build:<br/>dotnet build"] --> publish
    test["test: 85% coverage<br/>+ reportgenerator"] --> publish
```

Lint, build and test run in parallel because none uses another's output; publish waits for all three.

A new push cancels the run in progress for the same PR or for `main`. A burst of merges therefore
builds and publishes once, from the newest commit, and an older run cannot overwrite a newer `latest`.
While merges keep landing before a run finishes, nothing is published until they pause.

Each job also runs the matching frontend step (`npm run lint`, `npm run build`, `npm run test`).
The lint job fails on High or Critical advisories in NuGet packages (including transitive ones) and
in the interface's runtime npm dependencies (`npm audit --omit=dev`). Jobs share a NuGet package
cache keyed on the project and central package files. Actions are pinned to commit SHAs, with the
version in a comment for Dependabot. A separate CodeQL workflow (`.github/workflows/codeql.yml`)
scans C#, TypeScript and the workflows on PRs, on `main` and weekly.
Dependabot (`.github/dependabot.yml`) opens grouped update PRs for NuGet (including local
tools), npm, GitHub Actions and Docker base images. They go through the same pipeline.
Majors are not proposed for the Node base image or for packages tied to the .NET runtime
major (EF Core, `Microsoft.Extensions.*`, Npgsql); those move by hand together with the
SDK, target framework and base images.
Minor and patch updates are set to auto-merge (`.github/workflows/dependabot-auto-merge.yml`)
and land once lint, build and test pass; majors wait for review, and so does every Quartz update
([Section 8.3](08-crosscutting-concepts.md#83-persistence)). Auto-merge is enabled with the
`AUTO_MERGE_TOKEN` Dependabot secret so those merges trigger the publish run like a manual merge.
Deployment is automatic: `podman-auto-update` on the homelab host checks for a new `latest` every
5 minutes and restarts the changed container, so a merge to `main` is live shortly after its publish
job. The timer and its rollback behaviour belong to `ouranos-infrastructure`.
