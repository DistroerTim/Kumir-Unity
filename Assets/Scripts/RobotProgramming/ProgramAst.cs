using System.Collections.Generic;

public abstract class ProgramNode
{
    public int SourceLine { get; }
    protected ProgramNode(int sourceLine) => SourceLine = sourceLine;
}

/// <summary>Common base for control-flow blocks, allowing future if/else nodes to share traversal.</summary>
public abstract class BlockNode : ProgramNode
{
    private readonly List<ProgramNode> children = new List<ProgramNode>();
    public IReadOnlyList<ProgramNode> Children => children;

    protected BlockNode(int sourceLine) : base(sourceLine) { }
    internal void Add(ProgramNode node) => children.Add(node);
}

public sealed class ProgramAst : BlockNode
{
    public ProgramAst() : base(0) { }
}

public sealed class CommandNode : ProgramNode
{
    public RobotCommand Command { get; }
    public CommandNode(RobotCommand command) : base(command.SourceLine) => Command = command;
}

public sealed class LoopNode : BlockNode
{
    public int Repetitions { get; }
    public IReadOnlyList<SyntaxToken> HeaderTokens { get; }

    public LoopNode(int repetitions, int sourceLine, IReadOnlyList<SyntaxToken> headerTokens) : base(sourceLine)
    {
        Repetitions = repetitions;
        HeaderTokens = headerTokens;
    }
}

public enum Direction
{
    Right,
    Left,
    Up,
    Down
}

public abstract class ConditionExpression
{
    public abstract bool Evaluate(RobotEnvironment environment);
}

public sealed class WallCondition : ConditionExpression
{
    public Direction Direction { get; }
    public WallCondition(Direction direction) => Direction = direction;
    public override bool Evaluate(RobotEnvironment environment) => environment.HasWall(Direction);
}

public sealed class FreeCondition : ConditionExpression
{
    public Direction Direction { get; }
    public FreeCondition(Direction direction) => Direction = direction;
    public override bool Evaluate(RobotEnvironment environment) => environment.IsFree(Direction);
}

public sealed class AndExpression : ConditionExpression
{
    public ConditionExpression Left { get; }
    public ConditionExpression Right { get; }
    public AndExpression(ConditionExpression left, ConditionExpression right) { Left = left; Right = right; }
    public override bool Evaluate(RobotEnvironment environment) => Left.Evaluate(environment) && Right.Evaluate(environment);
}

public sealed class OrExpression : ConditionExpression
{
    public ConditionExpression Left { get; }
    public ConditionExpression Right { get; }
    public OrExpression(ConditionExpression left, ConditionExpression right) { Left = left; Right = right; }
    public override bool Evaluate(RobotEnvironment environment) => Left.Evaluate(environment) || Right.Evaluate(environment);
}

public sealed class GroupedExpression : ConditionExpression
{
    public ConditionExpression Expression { get; }
    public GroupedExpression(ConditionExpression expression) => Expression = expression;
    public override bool Evaluate(RobotEnvironment environment) => Expression.Evaluate(environment);
}

public sealed class IfNode : BlockNode
{
    public ConditionExpression Condition { get; }
    public ElseBlockNode ElseBlock { get; private set; }
    public int HeaderIndent { get; }
    public IReadOnlyList<SyntaxToken> HeaderTokens { get; }

    public IfNode(ConditionExpression condition, int sourceLine, int headerIndent, IReadOnlyList<SyntaxToken> headerTokens) : base(sourceLine)
    {
        Condition = condition;
        HeaderIndent = headerIndent;
        HeaderTokens = headerTokens;
    }

    internal bool AttachElse(ElseBlockNode elseBlock)
    {
        if (ElseBlock != null) return false;
        ElseBlock = elseBlock;
        return true;
    }
}

public sealed class ElseBlockNode : BlockNode
{
    public IReadOnlyList<SyntaxToken> HeaderTokens { get; }
    public ElseBlockNode(int sourceLine, IReadOnlyList<SyntaxToken> headerTokens) : base(sourceLine) => HeaderTokens = headerTokens;
}

public sealed class WhileNode : BlockNode
{
    public ConditionExpression Condition { get; }
    public IReadOnlyList<SyntaxToken> HeaderTokens { get; }

    public WhileNode(ConditionExpression condition, int sourceLine, IReadOnlyList<SyntaxToken> headerTokens) : base(sourceLine)
    {
        Condition = condition;
        HeaderTokens = headerTokens;
    }
}

public interface IBlockHeaderParser
{
    bool IsCandidate(string text);
    BlockHeaderParseResult Parse(ProgramLine line);
}

public sealed class BlockHeaderParseResult
{
    public BlockNode Node { get; }
    public string Error { get; }
    public bool Success => Error == null;

    private BlockHeaderParseResult(BlockNode node, string error)
    {
        Node = node;
        Error = error;
    }

    public static BlockHeaderParseResult Ok(BlockNode node) => new BlockHeaderParseResult(node, null);
    public static BlockHeaderParseResult Fail(string error) => new BlockHeaderParseResult(null, error);
}
