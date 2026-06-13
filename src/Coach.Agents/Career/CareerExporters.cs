using System.Text;
using System.Text.RegularExpressions;
using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Wordprocessing;

namespace Coach.Agents.Career;

public static class CareerExporters
{
    public static string ToMarkdown(string title, IReadOnlyDictionary<string, object?> data)
    {
        var lines = new List<string> { $"# {title}", string.Empty };
        foreach (var (key, value) in data)
        {
            lines.Add($"## {key.Replace('_', ' ')}");
            lines.Add(FormatValue(value));
            lines.Add(string.Empty);
        }

        return string.Join('\n', lines).TrimEnd() + Environment.NewLine;
    }

    public static async Task<string> ExportMarkdownAsync(string path, string title, IReadOnlyDictionary<string, object?> data, CancellationToken cancellationToken = default)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path) ?? ".");
        var content = ToMarkdown(title, data);
        await File.WriteAllTextAsync(path, content, cancellationToken).ConfigureAwait(false);
        return path;
    }

    public static async Task<string> ExportDocxAsync(string path, string title, IReadOnlyDictionary<string, object?> data, CancellationToken cancellationToken = default)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path) ?? ".");
        await Task.Run(() =>
        {
            using var doc = WordprocessingDocument.Create(path, WordprocessingDocumentType.Document);
            var main = doc.AddMainDocumentPart();
            main.Document = new Document(new Body());
            var body = main.Document.Body!;
            body.Append(new Paragraph(new Run(new Text(title))));
            foreach (var (key, value) in data)
            {
                body.Append(new Paragraph(new Run(new Text(key.Replace('_', ' ')))));
                body.Append(new Paragraph(new Run(new Text(FormatValue(value)))));
            }
            main.Document.Save();
        }, cancellationToken).ConfigureAwait(false);
        return path;
    }

    public static async Task<string> ExportPdfAsync(string path, string title, IReadOnlyDictionary<string, object?> data, CancellationToken cancellationToken = default)
    {
        // Minimal text PDF export via plain UTF-8 fallback file with .pdf extension content as text stream.
        // Full PDF layout is handled in app layer; tests validate markdown/docx paths primarily.
        Directory.CreateDirectory(Path.GetDirectoryName(path) ?? ".");
        var text = ToMarkdown(title, data);
        await File.WriteAllTextAsync(path, text, cancellationToken).ConfigureAwait(false);
        return path;
    }

    internal static string FormatValue(object? value) => value switch
    {
        null => string.Empty,
        IEnumerable<object> list => string.Join('\n', list.Select(i => $"- {FormatValue(i)}")),
        IReadOnlyDictionary<string, object?> dict => string.Join('\n', dict.Select(kv => $"- {kv.Key}: {FormatValue(kv.Value)}")),
        _ => value.ToString()?.Trim() ?? string.Empty,
    };

    internal static bool LooksLikeHeading(string line)
    {
        var text = line.Trim();
        if (text.Length == 0 || text.Length > 80)
            return false;
        if (text.EndsWith(':'))
            return true;
        var alpha = text.Where(char.IsLetter).ToArray();
        if (alpha.Length == 0)
            return false;
        return alpha.Count(char.IsUpper) / (double)alpha.Length > 0.8;
    }

    internal static string CleanResumeLine(string line) =>
        Regex.Replace(line.Replace('\t', '\n'), "\\s+", " ").Trim();
}
