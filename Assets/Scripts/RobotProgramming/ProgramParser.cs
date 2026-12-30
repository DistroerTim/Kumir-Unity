using System;
using System.Collections.Generic;

public readonly struct ProgramLine
{
    public string Text { get; }
    public int Number { get; }
    public int IndentLevel { get; }

    public ProgramLine(string text, int number, int indentLevel = 0)
    {
        Text = text;
        Number = number;
        IndentLevel = indentLevel;
    }
}

public sealed class ProgramParseResult
{
    public ProgramAst Program { get; }
    public string Error { get; }
    public int ErrorLine { get; }
    public bool Success => Error == null;

    private ProgramParseResult(ProgramAst program, string error, int errorLine)
    {
        Program = program;
        Error = error;
        ErrorLine = errorLine;
    }

    public static ProgramParseResult Ok(ProgramAst program) => new ProgramParseResult(program, null, 0);
    public static ProgramParseResult Fail(string error, int line) => new ProgramParseResult(null, error, line);
}

/// <summary>Builds a block AST. Indentation is managed independently from block-header syntax.</summary>
public sealed class ProgramParser
{
    private readonly int maxNestingDepth;
    private readonly CommandProcessor commandProcessor = new CommandProcessor();
    private readonly IReadOnlyList<IBlockHeaderParser> headerParsers;

    public ProgramParser(int maxLoopRepetitions = 1000, int maxNestingDepth = 16)
        : this(new IBlockHeaderParser[]
        {
            new WhileHeaderParser(),
            new LoopHeaderParser(Math.Max(0, maxLoopRepetitions)),
            new IfHeaderParser()
        }, maxLoopRepetitions, maxNestingDepth)
    {
    }

    public ProgramParser(IEnumerable<IBlockHeaderParser> blockHeaderParsers, int maxLoopRepetitions = 1000, int maxNestingDepth = 16)
    {
        this.maxNestingDepth = Math.Max(1, maxNestingDepth);
        headerParsers = new List<IBlockHeaderParser>(blockHeaderParsers ?? Array.Empty<IBlockHeaderParser>());
    }

    public ProgramParseResult Parse(string source)
    {
        var root = new ProgramAst();
        var frames = new List<BlockFrame> { new BlockFrame(root, 0, 0) };
        string normalized = (source ?? string.Empty).Replace("\r\n", "\n").Replace('\r', '\n');
        string[] sourceLines = normalized.Split('\n');

        for (int i = 0; i < sourceLines.Length; i++)
        {
            string raw = sourceLines[i];
            if (string.IsNullOrWhiteSpace(raw)) continue;

            int indent = 0;
            while (indent < raw.Length && raw[indent] == '\t') indent++;
            if (indent < raw.Length && raw[indent] == ' ')
                return ProgramParseResult.Fail($"Строка {i + 1}: используйте табуляцию для отступа, пробелы недопустимы.", i + 1);

            string text = raw.Substring(indent).TrimEnd();
            if (text.Length == 0) continue;

            while (frames.Count > 1 && indent < frames[frames.Count - 1].ContentIndent)
            {
                BlockFrame closing = frames[frames.Count - 1];
                if (closing.Block.Children.Count == 0)
                    return ProgramParseResult.Fail($"Строка {closing.HeaderLine}: тело управляющего блока должно содержать хотя бы одну строку с отступом.", closing.HeaderLine);
                frames.RemoveAt(frames.Count - 1);
            }

            BlockFrame current = frames[frames.Count - 1];
            if (indent != current.ContentIndent)
                return ProgramParseResult.Fail($"Строка {i + 1}: неправильный уровень отступа.", i + 1);

            if (IfHeaderParser.HasFirstWord(text, "иначе") || IfHeaderParser.HasFirstWord(text, "else"))
            {
                if (!LanguageWords.Is(text, "иначе", "else"))
                    return ProgramParseResult.Fail($"Строка {i + 1}: после «иначе» не должно быть дополнительных слов.", i + 1);
                if (current.Block.Children.Count == 0 || !(current.Block.Children[current.Block.Children.Count - 1] is IfNode ifNode) || ifNode.HeaderIndent != indent)
                    return ProgramParseResult.Fail($"Строка {i + 1}: конструкция «иначе» не имеет соответствующего «если» на этом уровне.", i + 1);

                var elseTokens = new[] { new SyntaxToken(0, text.Length, SyntaxTokenKind.ConditionKeyword) };
                var elseBlock = new ElseBlockNode(i + 1, elseTokens);
                if (!ifNode.AttachElse(elseBlock))
                    return ProgramParseResult.Fail($"Строка {i + 1}: у этого условия уже есть ветка «иначе».", i + 1);
                frames.Add(new BlockFrame(elseBlock, indent + 1, i + 1));
                continue;
            }

            var line = new ProgramLine(text, i + 1, indent);
            IBlockHeaderParser headerParser = FindHeaderParser(text);
            if (headerParser != null)
            {
                BlockHeaderParseResult header = headerParser.Parse(line);
                if (!header.Success) return ProgramParseResult.Fail(header.Error, i + 1);
                if (frames.Count > maxNestingDepth)
                    return ProgramParseResult.Fail($"Строка {i + 1}: превышена максимальная вложенность блоков ({maxNestingDepth}).", i + 1);

                current.Block.Add(header.Node);
                frames.Add(new BlockFrame(header.Node, indent + 1, i + 1));
                continue;
            }

            CommandParseResult command = commandProcessor.Process(line);
            if (!command.Success) return ProgramParseResult.Fail(command.Error, i + 1);
            current.Block.Add(new CommandNode(command.Command));
        }

        while (frames.Count > 1)
        {
            BlockFrame closing = frames[frames.Count - 1];
            if (closing.Block.Children.Count == 0)
                return ProgramParseResult.Fail($"Строка {closing.HeaderLine}: тело управляющего блока должно содержать хотя бы одну строку с отступом.", closing.HeaderLine);
            frames.RemoveAt(frames.Count - 1);
        }

        return ProgramParseResult.Ok(root);
    }

    private IBlockHeaderParser FindHeaderParser(string text)
    {
        foreach (IBlockHeaderParser parser in headerParsers)
            if (parser.IsCandidate(text)) return parser;
        return null;
    }

    private readonly struct BlockFrame
    {
        public BlockNode Block { get; }
        public int ContentIndent { get; }
        public int HeaderLine { get; }

        public BlockFrame(BlockNode block, int contentIndent, int headerLine)
        {
            Block = block;
            ContentIndent = contentIndent;
            HeaderLine = headerLine;
        }
    }
}
