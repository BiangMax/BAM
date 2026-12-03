using BAM.Core;
using BAM.Desktop.ViewModels;
using Xunit;

namespace BAM.Desktop.Tests;

public sealed class LaunchConfirmationTests
{
    [Theory]
    [InlineData(ProgramAction.Start, false, false)]
    [InlineData(ProgramAction.Start, true, false)]
    [InlineData(ProgramAction.StartWithEmulator, true, false)]
    [InlineData(ProgramAction.Activate, true, false)]
    [InlineData(ProgramAction.Restart, true, true)]
    [InlineData(ProgramAction.Restart, false, false)]
    public void OnlyRestartingARunningInstanceAsks(ProgramAction action, bool running, bool expected) =>
        Assert.Equal(expected, ShellViewModel.StartNeedsConfirmation(action, running));
}
