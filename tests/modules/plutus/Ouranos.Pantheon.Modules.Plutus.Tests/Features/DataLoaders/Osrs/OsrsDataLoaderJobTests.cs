using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Ouranos.Pantheon.Modules.Plutus.Features.DataLoaders.Osrs;
using Ouranos.Pantheon.Modules.Plutus.Features.DataLoaders.Osrs.Models;
using Ouranos.Pantheon.Modules.Plutus.Features.DataLoaders.Shared;
using Ouranos.Pantheon.Modules.Plutus.Shared.Database;
using Ouranos.Pantheon.Modules.Plutus.Shared.Domain.DataLoaders;
using DbContextExtensions = Ouranos.Pantheon.Tests.Utils.Extensions.DbContextExtensions;

namespace Ouranos.Pantheon.Modules.Plutus.Tests.Features.DataLoaders.Osrs;

public sealed class OsrsDataLoaderJobTests
{
    private static readonly DateTimeOffset Latest = new(2026, 1, 31, 12, 0, 0, TimeSpan.Zero);

    private readonly ILogger<OsrsDataLoaderJob> _logger = Substitute.For<
        ILogger<OsrsDataLoaderJob>
    >();
    private readonly IWikiClient _wikiClient = Substitute.For<IWikiClient>();
    private readonly IQueueTradeMessages _queue = Substitute.For<IQueueTradeMessages>();
    private readonly IDbContextFactory<PlutusDbContext> _factory = Substitute.For<
        IDbContextFactory<PlutusDbContext>
    >();
    private readonly string _dbName = Guid.NewGuid().ToString();

    private OsrsDataLoaderJob CreateJob(bool isEnabled = true)
    {
        return new(
            _logger,
            _wikiClient,
            _queue,
            _factory,
            Options.Create(
                new OsrsDataLoaderOptions(
                    IsEnabled: isEnabled,
                    RefreshIntervalMinutes: 5,
                    Wiki: new OsrsWikiOptions(
                        "https://prices.runescape.wiki/api/v1/osrs/",
                        "TestAgent/1.0"
                    )
                )
            )
        );
    }

    private PlutusDbContext CreateContext()
    {
        return DbContextExtensions.Mock<PlutusDbContext>(_dbName);
    }

    private async Task SeedState(DateTimeOffset? lastProcessed = null)
    {
        await using var db = CreateContext();
        var state = new OsrsDataLoaderState
        {
            Id = OsrsDataLoaderState.SingletonId,
            LastProcessed = lastProcessed,
        };
        await db.OsrsDataLoaderStates.AddAsync(state);
        await db.SaveChangesAsync();
    }

