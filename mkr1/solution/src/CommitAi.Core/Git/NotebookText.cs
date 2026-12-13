using System.Text;
using System.Text.Json;

namespace CommitAi.Core.Git;

/// <summary>
/// Jupyter notebooks are JSON with embedded outputs and base64 images, so their raw diff is mostly noise.
/// This keeps only the cell sources.
/// </summary>
public static class NotebookText
{
    public static bool IsNotebook(string path) => path.EndsWith(".ipynb", StringComparison.OrdinalIgnoreCase);

    /// <summary>Returns null when the text is not a valid notebook.</summary>
    public static string? Extract(string json)
    {
        try
        {
            using var document = JsonDocument.Parse(json.TrimStart('\uFEFF'));
            var sb = new StringBuilder();
            foreach (var cell in document.RootElement.GetProperty("cells").EnumerateArray())
            {
                var source = cell.GetProperty("source");
                var text = source.ValueKind == JsonValueKind.Array
                    ? string.Concat(source.EnumerateArray().Select(line => line.GetString()))
                    : source.GetString();
                sb.Append("# [").Append(cell.GetProperty("cell_type").GetString()).Append("]\n")
                    .Append(text?.Replace("\r\n", "\n").TrimEnd()).Append("\n\n");
            }
            return sb.ToString();
        }
        catch (Exception ex) when (ex is JsonException or KeyNotFoundException or InvalidOperationException)
        {
            return null;
        }
    }
}
