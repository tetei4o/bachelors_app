using Bunit;
using StoryCups.Contracts.Loyalty;

namespace StoryCups.UnitTests.Ui;

/// <summary>
/// Екранът на баристата, когато отговорът на сървъра се изгуби (ADR-007). Компонентът се изпълнява с bUnit
/// срещу фалшива услуга: тестовете следят какво вижда баристата и какво се изпраща към сървъра.
/// </summary>
public sealed class BaristaLostResponseTests : BaristaScreenContext
{
    [Fact]
    public void LostResponse_SaysThereIsNoConfirmation_AndBlocksOtherActions()
    {
        Service.ActionResults.Enqueue(NetworkError());
        var screen = ScanAndPickOneDrink();

        Button(screen, "Начисли печати").Click();

        // Отговорът е изгубен, но действието може да е записано: екранът не твърди обратното.
        Assert.Contains("Няма потвърждение от сървъра.", screen.Markup);
        Assert.Contains("Не е ясно дали действието е записано.", screen.Markup);
        Assert.DoesNotContain("НЕ е записано", screen.Markup);

        // Докато изходът е неясен, второ начисляване и „Готово“ не са възможни.
        Assert.True(Button(screen, "Начисли печати").HasAttribute("disabled"));
        Assert.True(Button(screen, "Готово, следващ клиент").HasAttribute("disabled"));
    }

    [Fact]
    public void Retry_SendsTheSameIdempotencyKey_AndShowsTheServerResult()
    {
        Service.ActionResults.Enqueue(NetworkError());
        Service.ActionResults.Enqueue(Recorded(stampsAdded: 1, new LoyaltyStatusDto(4, 0, 8)));
        var screen = ScanAndPickOneDrink();
        Button(screen, "Начисли печати").Click();

        Button(screen, "Опитай отново").Click();

        Assert.Equal(2, Service.Actions.Count);
        Assert.Equal(Service.Actions[0].IdempotencyKey, Service.Actions[1].IdempotencyKey);
        Assert.Equal(Service.Actions[0].ScanSessionId, Service.Actions[1].ScanSessionId);
        Assert.DoesNotContain("Няма потвърждение от сървъра.", screen.Markup);
        Assert.Contains("+1 печат.", screen.Markup);
        Assert.Contains("Баланс: 4 от 8 печата", screen.Markup);
    }

    [Fact]
    public void Cancel_ClosesTheSession_AndTheNewScanShowsTheServerBalance()
    {
        Service.ActionResults.Enqueue(NetworkError());
        var screen = ScanAndPickOneDrink();
        Button(screen, "Начисли печати").Click();

        // Сървърът е записал действието, но отговорът не е стигнал до екрана.
        Service.Balance = new LoyaltyStatusDto(4, 0, 8);
        Button(screen, "Откажи").Click();

        // Няма екран за избор със стария баланс, от който покупката да се начисли втори път с нов ключ.
        Assert.Empty(Buttons(screen, "Начисли печати"));
        Assert.DoesNotContain("3 от 8 печата", screen.Markup);
        Assert.Contains("Не е ясно дали действието е записано. Сканирайте кода на клиента отново", screen.Markup);
        Assert.Single(Service.Actions);

        Button(screen, "Сканирай код").Click();

        Assert.Equal(2, Service.Scans);
        Assert.Contains("4 от 8 печата", screen.Markup);
    }

    [Fact]
    public void CancelledReversal_KeepsTheActionOnScreen_SoTheUndoCanBeAskedAgain()
    {
        Service.ActionResults.Enqueue(Recorded(stampsAdded: 1, new LoyaltyStatusDto(4, 0, 8)));
        Service.ReversalResults.Enqueue(NetworkError());
        var screen = ScanAndPickOneDrink();
        Button(screen, "Начисли печати").Click();
        Button(screen, "Отмени това действие").Click();
        screen.Find("#undo-reason").Change("грешен брой");
        screen.Find("form.sc-undo").Submit();
        Assert.Contains("Няма потвърждение от сървъра.", screen.Markup);

        Button(screen, "Откажи").Click();

        Assert.Contains("Не е ясно дали отмяната е записана.", screen.Markup);
        Assert.Contains("+1 печат.", screen.Markup);
        Assert.DoesNotContain("Баланс:", screen.Markup);
        Assert.Single(Buttons(screen, "Отмени това действие"));
        Assert.Single(Service.Reversals);
    }
}
