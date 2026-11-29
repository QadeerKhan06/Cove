using System.IO;
using Cove.Core.Contracts;
using Cove.Files.Convert;

namespace Cove.Cli;

/// <summary>Turns the command-line words into a <see cref="CliCommand"/>.</summary>
internal static class CliArguments
{
    /// <summary>The commands, matching the job kinds in the Files panel.</summary>
    public static readonly IReadOnlyDictionary<string, JobKind> Commands =
        new Dictionary<string, JobKind>(StringComparer.OrdinalIgnoreCase)
        {
            ["convert"] = JobKind.Convert,
            ["compress"] = JobKind.Compress,
            ["upload"] = JobKind.Upload,
            ["text"] = JobKind.CopyText,
        };

    // Friendly flags for the convert options. Anything else can be passed with --option key=value.
    private static readonly Dictionary<string, string> OptionFlags = new(StringComparer.OrdinalIgnoreCase)
    {
        ["--to"] = ConvertOptions.FormatKey,
        ["--quality"] = ConvertOptions.QualityKey,
        ["--max-width"] = ConvertOptions.MaxWidthKey,
        ["--max-height"] = ConvertOptions.MaxHeightKey,
    };

    /// <summary>Reads the arguments after the program name.</summary>
    /// <exception cref="ArgumentException">The arguments are wrong; the message says how.</exception>
    public static CliCommand Parse(IReadOnlyList<string> args)
    {
        if (args.Count == 0 || !Commands.TryGetValue(args[0], out JobKind kind))
        {
            throw new ArgumentException(args.Count == 0 ? "Give a command." : $"Unknown command '{args[0]}'.");
        }

        var files = new List<string>();
        var options = new Dictionary<string, string>(StringComparer.Ordinal);
        bool verbose = false;
        for (int i = 1; i < args.Count; i++)
        {
            string arg = args[i];
            if (arg is "--verbose" or "-v")
            {
                verbose = true;
            }
            else if (OptionFlags.TryGetValue(arg, out string? key))
            {
                options[key] = ValueAfter(args, ref i);
            }
            else if (arg == "--option")
            {
                AddKeyValue(options, ValueAfter(args, ref i));
            }
            else if (arg.StartsWith('-'))
            {
                throw new ArgumentException($"Unknown option '{arg}'.");
            }
            else
            {
                files.Add(Path.GetFullPath(arg));
            }
        }

        if (files.Count == 0)
        {
            throw new ArgumentException("Give at least one file.");
        }

        return new CliCommand(args[0].ToLowerInvariant(), kind, files, options, verbose);
    }

    private static string ValueAfter(IReadOnlyList<string> args, ref int index)
    {
        if (index + 1 >= args.Count || args[index + 1].StartsWith("--", StringComparison.Ordinal))
        {
            throw new ArgumentException($"'{args[index]}' needs a value.");
        }

        index++;
        return args[index];
    }

    private static void AddKeyValue(Dictionary<string, string> options, string pair)
    {
        int equals = pair.IndexOf('=');
        if (equals <= 0)
        {
            throw new ArgumentException($"'--option {pair}' should look like key=value.");
        }

        options[pair[..equals]] = pair[(equals + 1)..];
    }
}
