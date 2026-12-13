using System.Text;

namespace MythicalExodus.Infrastructure.Persistence;

/// <summary>
/// Replaces one JSON document through a same-directory temporary file.
/// This guarantees readers see either the previous or the complete next file,
/// but does not provide cross-process coordination or transactional batches.
/// </summary>
internal static class AtomicJsonFileWriter
{
    private static readonly UTF8Encoding Utf8WithoutBom = new(false);

    public static void Write(string path, string json, bool flushToDisk = false)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        ArgumentNullException.ThrowIfNull(json);

        var fullPath = Path.GetFullPath(path);
        var directory = Path.GetDirectoryName(fullPath)
            ?? throw new ArgumentException("The JSON file path must have a parent directory.", nameof(path));
        Directory.CreateDirectory(directory);

        var temporaryPath = fullPath + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            using (var stream = new FileStream(
                temporaryPath,
                FileMode.CreateNew,
                FileAccess.Write,
                FileShare.None))
            {
                using (var writer = new StreamWriter(stream, Utf8WithoutBom, 1024, leaveOpen: true))
                {
                    writer.Write(json);
                    writer.Flush();
                }

                if (flushToDisk)
                    stream.Flush(flushToDisk: true);
            }

            File.Move(temporaryPath, fullPath, overwrite: true);
        }
        finally
        {
            if (File.Exists(temporaryPath))
                File.Delete(temporaryPath);
        }
    }
}
