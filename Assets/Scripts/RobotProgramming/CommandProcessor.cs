using System;
using System.Globalization;
using System.Collections.Generic;

public enum SyntaxTokenKind
{
    Command,
    Argument,
    LoopKeyword,
    ConditionKeyword,
    LogicalAnd,
    LogicalOr,
    ConditionState,
    Direction,
    Grouping
}

public readonly struct SyntaxToken
{
    public int Start { get; }
    public int Length { get; }
    public SyntaxTokenKind Kind { get; }

    public SyntaxToken(int start, int length, SyntaxTokenKind kind)
    {
        Start = start;
        Length = length;
        Kind = kind;
    }
}

public sealed class CommandParseResult
{
    public RobotCommand Command { get; }
    public string Error { get; }
    public IReadOnlyList<SyntaxToken> Tokens { get; }
    public bool HasCommand { get; }
    public bool Success => Error == null;

    private CommandParseResult(RobotCommand command, string error, IReadOnlyList<SyntaxToken> tokens, bool hasCommand)
    {
        Command = command;
        Error = error;
        Tokens = tokens;
        HasCommand = hasCommand;
    }

    public static CommandParseResult Ok(RobotCommand command, IReadOnlyList<SyntaxToken> tokens) => new CommandParseResult(command, null, tokens, true);
    public static CommandParseResult OkControl(IReadOnlyList<SyntaxToken> tokens) => new CommandParseResult(default, null, tokens, false);
    public static CommandParseResult Fail(string error) => new CommandParseResult(default, error, Array.Empty<SyntaxToken>(), false);
}

/// <summary>Validates one source line and converts it to a typed instruction.</summary>
public sealed class CommandProcessor
{
    public CommandParseResult Process(ProgramLine line)
    {
        string[] parts = line.Text.Split((char[])null, StringSplitOptions.RemoveEmptyEntries);
        string command = parts[0];

        switch (command.ToLowerInvariant())
        {
            case "right":
            case "вправо": return NoArguments(line, parts, new RobotCommand(RobotCommandType.MoveRelative, new UnityEngine.Vector2Int(1, 0), line.Number));
            case "left":
            case "влево": return NoArguments(line, parts, new RobotCommand(RobotCommandType.MoveRelative, new UnityEngine.Vector2Int(-1, 0), line.Number));
            case "up":
            case "вверх": return NoArguments(line, parts, new RobotCommand(RobotCommandType.MoveRelative, new UnityEngine.Vector2Int(0, 1), line.Number));
            case "down":
            case "вниз": return NoArguments(line, parts, new RobotCommand(RobotCommandType.MoveRelative, new UnityEngine.Vector2Int(0, -1), line.Number));
            case "move":
            case "сместиться": return ProcessMove(line, parts);
            case "поднять":
            case "pickup":
                return NoArguments(line, parts, new RobotCommand(RobotCommandType.PickUp, default, line.Number));
            case "pick":
                if (parts.Length == 2 && parts[1].Equals("up", StringComparison.OrdinalIgnoreCase))
                    return CommandParseResult.Ok(new RobotCommand(RobotCommandType.PickUp, default, line.Number),
                        new[] { MakeToken(line.Text, parts[0], 0, SyntaxTokenKind.Command), MakeToken(line.Text, parts[1], 1, SyntaxTokenKind.Command) });
                return CommandParseResult.Fail($"Строка {line.Number}: ожидается «Pick up».");
            case "положить":
            case "place": return NoArguments(line, parts, new RobotCommand(RobotCommandType.Place, default, line.Number));
            case "повернуться":
            case "turn": return ProcessTurn(line, parts);
            default: return CommandParseResult.Fail($"Строка {line.Number}: неизвестная команда «{command}».");
        }
    }

    private static CommandParseResult ProcessTurn(ProgramLine line, string[] parts)
    {
        if (parts.Length < 2)
            return CommandParseResult.Fail($"Строка {line.Number}: укажите направление или угол поворота.");
        float angle;
        RobotCommandType type = RobotCommandType.RotateAbsolute;
        if (parts.Length == 2 && LanguageWords.Is(parts[1], "вправо", "right")) angle = 90f;
        else if (parts.Length == 2 && LanguageWords.Is(parts[1], "влево", "left")) angle = -90f;
        else if (parts.Length == 2 && LanguageWords.Is(parts[1], "вверх", "up")) angle = 0f;
        else if (parts.Length == 2 && LanguageWords.Is(parts[1], "вниз", "down")) angle = 180f;
        else if ((parts.Length == 3 || parts.Length == 4) && LanguageWords.Is(parts[1], "на", "by") &&
                 (parts.Length == 3 || parts[3].Equals("degrees", StringComparison.OrdinalIgnoreCase) ||
                  parts[3].Equals("градусов", StringComparison.OrdinalIgnoreCase) ||
                  parts[3].Equals("градуса", StringComparison.OrdinalIgnoreCase) ||
                  parts[3].Equals("градус", StringComparison.OrdinalIgnoreCase)) &&
                 float.TryParse(parts[2], NumberStyles.Float, CultureInfo.InvariantCulture, out angle) &&
                 !float.IsNaN(angle) && !float.IsInfinity(angle) && MathfAbsAngleValid(angle))
            type = RobotCommandType.RotateRelative;
        else return CommandParseResult.Fail($"Строка {line.Number}: ожидается направление или «на <угол> градусов».");

        var tokens = new List<SyntaxToken>();
        for (int i = 0; i < parts.Length; i++)
            tokens.Add(MakeToken(line.Text, parts[i], i, i == 2 ? SyntaxTokenKind.Argument : SyntaxTokenKind.Command));
        return CommandParseResult.Ok(new RobotCommand(type, default, line.Number, angle), tokens);
    }

