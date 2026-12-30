using System;
using System.Collections.Generic;

public sealed class ConditionExpressionParseResult
{
    public ConditionExpression Expression { get; }
    public IReadOnlyList<SyntaxToken> Tokens { get; }
    public string Error { get; }
    public bool Success => Error == null;

    private ConditionExpressionParseResult(ConditionExpression expression, IReadOnlyList<SyntaxToken> tokens, string error)
    {
        Expression = expression;
        Tokens = tokens;
        Error = error;
    }

    public static ConditionExpressionParseResult Ok(ConditionExpression expression, IReadOnlyList<SyntaxToken> tokens)
        => new ConditionExpressionParseResult(expression, tokens, null);
    public static ConditionExpressionParseResult Fail(string error)
        => new ConditionExpressionParseResult(null, Array.Empty<SyntaxToken>(), error);
}

/// <summary>Parses wall predicates with parentheses, AND precedence, then OR.</summary>
public sealed class ConditionExpressionParser
{
    private readonly List<Lexeme> lexemes = new List<Lexeme>();
    private int cursor;
    private int sourceLine;

    public ConditionExpressionParseResult Parse(string source, int lineNumber, int sourceOffset = 0)
    {
        lexemes.Clear();
        cursor = 0;
        sourceLine = lineNumber;
        Tokenize(source ?? string.Empty, sourceOffset);
        if (lexemes.Count == 0) return Fail("после управляющего слова укажите условие.");

        try
        {
            ConditionExpression expression = ParseOr();
            if (cursor < lexemes.Count)
            {
                Lexeme extra = lexemes[cursor];
                if (extra.Text == ")") throw Error("закрывающая скобка не имеет открывающей.");
                if (IsOperator(extra.Text)) throw Error($"после оператора «{extra.Text}» ожидается условие.");
                throw Error($"лишний элемент «{extra.Text}» в условии.");
            }

            var tokens = new List<SyntaxToken>(lexemes.Count);
            foreach (Lexeme lexeme in lexemes)
                tokens.Add(new SyntaxToken(lexeme.Start, lexeme.Text.Length, GetTokenKind(lexeme.Text)));
            return ConditionExpressionParseResult.Ok(expression, tokens);
        }
        catch (ConditionParseException exception)
        {
            return Fail(exception.Message);
        }
    }

    private ConditionExpression ParseOr()
    {
        ConditionExpression left = ParseAnd();
        while (Match("или") || Match("or"))
        {
            if (AtEnd || Peek(")") || IsOperator(Current.Text))
                throw Error("после оператора «или» ожидается условие.");
            left = new OrExpression(left, ParseAnd());
        }
        return left;
    }

    private ConditionExpression ParseAnd()
    {
        ConditionExpression left = ParsePrimary();
        while (Match("и") || Match("and"))
        {
            if (AtEnd || Peek(")") || IsOperator(Current.Text))
                throw Error("после оператора «и» ожидается условие.");
            left = new AndExpression(left, ParsePrimary());
        }
        return left;
    }

    private ConditionExpression ParsePrimary()
    {
        if (AtEnd) throw Error("ожидалось условие.");
        if (Match("("))
        {
            if (Peek(")")) throw Error("скобки не могут быть пустыми.");
            ConditionExpression nested = ParseOr();
            if (!Match(")")) throw Error("не закрыта открывающая скобка.");
            return new GroupedExpression(nested);
        }
        if (Peek(")")) throw Error("закрывающая скобка не имеет открывающей.");
        if (IsOperator(Current.Text)) throw Error($"перед оператором «{Current.Text}» ожидалось условие.");

        Lexeme directionToken = Current;
        if (!TryParseDirection(directionToken.Text, out Direction direction))
            throw Error($"неизвестное направление «{directionToken.Text}».");
        cursor++;

        if (AtEnd || Peek(")") || IsOperator(Current.Text))
            throw Error($"после направления «{directionToken.Text}» ожидается «стена» или «свободно».");

        string state = Current.Text;
        cursor++;
        if (LanguageWords.Is(state, "стена", "wall")) return new WallCondition(direction);
        if (LanguageWords.Is(state, "свободно", "free")) return new FreeCondition(direction);
        throw Error($"неизвестное состояние направления «{state}».");
    }

    private void Tokenize(string source, int sourceOffset)
    {
        int index = 0;
        while (index < source.Length)
        {
            if (char.IsWhiteSpace(source[index])) { index++; continue; }
            int start = index;
            if (source[index] == '(' || source[index] == ')')
            {
                index++;
            }
            else
            {
                while (index < source.Length && !char.IsWhiteSpace(source[index]) && source[index] != '(' && source[index] != ')')
                    index++;
            }
            lexemes.Add(new Lexeme(source.Substring(start, index - start), start + sourceOffset));
        }
    }

    private bool Match(string value)
    {
        if (!Peek(value)) return false;
        cursor++;
        return true;
    }

    private bool Peek(string value) => !AtEnd && Current.Text.Equals(value, StringComparison.OrdinalIgnoreCase);
    private bool AtEnd => cursor >= lexemes.Count;
    private Lexeme Current => lexemes[cursor];
    private ConditionParseException Error(string message) => new ConditionParseException($"Строка {sourceLine}: {message}");
    private ConditionExpressionParseResult Fail(string message) => ConditionExpressionParseResult.Fail($"Строка {sourceLine}: {message}");

    private static bool IsOperator(string value)
        => LanguageWords.Is(value, "и", "and") || LanguageWords.Is(value, "или", "or");

    private static bool TryParseDirection(string value, out Direction direction)
    {
        switch (value.ToLowerInvariant())
        {
            case "right":
            case "справа": direction = Direction.Right; return true;
            case "left":
            case "слева": direction = Direction.Left; return true;
            case "up":
            case "сверху": direction = Direction.Up; return true;
            case "down":
            case "снизу": direction = Direction.Down; return true;
            default: direction = default; return false;
        }
    }

    private static SyntaxTokenKind GetTokenKind(string value)
    {
        if (value == "(" || value == ")") return SyntaxTokenKind.Grouping;
        if (LanguageWords.Is(value, "и", "and")) return SyntaxTokenKind.LogicalAnd;
        if (LanguageWords.Is(value, "или", "or")) return SyntaxTokenKind.LogicalOr;
        if (LanguageWords.Is(value, "стена", "wall") || LanguageWords.Is(value, "свободно", "free"))
            return SyntaxTokenKind.ConditionState;
        return SyntaxTokenKind.Direction;
    }

    private readonly struct Lexeme
    {
        public string Text { get; }
        public int Start { get; }
        public Lexeme(string text, int start) { Text = text; Start = start; }
    }

    private sealed class ConditionParseException : Exception
    {
        public ConditionParseException(string message) : base(message) { }
    }
}