    [Fact]
    public async Task Execute_WhenDisabled_ShouldNotFetchPrices()
    {
        // Arrange
        _factory
            .CreateDbContextAsync(Arg.Any<CancellationToken>())
            .Returns(_ => Task.FromResult(CreateContext()));
        var job = CreateJob(isEnabled: false);

        // Act
        await job.Execute(CancellationToken.None);

        // Assert
        await _wikiClient
            .DidNotReceive()
            .GetPrices(Arg.Any<DateTimeOffset?>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Execute_WhenNewTimestamp_ShouldQueueTradesAndSaveState()
    {
        // Arrange
        await SeedState(lastProcessed: null);

        _factory
            .CreateDbContextAsync(Arg.Any<CancellationToken>())
            .Returns(_ => Task.FromResult(CreateContext()));

        var timestamp = DateTimeOffset.UtcNow;
        var priceResponse = new PriceResponse(
            Data: new Dictionary<string, Price> { ["1234"] = new Price(500, 10, 450, 8) },
            Timestamp: (int)timestamp.ToUnixTimeSeconds()
        );

        _wikiClient.GetPrices(null, Arg.Any<CancellationToken>()).Returns(priceResponse);
        _wikiClient
            .GetMappings(Arg.Any<CancellationToken>())
            .Returns(
                Task.FromResult(
                    new List<Mapping>
                    {
                        new(
                            1234,
                            "Test Item",
                            "test.png",
                            "A test item",
                            true,
                            null,
                            null,
                            100,
                            1000
                        ),
                    }
                )
            );

        var job = CreateJob();

        // Act
        await job.Execute(CancellationToken.None);

        // Assert
        await _queue
            .Received()
            .QueueMessages(
                Arg.Is<IReadOnlyCollection<TradeMessage>>(msgs =>
                    msgs.Count == 2
                    && msgs.DistinctBy(t => t.TradeId).Count() == 2
                    && msgs.Any(t => t.Price == 450m && t.Volume == 8m)
                    && msgs.Any(t => t.Price == 500m && t.Volume == 10m)
                ),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task Execute_WhenPriceExceedsInt32_ShouldQueueTradeWithFullValue()
    {
        // Arrange
        await SeedState(lastProcessed: null);

        _factory
            .CreateDbContextAsync(Arg.Any<CancellationToken>())
            .Returns(_ => Task.FromResult(CreateContext()));

        var timestamp = DateTimeOffset.UtcNow;
        var priceResponse = new PriceResponse(
            Data: new Dictionary<string, Price>
            {
                ["1234"] = new Price(3_500_000_000, 10, 3_450_000_000, 8),
            },
            Timestamp: (int)timestamp.ToUnixTimeSeconds()
        );

        _wikiClient.GetPrices(null, Arg.Any<CancellationToken>()).Returns(priceResponse);
        _wikiClient
            .GetMappings(Arg.Any<CancellationToken>())
            .Returns(
                Task.FromResult(
                    new List<Mapping>
                    {
                        new(
                            1234,
                            "Test Item",
                            "test.png",
                            "A test item",
                            true,
                            2_500_000_000,
                            3_000_000_000,
                            100,
                            5_000_000_000
                        ),
                    }
                )
            );

        var job = CreateJob();

        // Act
        await job.Execute(CancellationToken.None);

        // Assert
        await _queue
            .Received()
            .QueueMessages(
                Arg.Is<IReadOnlyCollection<TradeMessage>>(msgs =>
                    msgs.Count == 2
                    && msgs.Any(t => t.Price == 3_500_000_000m)
                    && msgs.Any(t => t.Price == 3_450_000_000m)
                    && msgs.All(t =>
                        t.AdditionalFields.HighAlch == 3_000_000_000m
                        && t.AdditionalFields.LowAlch == 2_500_000_000m
                        && t.AdditionalFields.Limit == 100m
                    )
                ),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task Execute_WhenPricesAreUnchanged_ShouldFinishWithoutPublishing()
    {
        // Arrange
        await SeedState(lastProcessed: Latest);
        SetupWiki();
        var job = CreateJob();

        // Act
        await job.Execute(CancellationToken.None);

        // Assert
        await _queue
            .DidNotReceive()
            .QueueMessages(
                Arg.Any<IReadOnlyCollection<TradeMessage>>(),
                Arg.Any<CancellationToken>()
            );
        (await LoadLastProcessed()).ShouldBe(Latest);
    }

    [Fact]
    public async Task Execute_WhenIntervalsWereMissed_ShouldPublishTheLatestAndThenEachMissedOne()
    {
        // Arrange
        await SeedState(lastProcessed: Latest.AddMinutes(-15));
        SetupWiki();
        var published = CapturePublishedTrades();
        var job = CreateJob();

        // Act
        await job.Execute(CancellationToken.None);

        // Assert
        published
            .Select(t => t.Timestamp)
            .Distinct()
            .ShouldBe([Latest, Latest.AddMinutes(-10), Latest.AddMinutes(-5)]);
        published.DistinctBy(t => t.TradeId).Count().ShouldBe(published.Count);
        (await LoadLastProcessed()).ShouldBe(Latest);
    }

    [Fact]
    public async Task Execute_WhenNothingWasLoadedBefore_ShouldPublishOnlyTheLatestInterval()
    {
        // Arrange
        await SeedState(lastProcessed: null);
        SetupWiki();
        var published = CapturePublishedTrades();
        var job = CreateJob();

        // Act
        await job.Execute(CancellationToken.None);

        // Assert
        published.ShouldAllBe(t => t.Timestamp == Latest);
        (await LoadLastProcessed()).ShouldBe(Latest);
    }

    [Fact]
    public async Task Execute_WhenManyIntervalsWereMissed_ShouldLeaveTheRestToTheNextRun()
    {
        // Arrange
        await SeedState(lastProcessed: Latest.AddHours(-4));
        SetupWiki();
        var published = CapturePublishedTrades();
        var job = CreateJob();
        await job.Execute(CancellationToken.None);
        var savedAfterFirstRun = await LoadLastProcessed();

        // Act
        await job.Execute(CancellationToken.None);

        // Assert
        savedAfterFirstRun.ShouldBe(Latest.AddHours(-1));
        (await LoadLastProcessed()).ShouldBe(Latest);
        published.Select(t => t.Timestamp).Distinct().Count().ShouldBe(4 * 12);
    }

    [Fact]
    public async Task Execute_WhenDownForLongerThanAWeek_ShouldBackfillFromSevenDaysAgo()
    {
        // Arrange
        await SeedState(lastProcessed: Latest.AddDays(-30));
        SetupWiki();
        var published = CapturePublishedTrades();
        var job = CreateJob();

        // Act
        await job.Execute(CancellationToken.None);

        // Assert
        published.Min(t => t.Timestamp).ShouldBe(Latest.AddDays(-7));
    }

    [Fact]
    public async Task Execute_WhenABackfillStops_ShouldResumeAfterTheLastSavedIntervalWithTheSameIds()
    {
        // Arrange
        await SeedState(lastProcessed: Latest.AddMinutes(-15));
        SetupWiki();
        using var cts = new CancellationTokenSource();
        _wikiClient
            .GetPrices(Latest.AddMinutes(-5), Arg.Any<CancellationToken>())
            .Returns<PriceResponse>(_ =>
            {
                cts.Cancel();
                throw new OperationCanceledException(cts.Token);
            });
        var published = CapturePublishedTrades();
        await Should.ThrowAsync<OperationCanceledException>(() => CreateJob().Execute(cts.Token));
        var savedAfterFirstRun = await LoadLastProcessed();
        var firstRun = published.ToList();
        published.Clear();
        SetupWiki();

        // Act
        await CreateJob().Execute(CancellationToken.None);

        // Assert
        savedAfterFirstRun.ShouldBe(Latest.AddMinutes(-10));
        published.Select(t => t.Timestamp).Distinct().ShouldBe([Latest, Latest.AddMinutes(-5)]);
        published
            .Where(t => t.Timestamp == Latest)
            .Select(t => t.TradeId)
            .ShouldBe(firstRun.Where(t => t.Timestamp == Latest).Select(t => t.TradeId));
    }

    private void SetupWiki()
    {
        _factory
            .CreateDbContextAsync(Arg.Any<CancellationToken>())
            .Returns(_ => Task.FromResult(CreateContext()));
        _wikiClient
            .GetPrices(Arg.Any<DateTimeOffset?>(), Arg.Any<CancellationToken>())
            .Returns(call => new PriceResponse(
                new Dictionary<string, Price> { ["1234"] = new Price(500, 10, 450, 8) },
                (int)(call.Arg<DateTimeOffset?>() ?? Latest).ToUnixTimeSeconds()
            ));
        _wikiClient
            .GetMappings(Arg.Any<CancellationToken>())
            .Returns([
                new Mapping(1234, "Item", "item.png", "An item", true, null, null, 100, 1000),
            ]);
    }

    private List<TradeMessage> CapturePublishedTrades()
    {
        var published = new List<TradeMessage>();
        _queue
            .QueueMessages(
                Arg.Do<IReadOnlyCollection<TradeMessage>>(published.AddRange),
                Arg.Any<CancellationToken>()
            )
            .Returns(Task.CompletedTask);
        return published;
    }

    private async Task<DateTimeOffset?> LoadLastProcessed()
    {
        await using var db = CreateContext();
        return (await db.OsrsDataLoaderStates.SingleAsync()).LastProcessed;
    }
}
