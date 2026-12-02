# 11. Risks and Technical Debt: Plutus

Module-scoped items. Platform-wide risks stay in
[platform Section 11](../../../../docs/architecture/11-risks-and-technical-debt.md); the
former platform IDs are noted so older references still resolve.

| # | Item | Where | Risk / impact | Proposed severity |
|---|------|-------|---------------|-------------------|
| PLUTUS-D1 (was D7) | **No fast path to realistic local Plutus data**: data-heavy local work (signals, backtests) rides on full prod restores (large `pg_dump`s, slow dump/restore cycles); faking data is unexplored and risks diverging from real market distributions | Local development data flow | Slow iteration on data-heavy features; synthetic-data shortcuts could mislead signal/backtest tuning | Medium |
| PLUTUS-D2 (was D10, Plutus part) | *Resolved*: the signal types both signal queries return moved to `Features/Signals/Shared/`, and strategy slices share only `Features/Strategies/Shared/`. Assistants and their tools invoking other slices' handlers through `IMessageBus` with those slices' input and response types is the assistant-tool convention, not slice coupling (see [Section 5](05-building-block-view.md)) | - | - | - |
| PLUTUS-D3 (was D14) | **Dependence on free external APIs**: Universalis, OSRS Wiki prices API, Alpaca free IEX feed, XIVAPI item data from GitHub | `Features/DataLoaders` | Rate limits, terms changes or outages stop ingestion with no fallback; IEX-only volume understates real activity for stock signals | Medium |
| PLUTUS-D4 (was D16) | *Resolved*: the Shared scheduler adapter disallows concurrent runs of the same job, so Quartz never overlaps `SymbolSignalCalculateJob` runs | - | - | - |
| PLUTUS-D5 (was D19) | *Resolved*: assistant tools write filters with the kernel's `FilterExpression` and sort directions with `SortDirection.ToQueryValue()`; field names come from `nameof` on the target response or from the `MarketTradesField` enum | - | - | - |
| PLUTUS-D6 | **No way to delete a market with data**: `DELETE /api/plutus/markets/{id}` returns 409 while the market has symbols, because the cascade would cover hundreds of millions of rows in compressed trade, signal and forecast chunks in one transaction | `Features/Markets/DeleteMarket` | Retiring a market needs a manual, batched data removal (and its `Consumer:MarketMap` entry removed); automating it needs a background, batched deletion job | Low |
| PLUTUS-D7 | **Test-only virtual seams**: raw-SQL steps the EF Core in-memory provider cannot run (`time_bucket`, `time_bucket_gapfill`, `REFRESH MATERIALIZED VIEW`) are `protected internal virtual` or `internal virtual` methods that tests override, so `SymbolSignalCalculateJob`, `GetSymbolSignalHistoryHandler` and `GetSymbolTradesHandler` stay unsealed. An injected query abstraction per statement would only move the SQL, so this is accepted until integration tests (platform D11) can run the SQL | `Features/Signals/SymbolSignalCalculate`, `Features/Signals/GetSymbolSignalHistory`, `Features/Trades/GetSymbolTrades` | The SQL itself is untested, and the seams invite overriding more than the SQL | Low (accepted) |

Plutus jobs and caches also carry the platform's single-instance assumption (platform D12).
