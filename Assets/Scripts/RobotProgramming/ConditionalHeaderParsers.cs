using System;
using System.Collections.Generic;

public sealed class IfHeaderParser : IBlockHeaderParser
{
    private readonly ConditionExpressionParser conditionParser = new ConditionExpressionParser();

    public bool IsCandidate(string text) => HasFirstWord(text, "если") || HasFirstWord(text, "if");

    public BlockHeaderParseResult Parse(ProgramLine line)
    {
        int conditionStart = AfterWord(line.Text, 0);
        if (conditionStart < 0)
            return BlockHeaderParseResult.Fail($"Строка {line.Number}: после «если» укажите условие.");

        ConditionExpressionParseResult parsed = conditionParser.Parse(line.Text.Substring(conditionStart), line.Number, conditionStart);
        if (!parsed.Success) return BlockHeaderParseResult.Fail(parsed.Error);

        var tokens = new List<SyntaxToken> { new SyntaxToken(0, line.Text.StartsWith("if", StringComparison.OrdinalIgnoreCase) ? 2 : 4, SyntaxTokenKind.ConditionKeyword) };
        tokens.AddRange(parsed.Tokens);
        return BlockHeaderParseResult.Ok(new IfNode(parsed.Expression, line.Number, line.IndentLevel, tokens));
    }

    internal static bool HasFirstWord(string text, string expected)
    {
        if (string.IsNullOrEmpty(text)) return false;
        int end = 0;
        while (end < text.Length && !char.IsWhiteSpace(text[end])) end++;
        return text.Substring(0, end).Equals(expected, StringComparison.OrdinalIgnoreCase);
    }

    internal static int AfterWord(string text, int wordStart)
    {
        int cursor = wordStart;
        while (cursor < text.Length && !char.IsWhiteSpace(text[cursor])) cursor++;
        if (cursor >= text.Length) return -1;
        while (cursor < text.Length && char.IsWhiteSpace(text[cursor])) cursor++;
        return cursor < text.Length ? cursor : -1;
    }
}

public sealed class WhileHeaderParser : IBlockHeaderParser
{
    private readonly ConditionExpressionParser conditionParser = new ConditionExpressionParser();

    public bool IsCandidate(string text)
    {
        if (!IfHeaderParser.HasFirstWord(text, "нц") && !IfHeaderParser.HasFirstWord(text, "loop")) return false;
        int secondWord = IfHeaderParser.AfterWord(text, 0);
        if (secondWord < 0) return false;
        int end = secondWord;
        while (end < text.Length && !char.IsWhiteSpace(text[end])) end++;
        return LanguageWords.Is(text.Substring(secondWord, end - secondWord), "пока", "while");
    }

    public BlockHeaderParseResult Parse(ProgramLine line)
    {
        int whileStart = IfHeaderParser.AfterWord(line.Text, 0);
        if (whileStart < 0) return BlockHeaderParseResult.Fail($"Строка {line.Number}: после «нц» ожидается «пока» и условие.");
        int conditionStart = IfHeaderParser.AfterWord(line.Text, whileStart);
        if (conditionStart < 0) return BlockHeaderParseResult.Fail($"Строка {line.Number}: после «нц пока» укажите условие.");

        ConditionExpressionParseResult parsed = conditionParser.Parse(line.Text.Substring(conditionStart), line.Number, conditionStart);
        if (!parsed.Success) return BlockHeaderParseResult.Fail(parsed.Error);

        var tokens = new List<SyntaxToken>
        {
            new SyntaxToken(0, line.Text.StartsWith("loop", StringComparison.OrdinalIgnoreCase) ? 4 : 2, SyntaxTokenKind.LoopKeyword),
            new SyntaxToken(whileStart, line.Text.Substring(whileStart).StartsWith("while", StringComparison.OrdinalIgnoreCase) ? 5 : 4, SyntaxTokenKind.LoopKeyword)
        };
        tokens.AddRange(parsed.Tokens);
        return BlockHeaderParseResult.Ok(new WhileNode(parsed.Expression, line.Number, tokens));
    }
}
