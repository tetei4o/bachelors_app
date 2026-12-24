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
/// Картата на клиента, изпълнена с bUnit срещу фалшива услуга и часовник, който тестът движи.
/// </summary>
public sealed class CardTests : BunitContext
{
    private readonly FakeTimeProvider time = new();
    private readonly FakeCardService service = new();

    public CardTests()
    {
        Services.AddSingleton<ICustomerCardService>(service);
        Services.AddSingleton<TimeProvider>(time);
        Services.AddSingleton(new ClientUiOptions());
    }

    /// <summary>
    /// Докато „По-стари“ чака отговор, баристата записва покупка и картата зарежда историята отначало.
    /// Закъснялата страница е за предишния списък и не бива да се залепи за новия.
    /// </summary>
    [Fact]
    public void OlderPage_ArrivingAfterTheHistoryIsReloaded_DoesNotSkipARow()
    {
        service.Actions = 25;
        var card = Render<Card>();
        var olderPage = new TaskCompletionSource();
        service.OlderPageDelay = olderPage.Task;
        Older(card).Click();

        service.Actions = 26;
        service.Status = new LoyaltyStatusDto(2, 0, 8);
        time.Advance(TimeSpan.FromSeconds(5));
        card.WaitForAssertion(() => Assert.Contains("покупка 26", Rows(card)));

        olderPage.SetResult();
        card.WaitForAssertion(() => Assert.False(Older(card).HasAttribute("disabled")));
        Older(card).Click();

        card.WaitForAssertion(() => Assert.Equal(
            Enumerable.Range(1, 26).Reverse().Select(number => $"покупка {number}"), Rows(card)));
    }

    [Fact]
    public void LostConnection_HidesTheExpiredCode_AndTheCardContinuesWhenItReturns()
    {
        var card = Render<Card>();
        Assert.Equal(1, service.IssuedCodes);

        service.Offline = true;
        AdvanceSeconds(card, 61);
        card.WaitForAssertion(() => Assert.Contains("Няма връзка, кодът не може да се обнови.", card.Markup));

        service.Offline = false;
        AdvanceSeconds(card, 6);

        card.WaitForAssertion(() => Assert.Equal(2, service.IssuedCodes));
        card.WaitForAssertion(() => Assert.DoesNotContain("Няма връзка", card.Markup));
    }

    /// <summary>По една секунда, както тиктака таймерът на екрана, с изчакване на всяко изчертаване.</summary>
    private void AdvanceSeconds(IRenderedComponent<Card> card, int seconds)
    {
        for (var second = 0; second < seconds; second++)
        {
            var renders = card.RenderCount;
            time.Advance(TimeSpan.FromSeconds(1));
            card.WaitForState(() => card.RenderCount > renders);
        }
    }

    private static IElement Older(IRenderedComponent<Card> card) =>
        Assert.Single(card.FindAll("button"), button => button.TextContent.Contains("По-стари", StringComparison.Ordinal));

    private static List<string> Rows(IRenderedComponent<Card> card) =>
        [.. card.FindAll(".sc-history-note").Select(note => note.TextContent.Trim())];

    /// <summary>История с пореден номер на всяка покупка, на страници по 20 реда, както я връща сървърът.</summary>
    private sealed class FakeCardService : ICustomerCardService
    {
        private const int PageSize = 20;

        public int Actions { get; set; } = 1;

        public LoyaltyStatusDto Status { get; set; } = new(1, 0, 8);

        public bool Offline { get; set; }

        public int IssuedCodes { get; private set; }

        public Task OlderPageDelay { get; set; } = Task.CompletedTask;

        public Task<ClientResult<QrTokenResponse>> IssueQrTokenAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult(Reply(() => new QrTokenResponse($"код {++IssuedCodes}", DateTimeOffset.UnixEpoch, 60, 40)));

        public Task<ClientResult<LoyaltyStatusDto>> GetStatusAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult(Reply(() => Status));

        public async Task<ClientResult<LoyaltyHistoryDto>> GetHistoryAsync(int? before = null, CancellationToken cancellationToken = default)
        {
            var page = Reply(() => Page(before ?? Actions + 1));
            if (before is not null)
            {
                await OlderPageDelay;
            }

            return page;
        }

        private static LoyaltyHistoryDto Page(int before)
        {
            var items = Enumerable.Range(1, before - 1).Reverse().Take(PageSize)
                .Select(number => new LoyaltyHistoryItemDto(
                    Guid.NewGuid(), number, LoyaltyActionTypes.Purchase, DateTimeOffset.UnixEpoch, 1, 0, 0, $"покупка {number}", false, 0, 0))
                .ToList();
            return new LoyaltyHistoryDto(items, items[^1].Sequence > 1 ? items[^1].Sequence : null);
        }

        private ClientResult<T> Reply<T>(Func<T> value) => Offline
            ? ClientResult<T>.Failure(ClientErrorCodes.Network, "Няма връзка със сървъра.")
            : ClientResult<T>.Success(value());
    }
}
