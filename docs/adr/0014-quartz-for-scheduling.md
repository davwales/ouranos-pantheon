# ADR 0014: Quartz.NET for in-process scheduling

**Status:** accepted (supersedes [0006](0006-tickerq-for-scheduling.md))

## Context

[ADR 0006](0006-tickerq-for-scheduling.md) chose TickerQ for all recurring work. From 10.5.0
(October 2026) TickerQ is distributed under a proprietary, source-available licence: jobs do
not run without a licence certificate, and the free Community tier needs yearly
re-attestation. Every .NET 11 build (11.x) is under that licence. The last MIT release,
10.4.0, targets EF Core 10; on .NET 11 with EF Core 11 it ran the first due job after start
and then stopped scheduling. Staying on TickerQ therefore meant either a licence dependency or
staying on .NET 10.

## Decision Drivers

- Open-source licence with no runtime certificate
- Persisted, restart-safe schedules, with missed runs caught up after downtime
- Dashboard to inspect and trigger jobs
- Same database engine as everything else
- Job code lives with the module that owns it, without a scheduler dependency in modules

## Considered Options

- **Quartz.NET 4**: Apache-2.0, Postgres job store that provisions its own schema, durable
  execution history, native OpenTelemetry, official dashboard
- TickerQ 11.x under a Community licence: smallest code change, but a yearly licence and a
  certificate to deploy
- Hangfire: job-queue oriented; overlaps the Wolverine/RabbitMQ role of
  [0005](0005-wolverine-rabbitmq-for-async-pipelines.md)
- Wolverine scheduled messages: no cron schedules or dashboard

## Decision

Use **Quartz.NET** for all recurring work.

- Modules implement `IScheduledJob` (Shared.Contract) with static `Name` and
  `CronExpression` and register with `AddScheduledJob<TJob>()`. They never reference Quartz.
- The Shared module (`Infra/Scheduling/`) turns every registration into a Quartz job and
  cron trigger (UTC). A generic adapter runs each job in its own DI scope and disallows
  overlapping runs of the same job.
- The job store is Postgres. Quartz creates its `qrtz_` tables in the `scheduler` schema at
  startup; the Shared migration creates the schema and drops TickerQ's `ticker` schema.
- Stored triggers are replaced from code on startup, so a cron changed in code takes effect,
  and jobs no longer declared are pruned. When the scheduler starts, `MissedRunCatchUp` runs
  each job once whose schedule came due after its last recorded run, so a run missed during
  downtime is caught up. (Quartz's own misfire handling does not, because replacing a trigger
  recomputes its next fire time from now.)
- Execution history is kept in the database; the `scheduler` health check reads it.
- The Quartz dashboard is mapped at `/quartz`, unauthenticated per
  [0008](0008-no-authentication-single-user.md).

## Consequences

- No licence dependency, and the scheduler no longer blocks .NET upgrades
- One scheduler, one store, zero extra infrastructure, as before
- TickerQ's job history is dropped with its schema
- The dashboard is a Blazor Server app inside the gateway
- Jobs stay in-process and single-instance; Quartz clustering is available if a second
  gateway instance is ever needed
