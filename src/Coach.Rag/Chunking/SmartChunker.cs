using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace Coach.Rag.Chunking;

public static partial class TokenHeuristics
{
    public const int CharsPerToken = 4;

    public static int CountTokensApprox(string text) => text.Length / CharsPerToken;

    public static IReadOnlyList<string> SplitIntoSentences(string text)
    {
        if (string.IsNullOrWhiteSpace(text))
            return [];

        return SentenceSplitRegex().Split(text.Trim())
            .Select(s => s.Trim())
            .Where(s => s.Length > 0)
            .ToList();
    }

    [GeneratedRegex(@"(?<=[.!?])\s+")]
    private static partial Regex SentenceSplitRegex();
}

public sealed class SmartChunker
{
    private readonly int _chunkChars;
    private readonly int _overlapChars;

    public SmartChunker(int chunkSizeTokens = 512, int overlapTokens = 64)
    {
        _chunkChars = chunkSizeTokens * TokenHeuristics.CharsPerToken;
        _overlapChars = overlapTokens * TokenHeuristics.CharsPerToken;
    }

    public IReadOnlyList<DocumentChunk> Chunk(string text, string source = "")
    {
        if (string.IsNullOrWhiteSpace(text))
            return [];

        var sentences = TokenHeuristics.SplitIntoSentences(text);
        var chunks = new List<DocumentChunk>();
        var current = new List<string>();
        var currentLen = 0;
        var chunkIndex = 0;

        foreach (var sentence in sentences)
        {
            if (sentence.Length > _chunkChars)
            {
                Flush(current, source, chunks, ref chunkIndex);
                current = ComputeOverlap(current);
                currentLen = current.Sum(s => s.Length);

                foreach (var sub in SplitLong(sentence))
                {
                    chunks.Add(new DocumentChunk(sub, source, chunkIndex++));
                }

                continue;
            }

            if (currentLen + sentence.Length > _chunkChars && current.Count > 0)
            {
                Flush(current, source, chunks, ref chunkIndex);
                current = ComputeOverlap(current);
                currentLen = current.Sum(s => s.Length);
            }

            current.Add(sentence);
            currentLen += sentence.Length;
        }

        Flush(current, source, chunks, ref chunkIndex);
        return chunks;
    }

    private static void Flush(List<string> current, string source, List<DocumentChunk> chunks, ref int chunkIndex)
    {
        if (current.Count == 0)
            return;

        chunks.Add(new DocumentChunk(string.Join(' ', current), source, chunkIndex++));
        current.Clear();
    }

    private List<string> ComputeOverlap(IReadOnlyList<string> sentences)
    {
        var result = new List<string>();
        var total = 0;
        for (var i = sentences.Count - 1; i >= 0; i--)
        {
            if (total + sentences[i].Length > _overlapChars)
                break;
            result.Insert(0, sentences[i]);
            total += sentences[i].Length;
        }

        return result;
    }

    private IEnumerable<string> SplitLong(string text)
    {
        var start = 0;
        while (start < text.Length)
        {
            var end = Math.Min(start + _chunkChars, text.Length);
            yield return text[start..end];
            if (end >= text.Length)
                yield break;
            start = end - _overlapChars;
        }
    }
}

public sealed record DocumentChunk(string Text, string Source, int ChunkIndex);
