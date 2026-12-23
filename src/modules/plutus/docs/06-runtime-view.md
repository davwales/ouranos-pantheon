# 6. Runtime View: Plutus

Plutus scenarios built on the platform patterns in
[platform Section 6](../../../../docs/architecture/06-runtime-view.md). The backtest and
optimization scenario is large enough to have its own file:
[Backtest and Optimization](runtime/backtest-optimization.md).

## 6.1 Real-Time Trade Ingestion

*The continuous pipeline that turns external market events into queryable aggregates.*

```mermaid
sequenceDiagram
    autonumber
    participant U as Universalis / Alpaca (WSS)
    participant L as Listener (Ffxiv / Stocks)
    participant W as WebSocketWorker (hosted service)
    participant X as RabbitMQ exchange plutus.trade
    participant C as TradeConsumer
    participant DB as TimescaleDB

    U ->> L: trade event (BSON / JSON)
    L ->> W: normalized TradeMessage
    W ->> X: publish TradeMessage
    X ->> C: deliver (queue plutus.trade.ingest)
    alt trade already stored
        C -->> X: ack (skip duplicate)
    else new trade
        C ->> DB: upsert symbol, insert trade
        C -->> X: ack (or dead-letter on failure)
    end
```

Trades missed while a WebSocket is disconnected are not replayed. The OSRS variant replaces
steps 1–2 with `OsrsDataLoaderJob`, which polls half a minute after each 5-minute interval. It
publishes the latest interval first and then, oldest first, up to 36 of the ones it missed since
`OsrsDataLoaderState.LastProcessed`, going back at most 7 days. The next run continues from there,
so a long backfill does not flood the queue it shares with the other feeds. Trade ids are
derived from the item, side and interval, so an interval published twice is stored once.

Continuous aggregates keep market views query-ready without query-time aggregation.

## 6.2 Signal Calculation and Forecasting

*Every five minutes, computed signals refresh the analytical surface.*

```mermaid
sequenceDiagram
    autonumber
    participant T as Quartz
    participant J as SymbolSignalCalculateJob
    participant SC as Signal computers
    participant DB as TimescaleDB

    T ->> J: tick (every 5 min)
    J ->> DB: load market snapshots, taxes, symbols
    J ->> SC: compute (RSI, Bollinger, MAC, Volume Anomaly, ...)
    J ->> DB: persist signals (hypertable)
    J ->> DB: refresh materialized view plutus.latest_signals
```

The daily `ForecastGenerator` job calls OuranosMl (`POST /plutus/forecast`, through Plutus's own
`ForecastModelClient`) in batches for
markets with forecasting enabled and persists a `ForecastRun` with its `Forecast` and
`ForecastRecord` rows. No job evaluates forecasts: efficacy is computed on request by
joining forecast records to realized daily prices.

Day one of a forecast is the UTC day it was generated. Every read (the forecast endpoints and,
through them, the assistant tools) goes through `ForecastQueries.WhereCurrentPerSymbol`: the
latest forecast per symbol, dropped once `Forecasting:NumPredictions` days have passed since it
was generated, and returned with its generation time so clients can show its age. Quartz fires
a run missed while the host was down only once, so the job logs a warning when the previous run is
older than yesterday's.

A run forecasts only the symbols without a forecast from the current UTC day, so running the job
again (from the dashboard, or by the startup catch-up) adds no duplicates. A batch the model
fails on is logged and skipped while the remaining batches are still saved; the run then ends as
failed, and the next run on that day fills in the symbols it left out.

A symbol needs trades on all but three of the last `Forecasting:HistoryDays` days, including the
latest; a day without trades repeats the day before it, so an ingestion outage does not stop
forecasting. A run that produces nothing although earlier days have forecasts ends as failed.

The job sends `Forecasting:ModelName` as the request's `model`, so the recorded run always names
the model that produced it. The default, `plutus-forecasting-v2`, predicts each of the next seven
days directly from the last 30 daily points, so `NumPredictions` cannot exceed seven with it.
OuranosMl still serves `plutus-forecasting-v1` (an LSTM roll-out without a horizon limit) for
comparison or rollback.

