using Cove.Core.Contracts;

namespace Cove.Files.Sources;

/// <summary>
/// The <see cref="CoveEvent.Data"/> of a <see cref="CoveEventTypes.FileArrived"/> event: which file
/// finished arriving, and where. Read it with <c>coveEvent.GetData&lt;FileArrival&gt;()</c>.
/// </summary>
/// <remarks>
/// It lives in the Files module for now. Other modules will need it too, so it's on the K-08 list
/// to move into the contracts (a contract change, all three approve).
/// </remarks>
/// <param name="Path">The file's full path.</param>
/// <param name="Kind">Whether it's a download or a screenshot.</param>
public sealed record FileArrival(string Path, FileArrivalKind Kind);
