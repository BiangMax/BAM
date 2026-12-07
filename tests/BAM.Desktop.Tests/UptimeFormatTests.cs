using BAM.Core;
using BAM.Desktop.Data;
using BAM.Desktop.ViewModels;
using Xunit;
using SymbolRegular = Wpf.Ui.Controls.SymbolRegular;

namespace BAM.Desktop.Tests;

public sealed class UptimeFormatTests
{
    [Theory]
    [InlineData(0, 0, 0, "00:00", "m")]
    [InlineData(0, 0, 7, "00:07", "m")]
    [InlineData(0, 9, 20, "09:20", "m")]
    [InlineData(0, 59, 59, "59:59", "m")]
    public void UnderOneHourShowsMinutesAndSeconds(int hours, int minutes, int seconds, string value, string unit)
        => Assert.Equal((value, unit), DashboardViewModel.FormatUptime(new TimeSpan(hours, minutes, seconds)));

    [Theory]
    [InlineData(1, 0, 0, "1:00", "h")]
    [InlineData(1, 5, 30, "1:05", "h")]
    [InlineData(12, 59, 59, "12:59", "h")]
    public void OneHourAndAboveSwitchesToHoursAndMinutes(int hours, int minutes, int seconds, string value, string unit)
        => Assert.Equal((value, unit), DashboardViewModel.FormatUptime(new TimeSpan(hours, minutes, seconds)));

    [Fact]
    public void CardWithoutSampleShowsShortDashWithoutUnit()
    {
        var card = new ScriptCardViewModel(new ScriptItem("MaaEnd", "游戏", "1.0", SymbolRegular.Apps24, Tone.Accent,
            ProcessState.Stopped, GameTaskState.Unsupported, "", "", "", ""));

        card.Update(null);

        Assert.Equal("—", card.Uptime);
        Assert.Equal(string.Empty, card.UptimeUnit);
    }

    [Fact]
    public void CardWithSampleKeepsUnitInSyncWithValue()
    {
        var card = new ScriptCardViewModel(new ScriptItem("MaaEnd", "游戏", "1.0", SymbolRegular.Apps24, Tone.Accent,
            ProcessState.Running, GameTaskState.Unsupported, "", "", "", ""));

        card.Update(new(1.2, 568, TimeSpan.FromMinutes(9) + TimeSpan.FromSeconds(20)));
        Assert.Equal(("09:20", "m"), (card.Uptime, card.UptimeUnit));

        card.Update(new(1.2, 568, TimeSpan.FromHours(1) + TimeSpan.FromMinutes(5)));
        Assert.Equal(("1:05", "h"), (card.Uptime, card.UptimeUnit));
    }
}
