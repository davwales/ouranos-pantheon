using Ouranos.Pantheon.Modules.Plutus.Shared.Database.Querying;
using Ouranos.Pantheon.Modules.Plutus.Shared.Domain.Forecasts;
using Ouranos.Pantheon.Modules.Plutus.Shared.Domain.Markets;
using Ouranos.Pantheon.Modules.Plutus.Shared.Domain.Symbols;
using Ouranos.Pantheon.Modules.Shared.Contract.Domain;
using Ouranos.Pantheon.Tests.Utils.Extensions;

namespace Ouranos.Pantheon.Modules.Plutus.Tests.Shared.Database.Querying;

public sealed class ForecastQueriesTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 2, 9, 30, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset Today = new(2026, 12, 2, 0, 0, 0, TimeSpan.Zero);
    private static readonly ForecastingOptions Options = new() { NumPredictions = 7 };

    private readonly Id<Market> _marketId = NewId<Market>();

    [Fact]
    public void WhereCurrentPerSymbol_WhenSymbolHasSeveralForecasts_ShouldKeepOnlyTheLatest()
    {
        // Arrange
        var symbolId = NewId<Symbol>();
        var latest = CreateForecast(symbolId, Today);
        var forecasts = new[] { CreateForecast(symbolId, Today.AddDays(-1)), latest };

        // Act
        var current = forecasts.AsQueryable().WhereCurrentPerSymbol(Options, Now).ToList();

        // Assert
        current.ShouldBe([latest]);
    }

    [Fact]
    public void WhereCurrentPerSymbol_WhenLatestForecastStillPredictsToday_ShouldKeepIt()
    {
        // Arrange
        var lastDayIsToday = CreateForecast(NewId<Symbol>(), Today.AddDays(-6));

        // Act
        var current = new[] { lastDayIsToday }
            .AsQueryable()
            .WhereCurrentPerSymbol(Options, Now)
            .ToList();

        // Assert
        current.ShouldBe([lastDayIsToday]);
    }

    [Fact]
    public void WhereCurrentPerSymbol_WhenEveryPredictedDayHasPassed_ShouldDropTheSymbol()
    {
        // Arrange
        var fresh = CreateForecast(NewId<Symbol>(), Today);
        var lastDayWasYesterday = CreateForecast(NewId<Symbol>(), Today.AddDays(-7));

        // Act
        var current = new[] { fresh, lastDayWasYesterday }
            .AsQueryable()
            .WhereCurrentPerSymbol(Options, Now)
            .ToList();

        // Assert
        current.ShouldBe([fresh]);
    }

    [Fact]
    public void WhereCurrentPerSymbol_WhenHorizonIsShorter_ShouldUseTheConfiguredHorizon()
    {
        // Arrange
        var twoDaysOld = CreateForecast(NewId<Symbol>(), Today.AddDays(-2));

        // Act
        var current = new[] { twoDaysOld }
            .AsQueryable()
            .WhereCurrentPerSymbol(Options with { NumPredictions = 2 }, Now)
            .ToList();

        // Assert
        current.ShouldBeEmpty();
    }

    private Forecast CreateForecast(Id<Symbol> symbolId, DateTimeOffset generatedAt)
    {
        return Forecast
            .Create(
                NewId<Forecast>(),
                _marketId,
                symbolId,
                new ForecastPoint(100m, 90m, 110m, 500m),
                [new ForecastPoint(105m, 95m, 115m, 520m)]
            )
            .WithCreatedAt(generatedAt);
    }

    private static Id<T> NewId<T>()
    {
        return new Id<T>(Guid.NewGuid().ToString());
    }
}
