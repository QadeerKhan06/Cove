using System.IO;
using Cove.Core.Contracts;
using Cove.Files.Convert;
using Cove.Files.Jobs;
using ImageMagick;

namespace Cove.Tests.Files.Convert;

// F-05: the real sample files in tests/samples, converted through ConvertJobRunner the way a job runs.
public sealed class SampleConversionTests : IDisposable
{
    private static readonly string[] OutputFormats = ["png", "jpg", "webp", "ico", "pdf"];

    private readonly string _folder = Path.Combine(Path.GetTempPath(), "CoveTests", Guid.NewGuid().ToString("N"));
    private readonly ConvertJobRunner _runner = new([new ImageConverter()]);

    public SampleConversionTests() => Directory.CreateDirectory(_folder);

    // Runs after each test: removes this test's own temp folder.
    public void Dispose() => Directory.Delete(_folder, recursive: true);

    /// <summary>Every sample file paired with every output format.</summary>
    public static TheoryData<string, string> SamplesAndFormats()
    {
        var data = new TheoryData<string, string>();
        foreach (string sample in SampleNames())
        {
            foreach (string format in OutputFormats)
            {
                data.Add(sample, format);
            }
        }

        return data;
    }

    [Fact]
    public void ThereIsASampleForEveryInputFormat()
    {
        // sample.heic is optional (it must be a real photo), so it isn't required here.
        string[] required = ["sample.png", "sample.jpg", "sample.webp", "sample.bmp", "sample.gif", "sample.tif"];

        Assert.All(required, name => Assert.Contains(name, SampleNames()));
    }

    [Theory]
    [MemberData(nameof(SamplesAndFormats))]
    public async Task EverySample_ConvertsToAReadableFileOfTheRightType(string sample, string format)
    {
        string input = CopySample(sample);

        JobOutput output = await ConvertAsync(input, format);

        // Same format as the input (e.g. png to png): the original keeps its name, so the copy gets " (1)".
        string expectedName = Path.GetExtension(sample) == "." + format ? $"sample (1).{format}" : $"sample.{format}";
        string saved = Assert.Single(output.OutputPaths);
        Assert.Equal(expectedName, Path.GetFileName(saved));
        AssertIsFormat(saved, format);
    }

    // Done-when of F-02, checked with a real converter instead of a fake one.
    [Fact]
    public async Task ConvertingTheSameSampleTwice_GivesTwoNumberedFiles()
    {
        string input = CopySample("sample.png");

        string first = Assert.Single((await ConvertAsync(input, "jpg")).OutputPaths);
        string second = Assert.Single((await ConvertAsync(input, "jpg")).OutputPaths);

        Assert.Equal("sample.jpg", Path.GetFileName(first));
        Assert.Equal("sample (1).jpg", Path.GetFileName(second));
        AssertFolderHolds("sample.png", "sample.jpg", "sample (1).jpg");
    }

    [Fact]
    public async Task ACancelledJob_LeavesOnlyTheOriginals()
    {
        string png = CopySample("sample.png");
        string gif = CopySample("sample.gif");

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => ConvertAsync([png, gif], "jpg", new CancellationToken(canceled: true)));

        AssertFolderHolds("sample.png", "sample.gif");
    }

    [Fact]
    public async Task TheSamples_AreNotChanged()
    {
        string input = CopySample("sample.jpg");
        byte[] before = File.ReadAllBytes(input);

        await ConvertAsync(input, "jpg");

        Assert.Equal(before, File.ReadAllBytes(input));
    }

    private Task<JobOutput> ConvertAsync(string input, string format) =>
        ConvertAsync([input], format, CancellationToken.None);

    private Task<JobOutput> ConvertAsync(string[] inputs, string format, CancellationToken cancellationToken)
    {
        var options = new Dictionary<string, string> { [ConvertOptions.FormatKey] = format };
        var job = new Job(JobKind.Convert, inputs, options);
        return _runner.RunAsync(job, new Progress<double>(), cancellationToken);
    }

    // Tests work on a copy, so tests/samples is never changed.
    private string CopySample(string name)
    {
        string path = Path.Combine(_folder, name);
        File.Copy(Path.Combine(SamplesFolder(), name), path);
        return path;
    }

    // Also proves no temporary ".cove-partial-" files were left behind.
    private void AssertFolderHolds(params string[] names) =>
        Assert.Equal(names.Order(), Directory.GetFiles(_folder).Select(Path.GetFileName).Order());

    private static IEnumerable<string> SampleNames() =>
        Directory.GetFiles(SamplesFolder(), "sample.*")
            .Select(path => Path.GetFileName(path))
            .Where(name => !name.EndsWith(".md", StringComparison.OrdinalIgnoreCase))
            .Order();

    // Walks up from the test build folder (src/Cove.Tests/bin/...) to the repo's tests/samples, so the
    // samples don't need copying into every build. Works the same locally and in GitHub Actions.
    private static string SamplesFolder()
    {
        for (var folder = new DirectoryInfo(AppContext.BaseDirectory); folder is not null; folder = folder.Parent)
        {
            string candidate = Path.Combine(folder.FullName, "tests", "samples");
            if (Directory.Exists(candidate))
            {
                return candidate;
            }
        }

        throw new DirectoryNotFoundException("Couldn't find tests/samples above " + AppContext.BaseDirectory);
    }

    // Right type: the file starts with that format's signature. Readable: Magick.NET can open it.
    // PDFs are only checked by signature: reading a PDF needs Ghostscript, which CI doesn't have.
    private static void AssertIsFormat(string path, string format)
    {
        byte[] bytes = File.ReadAllBytes(path);
        (byte[] signature, MagickFormat? readAs) = format switch
        {
            "png" => (new byte[] { 0x89, (byte)'P', (byte)'N', (byte)'G' }, MagickFormat.Png),
            "jpg" => (new byte[] { 0xFF, 0xD8, 0xFF }, MagickFormat.Jpeg),
            "webp" => ("RIFF"u8.ToArray(), MagickFormat.WebP),
            "ico" => (new byte[] { 0, 0, 1, 0 }, MagickFormat.Ico),
            "pdf" => ("%PDF"u8.ToArray(), (MagickFormat?)null),
            _ => throw new ArgumentOutOfRangeException(nameof(format)),
        };
        Assert.Equal(signature, bytes.Take(signature.Length));

        if (readAs is { } magickFormat)
        {
            using var image = new MagickImage(bytes, magickFormat);
            Assert.True(image.Width > 0 && image.Height > 0);
        }
    }
}
