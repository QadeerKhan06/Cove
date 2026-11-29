namespace Cove.Files.Sources;

/// <summary>Which watched folder a new file arrived in.</summary>
public enum FileArrivalKind
{
    /// <summary>The Downloads folder.</summary>
    Download,

    /// <summary>The Screenshots folder (where Win+PrtScn saves).</summary>
    Screenshot,
}