    private static bool MathfAbsAngleValid(float angle) => Math.Abs(angle) <= 36000f;

    private static CommandParseResult NoArguments(ProgramLine line, string[] parts, RobotCommand command)
    {
        if (parts.Length != 1)
            return CommandParseResult.Fail($"Строка {line.Number}: команда «{parts[0]}» не принимает аргументы.");
        return CommandParseResult.Ok(command, new[] { MakeToken(line.Text, parts[0], 0, SyntaxTokenKind.Command) });
    }

    private static CommandParseResult ProcessMove(ProgramLine line, string[] parts)
    {
        if (parts.Length < 2) return CommandParseResult.Fail($"Строка {line.Number}: после «Сместиться» укажите «на вектор» или «в точку».");

        bool relative;
        int numberIndex;
        if (parts.Length >= 3 && LanguageWords.Is(parts[1], "на", "by") && LanguageWords.Is(parts[2], "вектор", "vector"))
        {
            relative = true;
            numberIndex = 3;
        }
        else if (parts.Length >= 3 && LanguageWords.Is(parts[1], "в", "to") && LanguageWords.Is(parts[2], "точку", "point"))
        {
            relative = false;
            numberIndex = 3;
        }
        else
        {
            if (parts.Length >= 3 && (parts[1].Equals("на", StringComparison.OrdinalIgnoreCase) || parts[1].Equals("в", StringComparison.OrdinalIgnoreCase)))
                return CommandParseResult.Fail($"Строка {line.Number}: неправильный формат команды «Сместиться».");
            return CommandParseResult.Fail($"Строка {line.Number}: недостаточно аргументов; ожидается «Сместиться на вектор x y» или «Сместиться в точку x y».");
        }

        int count = parts.Length - numberIndex;
        if (count < 2) return CommandParseResult.Fail($"Строка {line.Number}: недостаточно аргументов; нужны два целых числа.");
        if (count > 2) return CommandParseResult.Fail($"Строка {line.Number}: лишние аргументы; нужны ровно два целых числа.");
        if (!int.TryParse(parts[numberIndex], NumberStyles.Integer, CultureInfo.InvariantCulture, out int x) ||
            !int.TryParse(parts[numberIndex + 1], NumberStyles.Integer, CultureInfo.InvariantCulture, out int y))
            return CommandParseResult.Fail($"Строка {line.Number}: координаты должны быть целыми числами.");

        var tokens = new List<SyntaxToken>
        {
            MakeToken(line.Text, parts[0], 0, SyntaxTokenKind.Command),
            MakeToken(line.Text, parts[1], 1, SyntaxTokenKind.Command),
            MakeToken(line.Text, parts[2], 2, SyntaxTokenKind.Command),
            MakeToken(line.Text, parts[numberIndex], numberIndex, SyntaxTokenKind.Argument),
            MakeToken(line.Text, parts[numberIndex + 1], numberIndex + 1, SyntaxTokenKind.Argument)
        };

        return CommandParseResult.Ok(new RobotCommand(relative ? RobotCommandType.MoveRelative : RobotCommandType.MoveAbsolute,
            new UnityEngine.Vector2Int(x, y), line.Number), tokens);
    }

    private static SyntaxToken MakeToken(string text, string value, int wordIndex, SyntaxTokenKind kind)
    {
        int searchFrom = 0;
        for (int i = 0; i < wordIndex; i++)
        {
            int previous = FindWord(text, searchFrom);
            if (previous < 0) break;
            searchFrom = previous + WordLength(text, previous);
        }

        int start = FindWord(text, searchFrom);
        return start < 0 ? new SyntaxToken(0, 0, kind) : new SyntaxToken(start, value.Length, kind);
    }

    private static int FindWord(string text, int start)
    {
        while (start < text.Length && char.IsWhiteSpace(text[start])) start++;
        return start < text.Length ? start : -1;
    }

    private static int WordLength(string text, int start)
    {
        int end = start;
        while (end < text.Length && !char.IsWhiteSpace(text[end])) end++;
        return end - start;
    }
}