Forecasts are ranked by their path return: the after-tax return from buying at day one's
predicted price and selling at day seven's. The margin against the latest price is kept per day, but it mostly ranks
noise that reverts the next day, and nobody can still buy at that price. Rankings (the forecasts
page and `get_forecast_leaders`) pass `movingOnly`, which leaves out forecasts whose day one to
day seven move is below `Forecasting:MinimumPathMove`; symbol lookups do not.

## 6.3 Symbol Analyst

The Symbol Analyst (context `{ marketId, symbolId, timeFrame }`) follows the platform's
module-assistant flow, but instead of reading the store directly it invokes the module's
existing query handlers through `IMessageBus`, each invocation in its own scope with its own
`PlutusDbContext`, so the model sees exactly the numbers the symbol page shows.

The prompt is a deliberately lean headline that costs only the symbol, market and today's
summary (`GetDailySymbolSummary`) queries: the symbol's facts, tax, whether forecasting is
disabled, the time frame the user is viewing, and today's average, low, high and volume.
Everything heavier is loaded only when the model asks for it through a tool:

- the latest trade with the after-tax price summary and chart buckets for any time frame
  (merged down to `AssistantTools:ChartPoints` rows, default 8)
- every signal with a three-point weekly trend
- the 7-day forecast with its error
- up to `AssistantTools:MaxPositions` positions (default 10) with truncated notes
- another symbol's summary, found through the same `find_symbols` and `get_symbol` tools the
  Market Analyst uses

The prompt build rejects a symbol outside the context's market, so tools can trust the
context's market. The composed system prompt is cached in memory per market, symbol and time
frame (`Ouranos:Plutus:SymbolAnalyst:ContextCacheMinutes`, default 5), so follow-up turns
send a byte-identical prompt and the inference server restores its cached prompt state
instead of re-processing the whole context.

## 6.4 Market Analyst

The Market Analyst (context `{ marketId, timeFrame, view? }`) is page-scoped. After loading
the market it invokes the market overview handler and, on the Explorer, the market trades
handler with the Explorer's own filter, sort and page (capped at `MaxViewRows`), so it sees
exactly the rows the user sees. The market landing page sends no view.

Its tools return typed JSON: they screen the whole market with typed conditions (validated
and normalized before they reach the filter syntax), rank symbols by signal score or
forecast path return, look up one symbol by an id those lists return, and summarize the activity
heatmap. On the Explorer, `set_explorer_view` returns the validated conditions as an action,
once per reply, that the page shows as a card and turns into its table filter when the user
applies it. The composed prompt is cached per market, time frame and view.

## 6.5 Position Exits

`GET /api/plutus/positions/exits` tells the user how to get out of every position they hold: each
Bought buy, less the units its linked sells have Sold. A pending sell does not reduce the held
quantity; it is returned next to the suggested price so the user can reprice it.

Prices are volume-weighted percentiles of the symbol's trades over `Exits:LookbackHours`, or
`Exits:ThinLookbackHours` when there are fewer than `Exits:MinTrades`. `ExitPlanner` picks one
action per position:

| Action | When | Suggested price |
|--------|------|-----------------|
| `Cut` | The median is below the cut price (`Exits:StopLoss` under cost) and the position is at least `Exits:GraceDays` old | 25th percentile, which clears quickly |
| `Sell` | The patient price (`Exits:SellPercentile`) recovers the cost after tax | The patient price |
| `Hold` | Neither of the above | Break-even after tax |
| `NoPrice` | Too few recent trades | None |

The defaults (10% after 7 days) are a judgement call, not a proven edge. In replays over recorded
prices every stop-loss lowered the average profit per simulated flip, tight ones without a grace
period most, because they sold ordinary price swings at a loss. With these defaults the profit per
day held stayed about the same, since the money is freed sooner, and symbols that had fallen 10% in a
month usually kept falling. The response is computed on request and not cached.
