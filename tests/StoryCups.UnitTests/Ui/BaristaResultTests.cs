using Bunit;
using StoryCups.Contracts.Loyalty;

namespace StoryCups.UnitTests.Ui;

/// <summary>
/// Резултатът след действие на баристата (ADR-014): вижда се веднага, остава на екрана и сменя главния бутон.
/// </summary>
public sealed class BaristaResultTests : BaristaScreenContext
{
    [Fact]
    public void Result_TakesTheFocus_SoItIsOnScreenWhenTheButtonIsAtTheBottom()
    {
        Service.ActionResults.Enqueue(Recorded(stampsAdded: 1, new LoyaltyStatusDto(4, 0, 8)));
        var screen = ScanAndPickOneDrink();
        var focusedAfterScan = JSInterop.VerifyFocusAsyncInvoke().Arguments[0];

        Button(screen, "Начисли печати").Click();

        // Един и същ блок с отговора взима фокуса и след сканирането, и след действието.
        var calls = JSInterop.VerifyFocusAsyncInvoke(calledTimes: 2);
        Assert.Equal(focusedAfterScan, calls[1].Arguments[0]);
        Assert.Contains("+1 печат.", screen.Find(".sc-response .is-done").TextContent);
    }

    [Fact]
    public void Result_ReplacesTheMainButton_UntilAnotherDrinkIsPicked()
    {
        Service.ActionResults.Enqueue(Recorded(stampsAdded: 1, new LoyaltyStatusDto(4, 0, 8)));
        var screen = ScanAndPickOneDrink();
        Button(screen, "Начисли печати").Click();

        Assert.Contains("Готово, следващ клиент", screen.Find(".sc-action-bar").TextContent);
        Assert.Empty(Buttons(screen, "Начисли печати"));

        screen.Find($"button[aria-label='Добави {Cappuccino.Name}']").Click();

        Assert.Contains("Начисли печати за 1 бр.", screen.Find(".sc-action-bar").TextContent);
        Assert.Single(Buttons(screen, "Готово, следващ клиент"));
    }

    [Fact]
    public void DoubleTap_DoesNotCloseTheResultBeforeItIsSeen()
    {
        Service.ActionResults.Enqueue(Recorded(stampsAdded: 1, new LoyaltyStatusDto(4, 0, 8)));
        var screen = ScanAndPickOneDrink();
        Button(screen, "Начисли печати").Click();

        // Второто докосване попада върху „Готово“, което е на същото място.
        Time.Advance(TimeSpan.FromMilliseconds(200));
        Button(screen, "Готово, следващ клиент").Click();
        Assert.Contains("+1 печат.", screen.Markup);

        Time.Advance(TimeSpan.FromMilliseconds(600));
        Button(screen, "Готово, следващ клиент").Click();
        Assert.DoesNotContain("+1 печат.", screen.Markup);
        Assert.Single(Buttons(screen, "Сканирай код"));
    }

    [Fact]
    public void NewReward_IsOnItsOwnLine_AndTheRewardFormIsBeforeTheMenu()
    {
        Service.ActionResults.Enqueue(Recorded(stampsAdded: 1, new LoyaltyStatusDto(0, 1, 8), rewardsEarned: 1));
        var screen = ScanAndPickOneDrink();

        Button(screen, "Начисли печати").Click();

        Assert.Equal("+1 печат.", screen.Find(".sc-customer-title").TextContent);
        Assert.Contains("Нова награда: 1 безплатна напитка.", screen.Markup);
        Assert.True(
            screen.Markup.IndexOf("reward-product", StringComparison.Ordinal)
            < screen.Markup.IndexOf("sc-product-list", StringComparison.Ordinal));
    }
}
