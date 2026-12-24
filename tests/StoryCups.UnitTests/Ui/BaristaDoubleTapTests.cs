using Bunit;
using StoryCups.Contracts.Loyalty;

namespace StoryCups.UnitTests.Ui;

/// <summary>
/// Бързо двойно докосване на екрана на баристата. В сайта второто докосване тръгва, преди браузърът да е научил,
/// че бутонът вече е изключен, затова обработчикът трябва да го пренебрегне сам. bUnit изпраща събитието и до
/// изключен бутон, така че тестовете проверяват точно това.
/// </summary>
public sealed class BaristaDoubleTapTests : BaristaScreenContext
{
    [Fact]
    public void AddStamps_TappedTwice_SendsOneAction()
    {
        var response = new TaskCompletionSource();
        Service.Delay = response.Task;
        Service.ActionResults.Enqueue(Recorded(stampsAdded: 1, new LoyaltyStatusDto(4, 0, 8)));
        var screen = ScanAndPickOneDrink();
        var add = Button(screen, "Начисли печати");

        add.Click();
        add.Click();
        response.SetResult();

        screen.WaitForAssertion(() => Assert.Contains("+1 печат.", screen.Markup));
        Assert.Single(Service.Actions);
    }

    [Fact]
    public void AddStamps_TappedAfterALostResponse_DoesNotStartANewAction()
    {
        Service.ActionResults.Enqueue(NetworkError());
        var screen = ScanAndPickOneDrink();

        Button(screen, "Начисли печати").Click();
        Button(screen, "Начисли печати").Click();

        Assert.Single(Service.Actions);
        Assert.Contains("Няма потвърждение от сървъра.", screen.Markup);
    }

    [Fact]
    public void Retry_TappedTwice_SendsOneRequest()
    {
        Service.ActionResults.Enqueue(NetworkError());
        Service.ActionResults.Enqueue(Recorded(stampsAdded: 1, new LoyaltyStatusDto(4, 0, 8)));
        var screen = ScanAndPickOneDrink();
        Button(screen, "Начисли печати").Click();
        var response = new TaskCompletionSource();
        Service.Delay = response.Task;
        var retry = Button(screen, "Опитай отново");

        retry.Click();
        retry.Click();
        response.SetResult();

        screen.WaitForAssertion(() => Assert.Contains("+1 печат.", screen.Markup));
        Assert.Equal(2, Service.Actions.Count);
    }

    [Fact]
    public void Redeem_TappedAgainAfterTheResult_DoesNotAskForASecondReward()
    {
        Service.Balance = new LoyaltyStatusDto(3, 2, 8);
        Service.ActionResults.Enqueue(Recorded(stampsAdded: 0, new LoyaltyStatusDto(3, 1, 8)));
        var screen = ScanAndPickOneDrink();
        screen.Find("#reward-product").Change(Cappuccino.Id.ToString());

        Button(screen, "Използвай награда").Click();
        Button(screen, "Използвай награда").Click();

        Assert.Single(Service.Actions);
        Assert.Empty(screen.FindAll(".alert-danger"));
    }

    [Fact]
    public void Scan_TappedTwice_OpensTheCameraOnce()
    {
        var camera = new TaskCompletionSource();
        Scanner.Delay = camera.Task;
        var screen = Render<StoryCups.Shared.Pages.Barista>();
        var scan = Button(screen, "Сканирай код");

        scan.Click();
        scan.Click();
        camera.SetResult();

        screen.WaitForAssertion(() => Assert.Contains("3 от 8 печата", screen.Markup));
        Assert.Equal(1, Scanner.Opened);
        Assert.Equal(1, Service.Scans);
    }
}
