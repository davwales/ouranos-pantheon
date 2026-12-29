using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Ouranos.Pantheon.Modules.Plutus.Migrations;

/// <inheritdoc />
public partial class AddUsualPriceRangeToSnapshots : Migration
{
    private const string TaxColumns =
        "m.taxes_flat_rate, m.taxes_flat_minimum, m.taxes_flat_maximum";

    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql(
            """
            -- The ends of the usual price range. Each leaves out the outer 5% of the sorted prices,
            -- and at least one, so a single trade never sets the range. One or two prices have no
            -- range: both functions return the lower one.
            CREATE OR REPLACE FUNCTION plutus.usual_low(sorted_prices numeric[]) RETURNS numeric
            LANGUAGE sql IMMUTABLE AS $$
                SELECT sorted_prices[
                    1 + LEAST(GREATEST(CARDINALITY(sorted_prices) / 20, 1), (CARDINALITY(sorted_prices) - 1) / 2)
                ]
            $$;

            CREATE OR REPLACE FUNCTION plutus.usual_high(sorted_prices numeric[]) RETURNS numeric
            LANGUAGE sql IMMUTABLE AS $$
                SELECT sorted_prices[
                    CARDINALITY(sorted_prices)
                        - LEAST(GREATEST(CARDINALITY(sorted_prices) / 20, 1), CARDINALITY(sorted_prices) / 2)
                ]
            $$;
            """
        );
        migrationBuilder.Sql(CreateView(withUsualRange: true));
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        // CREATE OR REPLACE VIEW can add columns but not remove them.
        migrationBuilder.Sql("DROP VIEW IF EXISTS plutus.market_trade_snapshots;");
        migrationBuilder.Sql(CreateView(withUsualRange: false));
        migrationBuilder.Sql(
            """
            DROP FUNCTION IF EXISTS plutus.usual_high(numeric[]);
            DROP FUNCTION IF EXISTS plutus.usual_low(numeric[]);
            """
        );
    }

    private static string CreateView(bool withUsualRange)
    {
        const string DayAverage = "d.total_spent / d.volume";
        const string DayAverages = $"ARRAY_AGG({DayAverage} ORDER BY {DayAverage})";

        // Sorting every day of a long history would take up to three times as long. Averages over a
        // day already dilute a single trade, so their extremes are good enough there.
        const string LongLow = $"MIN({DayAverage})";
        const string LongHigh = $"MAX({DayAverage})";

        string[] frames =
        [
            DailyFrame("OneWeek", "7 days", UsualLow(DayAverages), UsualHigh(DayAverages)),
            DailyFrame("OneMonth", "30 days", UsualLow(DayAverages), UsualHigh(DayAverages)),
            DailyFrame("SixMonths", "182 days", LongLow, LongHigh),
            DailyFrame("OneYear", "365 days", LongLow, LongHigh),
            DailyFrame("AllTime", null, LongLow, LongHigh),
            TradeFrame("FifteenMinutes", "15 minutes"),
            TradeFrame("OneHour", "1 hour"),
            TradeFrame("FourHours", "4 hours"),
            TradeFrame("OneDay", "1 day"),
        ];

        return $"""
            CREATE OR REPLACE VIEW plutus.market_trade_snapshots AS
            {string.Join("\nUNION ALL\n", frames)};
            """;

        string DailyFrame(string timeFrame, string interval, string low, string high)
        {
            var since = interval is null ? "" : $"WHERE d.bucket >= now() - INTERVAL '{interval}'";

            return $"""
                SELECT s.market_id                       AS market_id,
                       d.symbol_id                       AS symbol_id,
                       '{timeFrame}'                     AS time_frame,
                       SUM(d.total_spent)                AS total_spent,
                       MIN(d.min_price)                  AS min_price,
                       MAX(d.max_price)                  AS max_price,
                       SUM(d.volume)                     AS total_volume,
                       SUM(d.num_transactions)           AS num_transactions,
                       COALESCE(s.additional_fields_limit, SUM(d.volume)) AS "limit",
                       plutus.unit_tax(MAX(d.max_price), {TaxColumns}) AS tax
                       {UsualRangeColumns(low, high)}
                FROM plutus.trades_daily d
                JOIN plutus.symbols s ON s.id = d.symbol_id
                JOIN plutus.markets m ON m.id = s.market_id
                {since}
                GROUP BY s.market_id, d.symbol_id, s.additional_fields_limit, {TaxColumns}
                """;
        }

        string TradeFrame(string timeFrame, string interval)
        {
            var prices = withUsualRange ? ", ARRAY_AGG(t.price ORDER BY t.price) AS prices" : "";

            return $"""
                SELECT s.market_id                       AS market_id,
                       s.id                              AS symbol_id,
                       '{timeFrame}'                     AS time_frame,
                       agg.total_spent                   AS total_spent,
                       agg.min_price                     AS min_price,
                       agg.max_price                     AS max_price,
                       agg.total_volume                  AS total_volume,
                       agg.num_transactions              AS num_transactions,
                       COALESCE(s.additional_fields_limit, agg.total_volume) AS "limit",
                       plutus.unit_tax(agg.max_price, {TaxColumns}) AS tax
                       {UsualRangeColumns(UsualLow("agg.prices"), UsualHigh("agg.prices"))}
                FROM plutus.symbols s
                JOIN LATERAL (
                    SELECT SUM(t.price * t.volume) AS total_spent,
                           MIN(t.price)            AS min_price,
                           MAX(t.price)            AS max_price,
                           SUM(t.volume)           AS total_volume,
                           COUNT(*)                AS num_transactions
                           {prices}
                    FROM plutus.trades t
                    WHERE t.symbol_id = s.id
                      AND t.timestamp >= now() - INTERVAL '{interval}'
                    HAVING COUNT(*) > 0
                ) agg ON TRUE
                JOIN plutus.markets m ON m.id = s.market_id
                """;
        }

        string UsualRangeColumns(string low, string high)
        {
            return withUsualRange
                ? $"""
                    , {low} AS low_price
                    , {high} AS high_price
                    , {high} - {low} - plutus.unit_tax({high}, {TaxColumns}) AS margin
                    """
                : "";
        }
    }

    private static string UsualLow(string sortedPrices)
    {
        return $"plutus.usual_low({sortedPrices})";
    }

    private static string UsualHigh(string sortedPrices)
    {
        return $"plutus.usual_high({sortedPrices})";
    }
}
