using AngleSharp.Dom;
using Bunit;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using StoryCups.Contracts.Common;
using StoryCups.Contracts.Loyalty;
using StoryCups.Shared.Pages;
using StoryCups.Shared.Services;

namespace StoryCups.UnitTests.Ui;

/// <summary>
/// Екранът на баристата, изпълнен с bUnit срещу фалшива услуга и фалшив скенер: общото за тестовете му.
/// </summary>
public abstract class BaristaScreenContext : BunitContext
{
    protected static readonly ProductDto Cappuccino = new(Guid.NewGuid(), "Cappuccino", 180, 2.60m, EarnsStamp: true);

    protected BaristaScreenContext()
    {
        Service = new FakeBaristaService(Time);
        Services.AddSingleton<IBaristaService>(Service);
        Services.AddSingleton<IQrScanner>(Scanner);
        Services.AddSingleton<TimeProvider>(Time);
    }

    protected FakeTimeProvider Time { get; } = new();

    protected FakeBaristaService Service { get; }

    protected FakeScanner Scanner { get; } = new();

    protected IRenderedComponent<Barista> ScanAndPickOneDrink()
    {
        var screen = Render<Barista>();
        Button(screen, "Сканирай код").Click();
        Assert.Contains("3 от 8 печата", screen.Markup);
        screen.Find($"button[aria-label='Добави {Cappuccino.Name}']").Click();
        return screen;
    }

    protected static IElement Button(IRenderedComponent<Barista> screen, string text) => Assert.Single(Buttons(screen, text));

    protected static List<IElement> Buttons(IRenderedComponent<Barista> screen, string text) =>
        [.. screen.FindAll("button").Where(button => button.TextContent.Contains(text, StringComparison.Ordinal))];

    protected static ClientResult<LoyaltyActionResultDto> NetworkError() =>
        ClientResult<LoyaltyActionResultDto>.Failure(ClientErrorCodes.Network, "Няма връзка със сървъра.");

    protected ClientResult<LoyaltyActionResultDto> Recorded(int stampsAdded, LoyaltyStatusDto after, int rewardsEarned = 0)
    {
        var now = Time.GetUtcNow();
        return ClientResult<LoyaltyActionResultDto>.Success(new LoyaltyActionResultDto(
            Guid.NewGuid(), LoyaltyActionTypes.Purchase, now, stampsAdded, rewardsEarned, 0, after, now.AddMinutes(5), null));
    }

    protected sealed class FakeScanner : IQrScanner
    {
        public bool HasCamera => true;

        public int Opened { get; private set; }

        /// <summary>Незавършена задача държи камерата отворена, докато тестът не я завърши.</summary>
        public Task Delay { get; set; } = Task.CompletedTask;

        public async Task<QrScanResult> ScanAsync(CancellationToken cancellationToken = default)
        {
            Opened++;
            await Delay;
            return new QrScanResult(QrScanStatus.Scanned, "код от картата на клиента");
        }
    }

    /// <summary>Записва какво изпраща екранът и връща предварително зададени отговори.</summary>
    protected sealed class FakeBaristaService(TimeProvider time) : IBaristaService
    {
        public LoyaltyStatusDto Balance { get; set; } = new(3, 0, 8);

        /// <summary>Незавършена задача задържа отговора на действието, докато тестът не я завърши.</summary>
        public Task Delay { get; set; } = Task.CompletedTask;

        public int Scans { get; private set; }

        public List<(Guid ScanSessionId, Guid IdempotencyKey)> Actions { get; } = [];

        public List<(Guid ActionId, Guid IdempotencyKey)> Reversals { get; } = [];

        public Queue<ClientResult<LoyaltyActionResultDto>> ActionResults { get; } = new();

        public Queue<ClientResult<LoyaltyActionResultDto>> ReversalResults { get; } = new();

        public Task<ClientResult<IReadOnlyList<ProductDto>>> GetProductsAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult(ClientResult<IReadOnlyList<ProductDto>>.Success([Cappuccino]));

        public Task<ClientResult<ScanSessionDto>> ScanAsync(string token, CancellationToken cancellationToken = default)
        {
            Scans++;
            return Task.FromResult(ClientResult<ScanSessionDto>.Success(
                new ScanSessionDto(Guid.NewGuid(), time.GetUtcNow().AddMinutes(2), 120, "ИП", Balance)));
        }

        public async Task<ClientResult<LoyaltyActionResultDto>> SubmitActionAsync(
            Guid scanSessionId, LoyaltyActionRequest request, Guid idempotencyKey, CancellationToken cancellationToken = default)
        {
            Actions.Add((scanSessionId, idempotencyKey));
            await Delay;
            return ActionResults.Dequeue();
        }

        public Task<ClientResult<LoyaltyActionResultDto>> ReverseAsync(
            Guid actionId, string reason, Guid idempotencyKey, CancellationToken cancellationToken = default)
        {
            Reversals.Add((actionId, idempotencyKey));
            return Task.FromResult(ReversalResults.Dequeue());
        }
    }
}
