using Cove.Core.Contracts;

namespace Cove.SystemModules.Media;

/// <summary>
/// A command that sends one control to the current player, e.g. "next" or "pause".
/// One class, created once per control by <see cref="MediaModule"/>, so the four commands share
/// the same checks and messages.
/// </summary>
public sealed class MediaControlCommand : ICoveCommand
{
    private readonly Func<IMediaSessionSource?> _getSource;
    private readonly Func<IMediaSessionSource, Task<bool>> _control;

    /// <summary>Creates a media command.</summary>
    /// <param name="name">The word that runs it, e.g. "next".</param>
    /// <param name="aliases">Other words that run it, e.g. "skip".</param>
    /// <param name="description">One sentence for suggestions and the Voice settings list.</param>
    /// <param name="getSource">Returns the media source, or null while the media module is off.</param>
    /// <param name="control">What to ask the player, e.g. <c>source =&gt; source.NextAsync()</c>.</param>
    public MediaControlCommand(
        string name,
        IReadOnlyList<string> aliases,
        string description,
        Func<IMediaSessionSource?> getSource,
        Func<IMediaSessionSource, Task<bool>> control)
    {
        ArgumentException.ThrowIfNullOrEmpty(name);
        ArgumentNullException.ThrowIfNull(aliases);
        ArgumentNullException.ThrowIfNull(getSource);
        ArgumentNullException.ThrowIfNull(control);

        Name = name;
        Aliases = aliases;
        Description = description;
        _getSource = getSource;
        _control = control;
    }

    /// <inheritdoc />
    public string Name { get; }

    /// <inheritdoc />
    public IReadOnlyList<string> Aliases { get; }

    /// <inheritdoc />
    public string Description { get; }

    /// <inheritdoc />
    public string ArgumentHint => string.Empty;

    /// <inheritdoc />
    public IReadOnlyList<string> SpokenArguments => Array.Empty<string>();

    /// <inheritdoc />
    public async Task<CommandResult> RunAsync(string arguments, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        IMediaSessionSource? source = _getSource();
        if (source is null)
        {
            return CommandResult.Fail("Now Playing is turned off");
        }

        bool accepted = await _control(source);
        return accepted
            ? CommandResult.Ok()
            : CommandResult.Fail("Nothing is playing, or the player didn't respond");
    }
}
