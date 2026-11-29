using Cove.Core.Contracts;

namespace Cove.Cli;

/// <summary>What the user asked for on the command line, ready to become a <see cref="Job"/>.</summary>
/// <param name="Name">The command as typed, e.g. "convert".</param>
/// <param name="Kind">The job kind the command runs.</param>
/// <param name="Files">Full paths of the input files.</param>
/// <param name="Options">The job's options, e.g. "format" = "jpg".</param>
/// <param name="Verbose">True to print debug logs and full error details.</param>
internal sealed record CliCommand(
    string Name,
    JobKind Kind,
    IReadOnlyList<string> Files,
    IReadOnlyDictionary<string, string> Options,
    bool Verbose);
