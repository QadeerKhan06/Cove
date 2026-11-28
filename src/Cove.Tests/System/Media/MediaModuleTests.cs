using Cove.Core.Contracts;
using Cove.SystemModules.Media;
using Cove.Tests.Files.Jobs;

namespace Cove.Tests.SystemModules.Media;

public sealed class MediaModuleTests
{
    private readonly RecordingEventBus _bus = new();
    private readonly FakeMediaSessionSource _source = new();

    [Fact]
    public void HasTheFourCommandsFromTheCard()
    {
        var module = new MediaModule(_bus, () => _source);

        Assert.Equal("media", module.Id);
        Assert.Equal<string>(["play", "pause", "next", "previous"], module.Commands.Select(c => c.Name));
    }

    [Fact]
    public async Task Enable_StartsWatching_AndPublishesWhatsPlaying()
    {
        _source.SetInitial(new MediaSnapshot(new SongInfo("Song A", "Artist", null, "Spotify.exe"), IsPlaying: true));
        var module = new MediaModule(_bus, () => _source);

        await module.EnableAsync(CancellationToken.None);

        Assert.True(_source.Started);
        Assert.Contains(_bus.Events, e => e.Type == CoveEventTypes.SongChanged && e.Source == "media");
    }

    [Fact]
    public async Task WhileEnabled_CommandsReachThePlayer()
    {
        var module = new MediaModule(_bus, () => _source);
        await module.EnableAsync(CancellationToken.None);

        var result = await Command(module, "next").RunAsync(string.Empty, CancellationToken.None);

        Assert.True(result.Succeeded);
        Assert.Equal<string>(["next"], _source.Controls);
    }

    [Fact]
    public async Task Disable_ReleasesTheSource_AndCommandsStopWorking()
    {
        var module = new MediaModule(_bus, () => _source);
        await module.EnableAsync(CancellationToken.None);

        await module.DisableAsync();
        var result = await Command(module, "pause").RunAsync(string.Empty, CancellationToken.None);

        Assert.True(_source.Disposed);
        Assert.Equal(0, _source.ListenerCount);
        Assert.False(result.Succeeded);
        Assert.Empty(_source.Controls);
    }

    [Fact]
    public async Task EnableThatFails_ReleasesTheSource_AndRethrows()
    {
        var failing = new FakeMediaSessionSource { FailToStart = true };
        var module = new MediaModule(_bus, () => failing);

        await Assert.ThrowsAsync<InvalidOperationException>(() => module.EnableAsync(CancellationToken.None));

        Assert.True(failing.Disposed);
        Assert.Equal(0, failing.ListenerCount);
    }

    private static ICoveCommand Command(MediaModule module, string name) =>
        module.Commands.Single(c => c.Name == name);
}
