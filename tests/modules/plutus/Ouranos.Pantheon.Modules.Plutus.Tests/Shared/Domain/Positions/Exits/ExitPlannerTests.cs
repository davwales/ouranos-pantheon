using Ouranos.Pantheon.Modules.Plutus.Shared.Domain.Markets;
using Ouranos.Pantheon.Modules.Plutus.Shared.Domain.Positions.Exits;
using Ouranos.Pantheon.Modules.Plutus.Shared.Domain.Strategies.Trading;

namespace Ouranos.Pantheon.Modules.Plutus.Tests.Shared.Domain.Positions.Exits;

public sealed class ExitPlannerTests
{
    private static readonly MarketRules Rules = new(new FlatTax(1m, 5_000_000m, 0.02m));
    private static readonly ExitOptions Options = new();
    private static readonly TimeSpan PastGrace = TimeSpan.FromDays(Options.GraceDays);

    [Fact]
    public void Plan_WhenPatientPriceBeatsBreakEven_ShouldSellThere()
    {
        // Arrange
        var prices = new RecentPrices(Quick: 1_010m, Market: 1_030m, Patient: 1_060m);

        // Act
        var plan = ExitPlanner.Plan(1_000m, PastGrace, prices, Rules, Options);

        // Assert
        plan.ShouldBe(
            new ExitPlan(ExitAction.Sell, SellPrice: 1_060m, CutPrice: 900m, BreakEvenPrice: 1_020m)
        );
    }

    [Fact]
    public void Plan_WhenUnderWaterButAboveTheCutPrice_ShouldHoldAtBreakEven()
    {
        // Arrange
        var prices = new RecentPrices(Quick: 930m, Market: 950m, Patient: 980m);

        // Act
        var plan = ExitPlanner.Plan(1_000m, PastGrace, prices, Rules, Options);

        // Assert
        plan.Action.ShouldBe(ExitAction.Hold);
        plan.SellPrice.ShouldBe(1_020m);
    }

    [Fact]
    public void Plan_WhenPastTheCutPriceAndGracePeriod_ShouldCutAtTheQuickPrice()
    {
        // Arrange
        var prices = new RecentPrices(Quick: 850m, Market: 899m, Patient: 950m);

        // Act
        var plan = ExitPlanner.Plan(1_000m, PastGrace, prices, Rules, Options);

        // Assert
        plan.Action.ShouldBe(ExitAction.Cut);
        plan.SellPrice.ShouldBe(850m);
    }

    [Fact]
    public void Plan_WhenPastTheCutPriceWithinTheGracePeriod_ShouldHold()
    {
        // Arrange
        var prices = new RecentPrices(Quick: 850m, Market: 899m, Patient: 950m);
        var held = PastGrace - TimeSpan.FromMinutes(1);

        // Act
        var plan = ExitPlanner.Plan(1_000m, held, prices, Rules, Options);

        // Assert
        plan.Action.ShouldBe(ExitAction.Hold);
    }

    [Fact]
    public void Plan_WhenMarketIsExactlyAtTheCutPrice_ShouldHold()
    {
        // Arrange
        var prices = new RecentPrices(Quick: 880m, Market: 900m, Patient: 950m);

        // Act
        var plan = ExitPlanner.Plan(1_000m, PastGrace, prices, Rules, Options);

        // Assert
        plan.Action.ShouldBe(ExitAction.Hold);
    }

    [Fact]
    public void Plan_WhenUntaxedMarketTradesInFractions_ShouldNotRoundThePrices()
    {
        // Arrange
        var prices = new RecentPrices(Quick: 12.10m, Market: 12.20m, Patient: 12.30m);

        // Act
        var plan = ExitPlanner.Plan(12.40m, PastGrace, prices, MarketRules.TaxFree, Options);

        // Assert
        plan.ShouldBe(
            new ExitPlan(
                ExitAction.Hold,
                SellPrice: 12.40m,
                CutPrice: 11.16m,
                BreakEvenPrice: 12.40m
            )
        );
    }

    [Fact]
    public void Plan_WhenSymbolHasNoPrice_ShouldStillReturnTheCutAndBreakEvenPrices()
    {
        // Arrange
        RecentPrices? prices = null;

        // Act
        var plan = ExitPlanner.Plan(1_000m, PastGrace, prices, Rules, Options);

        // Assert
        plan.ShouldBe(
            new ExitPlan(
                ExitAction.NoPrice,
                SellPrice: null,
                CutPrice: 900m,
                BreakEvenPrice: 1_020m
            )
        );
    }
}
