using System.Text;

namespace ATLAS.Application.Intelligence;

/// <summary>Text helpers shared by the recommender and the assistant (Turkish-aware normalisation).</summary>
public static class TextAnalysis
{
    private static readonly HashSet<string> StopWords = new(StringComparer.Ordinal)
    {
        "the", "and", "for", "with", "from", "that", "this", "its", "demo", "record", "presentation", "purposes", "themes", "ile", "bir", "ve", "icin"
    };

    /// <summary>Lower-cases and folds Turkish letters to ASCII so "İstanbul", "istanbul" and "ISTANBUL" match.</summary>
    public static string Normalize(string? text)
    {
        if (string.IsNullOrEmpty(text)) return "";
        var sb = new StringBuilder(text.Length);
        foreach (var raw in text)
        {
            var c = raw switch
            {
                'İ' or 'I' or 'ı' => 'i', 'Ş' or 'ş' => 's', 'Ğ' or 'ğ' => 'g', 'Ü' or 'ü' => 'u', 'Ö' or 'ö' => 'o', 'Ç' or 'ç' => 'c',
                _ => char.ToLowerInvariant(raw)
            };
            sb.Append(c);
        }
        return sb.ToString();
    }

    public static List<string> Tokens(string? text, int minLength = 3)
    {
        var norm = Normalize(text);
        var result = new List<string>();
        var current = new StringBuilder();
        void Flush()
        {
            if (current.Length >= minLength) { var t = current.ToString(); if (!StopWords.Contains(t)) result.Add(t); }
            current.Clear();
        }
        foreach (var ch in norm) { if (char.IsLetterOrDigit(ch)) current.Append(ch); else Flush(); }
        Flush();
        return result;
    }
}
