namespace PullList.Import;

/// <summary>Reads input files with a size cap.</summary>
internal static class StreamInput
{
    /// <summary>All of <paramref name="json"/>, or null as soon as it passes <paramref name="maxBytes"/>.</summary>
    public static byte[]? ReadCapped(Stream json, int maxBytes)
    {
        using var buffer = new MemoryStream();
        byte[] chunk = new byte[81920];
        int read;
        while ((read = json.Read(chunk, 0, chunk.Length)) > 0)
        {
            buffer.Write(chunk, 0, read);
            if (buffer.Length > maxBytes)
            {
                return null;
            }
        }

        return buffer.ToArray();
    }
}
