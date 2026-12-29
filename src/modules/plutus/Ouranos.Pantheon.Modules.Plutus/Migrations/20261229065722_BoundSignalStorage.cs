using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Ouranos.Pantheon.Modules.Plutus.Migrations;

/// <inheritdoc />
public partial class BoundSignalStorage : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        // Raw signals are dropped after 7 days. A refresh that reaches that far back can meet
        // dropped chunks and erase the history built from them, so it stops 2 days earlier.
        migrationBuilder.Sql(
            """
            SELECT remove_continuous_aggregate_policy('plutus.signal_history_30m', if_exists => TRUE);
            SELECT add_continuous_aggregate_policy('plutus.signal_history_30m',
                start_offset => INTERVAL '5 days',
                end_offset => INTERVAL '30 minutes',
                schedule_interval => INTERVAL '5 minutes');
            """
        );

        // The history is read per symbol and signal type. Compression only starts on chunks that
        // no refresh can touch any more.
        migrationBuilder.Sql(
            """
            ALTER MATERIALIZED VIEW plutus.signal_history_30m SET (
                timescaledb.compress,
                timescaledb.compress_segmentby = 'symbol_id, signal_type',
                timescaledb.compress_orderby = 'bucket DESC'
            );
            SELECT add_compression_policy('plutus.signal_history_30m',
                compress_after => INTERVAL '10 days');
            SELECT add_retention_policy('plutus.signal_history_30m',
                drop_after => INTERVAL '1 year');
            """
        );

        // With compression and retention both at 7 days, chunks were dropped before they were
        // ever compressed.
        migrationBuilder.Sql(
            """
            SELECT remove_compression_policy('plutus.signals', if_exists => TRUE);
            ALTER TABLE plutus.signals SET (
                timescaledb.compress,
                timescaledb.compress_segmentby = 'symbol_id',
                timescaledb.compress_orderby = 'type, computed_at DESC'
            );
            SELECT add_compression_policy('plutus.signals',
                compress_after => INTERVAL '1 day');
            """
        );
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        // Compressed chunks stay compressed: they remain readable, and decompressing months of
        // history is a heavy rewrite. The compression settings stay for the same reason.
        migrationBuilder.Sql(
            """
            SELECT remove_compression_policy('plutus.signals', if_exists => TRUE);
            SELECT add_compression_policy('plutus.signals', compress_after => INTERVAL '7 days');

            SELECT remove_retention_policy('plutus.signal_history_30m', if_exists => TRUE);
            SELECT remove_compression_policy('plutus.signal_history_30m', if_exists => TRUE);

            SELECT remove_continuous_aggregate_policy('plutus.signal_history_30m', if_exists => TRUE);
            SELECT add_continuous_aggregate_policy('plutus.signal_history_30m',
                start_offset => INTERVAL '7 days',
                end_offset => INTERVAL '30 minutes',
                schedule_interval => INTERVAL '5 minutes');
            """
        );
    }
}
