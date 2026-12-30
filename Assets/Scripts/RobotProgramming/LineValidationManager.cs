using System.Collections.Generic;

/// <summary>Reuses CommandProcessor results for identical source lines.</summary>
public sealed class LineValidationManager
{
    private readonly CommandProcessor processor = new CommandProcessor();
    private readonly IBlockHeaderParser[] headerParsers =
    {
        new WhileHeaderParser(),
        new LoopHeaderParser(),
        new IfHeaderParser()
    };
    private readonly Dictionary<string, CommandParseResult> cache = new Dictionary<string, CommandParseResult>();

    public CommandParseResult Validate(string text)
    {
        if (cache.TryGetValue(text, out CommandParseResult cached)) return cached;
        int tabIndent = 0;
        while (tabIndent < text.Length && text[tabIndent] == '\t') tabIndent++;
        string content = text.Substring(tabIndent);
        var line = new ProgramLine(content, 1, tabIndent);
        CommandParseResult result;
        if (string.IsNullOrWhiteSpace(content))
        {
            result = CommandParseResult.OkControl(System.Array.Empty<SyntaxToken>());
        }
        else if (IfHeaderParser.HasFirstWord(content, "иначе") || IfHeaderParser.HasFirstWord(content, "else"))
        {
            result = LanguageWords.Is(content.Trim(), "иначе", "else")
                ? CommandParseResult.OkControl(new[] { new SyntaxToken(tabIndent, content.Trim().Length, SyntaxTokenKind.ConditionKeyword) })
                : CommandParseResult.Fail("Строка 1: после «иначе» не должно быть дополнительных слов.");
        }
        else if (TryParseBlockHeader(line, out BlockHeaderParseResult header))
        {
            if (!header.Success)
            {
                result = CommandParseResult.Fail(header.Error);
            }
            else
            {
                var shifted = new List<SyntaxToken>();
                IReadOnlyList<SyntaxToken> tokens = GetHeaderTokens(header.Node);
                foreach (SyntaxToken token in tokens)
                    shifted.Add(new SyntaxToken(token.Start + tabIndent, token.Length, token.Kind));
                result = CommandParseResult.OkControl(shifted);
            }
        }
        else
        {
            result = processor.Process(line);
            if (tabIndent > 0 && result.Success)
            {
                var shifted = new List<SyntaxToken>();
                foreach (SyntaxToken token in result.Tokens)
                    shifted.Add(new SyntaxToken(token.Start + tabIndent, token.Length, token.Kind));
                result = result.HasCommand ? CommandParseResult.Ok(result.Command, shifted) : CommandParseResult.OkControl(shifted);
            }
        }
        cache[text] = result;
        return result;
    }

    private bool TryParseBlockHeader(ProgramLine line, out BlockHeaderParseResult result)
    {
        foreach (IBlockHeaderParser parser in headerParsers)
        {
            if (!parser.IsCandidate(line.Text)) continue;
            result = parser.Parse(new ProgramLine(line.Text.TrimEnd(), line.Number, line.IndentLevel));
            return true;
        }
        result = null;
        return false;
    }

    private static IReadOnlyList<SyntaxToken> GetHeaderTokens(BlockNode node)
    {
        if (node is LoopNode loop) return loop.HeaderTokens;
        if (node is WhileNode conditionalLoop) return conditionalLoop.HeaderTokens;
        if (node is IfNode conditional) return conditional.HeaderTokens;
        return System.Array.Empty<SyntaxToken>();
    }
}
