using Cove.SystemModules.Media;

namespace Cove.Tests.SystemModules.Media;

public sealed class MediaControlCommandTests
{
    private readonly FakeMediaSessionSource _source = new();

    [Fact]
    public async Task Run_SendsTheControl_AndSucceeds()
    {
        var command = NextCommand(() => _source);

        var result = await command.RunAsync(string.Empty, CancellationToken.None);

        Assert.True(result.Succeeded);
        Assert.Equal<string>(["next"], _source.Controls);
    }

    [Fact]
    public async Task Run_WhenThePlayerDoesNotRespond_FailsWithAPlainMessage()
    {
        _source.ControlsSucceed = false;
        var command = NextCommand(() => _source);

        var result = await command.RunAsync(string.Empty, CancellationToken.None);

        Assert.False(result.Succeeded);
        Assert.False(string.IsNullOrEmpty(result.Message));
    }

    [Fact]
    public async Task Run_WhileTheModuleIsOff_FailsWithoutSendingAnything()
    {
        var command = NextCommand(() => null);

        var result = await command.RunAsync(string.Empty, CancellationToken.None);

        Assert.False(result.Succeeded);
        Assert.Empty(_source.Controls);
    }

    [Fact]
    public void TakesNoArguments()
    {
        var command = NextCommand(() => _source);

        Assert.Equal(string.Empty, command.ArgumentHint);
        Assert.Empty(command.SpokenArguments);
    }

    private static MediaControlCommand NextCommand(Func<IMediaSessionSource?> getSource) =>
        new("next", ["skip"], "Skip to the next song.", getSource, s => s.NextAsync());
}
