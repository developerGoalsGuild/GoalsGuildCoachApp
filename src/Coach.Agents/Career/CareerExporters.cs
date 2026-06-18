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
        var resumeBlocks = AtsResumeBlocks(data);
        if (resumeBlocks.Count > 0)
        {
            var lines = new List<string> { $"# {title}", string.Empty };
            foreach (var (kind, text) in resumeBlocks)
            {
                switch (kind)
                {
                    case "blank":
                        lines.Add(string.Empty);
                        break;
                    case "heading":
                        lines.Add($"## {text}");
                        lines.Add(string.Empty);
                        break;
                    case "bullet":
                        lines.Add($"- {text}");
                        break;
                    default:
                        lines.Add(text);
                        lines.Add(string.Empty);
                        break;
                }
            }

            return string.Join('\n', lines).TrimEnd() + Environment.NewLine;
        }

        var body = new List<string> { $"# {title}", string.Empty };
        foreach (var (key, value) in data)
        {
            body.Add($"## {key.Replace('_', ' ')}");
            body.Add(FormatValue(value));
            body.Add(string.Empty);
        }

        return string.Join('\n', body).TrimEnd() + Environment.NewLine;
    }

    public static async Task<string> ExportMarkdownAsync(string path, string title, IReadOnlyDictionary<string, object?> data, CancellationToken cancellationToken = default)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path) ?? ".");
        await File.WriteAllTextAsync(path, ToMarkdown(title, data), cancellationToken).ConfigureAwait(false);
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
            var resumeBlocks = AtsResumeBlocks(data);

            if (resumeBlocks.Count > 0)
            {
                body.Append(MakeHeading(title, 1));
                foreach (var (kind, text) in resumeBlocks)
                {
                    switch (kind)
                    {
                        case "blank":
                            body.Append(new Paragraph());
                            break;
                        case "heading":
                            body.Append(MakeBoldParagraph(text.ToUpperInvariant()));
                            break;
                        case "bullet":
                            body.Append(new Paragraph(new Run(new Text($"- {text}"))));
                            break;
                        default:
                            body.Append(new Paragraph(new Run(new Text(text))));
                            break;
                    }
                }

                main.Document.Save();
                return;
            }

            body.Append(MakeHeading(title, 1));
            foreach (var (key, value) in data)
            {
                body.Append(MakeHeading(key.Replace('_', ' '), 2));
                body.Append(new Paragraph(new Run(new Text(FormatValue(value)))));
            }

            main.Document.Save();
        }, cancellationToken).ConfigureAwait(false);
        return path;
    }

    public static async Task<string> ExportPdfAsync(string path, string title, IReadOnlyDictionary<string, object?> data, CancellationToken cancellationToken = default)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path) ?? ".");
        var text = ToMarkdown(title, data);
        await Task.Run(() => WriteSimplePdf(path, text), cancellationToken).ConfigureAwait(false);
        return path;
    }

    internal static List<(string Kind, string Text)> AtsResumeBlocks(IReadOnlyDictionary<string, object?> data)
    {
        var rewritten = data.GetValueOrDefault("rewritten_cv")?.ToString()?.Trim() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(rewritten))
            return [];

        var blocks = new List<(string, string)>();
        foreach (var raw in rewritten.Split('\n'))
        {
            var normalized = CleanResumeLine(raw);
            if (string.IsNullOrWhiteSpace(normalized))
            {
                blocks.Add(("blank", string.Empty));
                continue;
            }

            foreach (var piece in normalized.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            {
                var bullet = Regex.Match(piece, @"^[-*]\s+(.*)$");
                if (bullet.Success)
                {
                    blocks.Add(("bullet", bullet.Groups[1].Value.Trim()));
                    continue;
                }

                if (LooksLikeHeading(piece))
                {
                    blocks.Add(("heading", piece.TrimEnd(':')));
                    continue;
                }

                blocks.Add(("paragraph", piece));
            }
        }

        return blocks;
    }

    internal static void WriteSimplePdf(string path, string markdown)
    {
        var lines = markdown.Replace("\r\n", "\n").Split('\n');
        var content = new StringBuilder();
        content.AppendLine("BT");
        content.AppendLine("/F1 11 Tf");
        var y = 750;
        foreach (var line in lines)
        {
            if (y < 50)
                break;
            var safe = EscapePdf(line);
            if (string.IsNullOrEmpty(safe))
            {
                y -= 14;
                continue;
            }

            content.AppendLine($"1 0 0 1 50 {y} Tm ({safe}) Tj");
            y -= 14;
        }

        content.AppendLine("ET");

        var stream = content.ToString();
        var streamBytes = Encoding.UTF8.GetBytes(stream);
        var objects = new List<string>
        {
            "<< /Type /Catalog /Pages 2 0 R >>",
            "<< /Type /Pages /Kids [3 0 R] /Count 1 >>",
            "<< /Type /Page /Parent 2 0 R /MediaBox [0 0 612 792] /Contents 4 0 R /Resources << /Font << /F1 5 0 R >> >> >>",
            $"<< /Length {streamBytes.Length} >>\nstream\n{stream}\nendstream",
            "<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica >>"
        };

        using var fs = File.Create(path);
        using var writer = new StreamWriter(fs, Encoding.ASCII);
        writer.WriteLine("%PDF-1.4");
        var offsets = new List<long> { 0 };
        for (var i = 0; i < objects.Count; i++)
        {
            offsets.Add(fs.Position);
            writer.WriteLine($"{i + 1} 0 obj");
            writer.Write(objects[i]);
            writer.WriteLine();
            writer.WriteLine("endobj");
        }

        var xref = fs.Position;
        writer.WriteLine("xref");
        writer.WriteLine($"0 {objects.Count + 1}");
        writer.WriteLine("0000000000 65535 f ");
        foreach (var offset in offsets.Skip(1))
            writer.WriteLine($"{offset:D10} 00000 n ");
        writer.WriteLine("trailer");
        writer.WriteLine($"<< /Size {objects.Count + 1} /Root 1 0 R >>");
        writer.WriteLine("startxref");
        writer.WriteLine(xref);
        writer.WriteLine("%%EOF");
    }

    internal static string EscapePdf(string text) =>
        (text ?? string.Empty)
            .Replace("\\", "\\\\")
            .Replace("(", "\\(")
            .Replace(")", "\\)")
            .Replace("\r", " ")
            .Replace("\n", " ");

    private static Paragraph MakeHeading(string text, int level) =>
        new(new ParagraphProperties(new ParagraphStyleId { Val = level == 1 ? "Heading1" : "Heading2" }),
            new Run(new Text(text)));

    private static Paragraph MakeBoldParagraph(string text) =>
        new(new Run(new RunProperties(new Bold()), new Text(text)));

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
