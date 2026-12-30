using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;

/// <summary>Parses the strict loop header: "нц <integer> раз" with literal spaces.</summary>
public sealed class LoopHeaderParser : IBlockHeaderParser
{
    private static readonly Regex StrictHeader = new Regex(@"^(?:нц +[^\s]+ +раз|loop +[^\s]+ +times)$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
    private readonly int maxRepetitions;

    public LoopHeaderParser(int maxRepetitions = 1000) => this.maxRepetitions = Math.Max(0, maxRepetitions);

    public bool IsCandidate(string text) => text != null && (text.TrimStart().StartsWith("нц", StringComparison.OrdinalIgnoreCase) || text.TrimStart().StartsWith("loop", StringComparison.OrdinalIgnoreCase));

    public BlockHeaderParseResult Parse(ProgramLine line)
    {
        string text = line.Text;
        string[] parts = text.Split((char[])null, StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length == 0 || !LanguageWords.Is(parts[0], "нц", "loop"))
            return BlockHeaderParseResult.Fail($"Строка {line.Number}: неверный формат цикла. Ожидается «нц число раз».");
        if (parts.Length == 1 || (parts.Length == 2 && LanguageWords.Is(parts[1], "раз", "times")))
            return BlockHeaderParseResult.Fail($"Строка {line.Number}: после «нц» укажите количество повторений.");
        if (!int.TryParse(parts[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out int repetitions))
            return BlockHeaderParseResult.Fail($"Строка {line.Number}: количество повторений должно быть целым числом.");
        if (repetitions < 0)
            return BlockHeaderParseResult.Fail($"Строка {line.Number}: количество повторений не может быть отрицательным.");
        if (parts.Length < 3 || !parts[2].Equals(parts[0].Equals("loop", StringComparison.OrdinalIgnoreCase) ? "times" : "раз", StringComparison.OrdinalIgnoreCase))
            return BlockHeaderParseResult.Fail($"Строка {line.Number}: после количества повторений ожидается слово «раз».");
        if (parts.Length > 3)
            return BlockHeaderParseResult.Fail($"Строка {line.Number}: лишние элементы в заголовке цикла.");
        if (!StrictHeader.IsMatch(text))
            return BlockHeaderParseResult.Fail($"Строка {line.Number}: между «нц», числом и «раз» должны быть пробелы.");
        if (repetitions > maxRepetitions)
            return BlockHeaderParseResult.Fail($"Строка {line.Number}: превышен максимум повторений цикла ({maxRepetitions}).");

        var tokens = new List<SyntaxToken>
        {
            MakeToken(text, 0, SyntaxTokenKind.LoopKeyword),
            MakeToken(text, 1, SyntaxTokenKind.Argument),
            MakeToken(text, 2, SyntaxTokenKind.LoopKeyword)
        };
        return BlockHeaderParseResult.Ok(new LoopNode(repetitions, line.Number, tokens));
    }

    private static SyntaxToken MakeToken(string text, int wordIndex, SyntaxTokenKind kind)
    {
        int cursor = 0;
        for (int i = 0; i < wordIndex; i++)
        {
            while (cursor < text.Length && char.IsWhiteSpace(text[cursor])) cursor++;
            while (cursor < text.Length && !char.IsWhiteSpace(text[cursor])) cursor++;
        }
        while (cursor < text.Length && char.IsWhiteSpace(text[cursor])) cursor++;
        int start = cursor;
        while (cursor < text.Length && !char.IsWhiteSpace(text[cursor])) cursor++;
        return new SyntaxToken(start, cursor - start, kind);
    }
}
