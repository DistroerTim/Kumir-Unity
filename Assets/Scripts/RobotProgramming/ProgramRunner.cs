using System.Collections;
using UnityEngine;

/// <summary>Validates an AST and executes commands/control-flow blocks in order.</summary>
[RequireComponent(typeof(RobotController))]
public sealed class ProgramRunner : MonoBehaviour
{
    [SerializeField] private RobotController robotController;
    [SerializeField] private RobotEnvironment robotEnvironment;
    [SerializeField, Min(0)] private int maxLoopRepetitions = 1000;
    [SerializeField, Min(1), InspectorName("Max While Iterations")] private int maxWhileIterations = 1000;
    [SerializeField, Min(1), InspectorName("Max Nesting Depth")] private int maxNestingDepth = 16;
    [SerializeField, Min(1), InspectorName("Max Total Executed Commands")] private int maxExpandedCommands = 10000;

    private Coroutine execution;
    private bool isRunning;
    private RobotCollisionHandler collisionHandler;
    private int executedCommands;
    private int currentSourceLine;

    public bool IsRunning => isRunning;
    public System.Action<string> StatusChanged;
    public event System.Action<int> ErrorLineReported;

    public void StopForWallCollision()
    {
        if (isRunning && currentSourceLine > 0) ErrorLineReported?.Invoke(currentSourceLine);
        Stop();
    }

    private void OnValidate()
    {
        if (robotController == null) robotController = GetComponent<RobotController>();
        if (robotEnvironment == null) robotEnvironment = GetComponent<RobotEnvironment>();
        maxLoopRepetitions = Mathf.Max(0, maxLoopRepetitions);
        maxWhileIterations = Mathf.Max(1, maxWhileIterations);
        maxNestingDepth = Mathf.Max(1, maxNestingDepth);
        maxExpandedCommands = Mathf.Max(1, maxExpandedCommands);
    }

    private void Awake()
    {
        if (robotController == null) robotController = GetComponent<RobotController>();
        if (robotEnvironment == null) robotEnvironment = GetComponent<RobotEnvironment>();
        collisionHandler = GetComponent<RobotCollisionHandler>();
        if (robotController == null) Debug.LogError("ProgramRunner: RobotController не назначен.", this);
    }

    public bool Run(string source)
    {
        if (IsRunning)
        {
            Report("Программа уже выполняется.");
            return false;
        }
        if (robotController == null)
        {
            Report("Ошибка: не назначен RobotController.");
            return false;
        }

        ProgramParseResult parsed = new ProgramParser(maxLoopRepetitions, maxNestingDepth).Parse(source);
        if (!parsed.Success)
        {
            if (parsed.ErrorLine > 0) ErrorLineReported?.Invoke(parsed.ErrorLine);
            Report(parsed.Error);
            return false;
        }
        collisionHandler?.ResetForNewProgram();
        robotController.ResetToStartPoint();
        robotController.ClearTrail();
        executedCommands = 0;
        currentSourceLine = 0;
        if (parsed.Program.Children.Count == 0)
        {
            Report("Программа выполнена.");
            return true;
        }

        isRunning = true;
        execution = StartCoroutine(ExecuteProgram(parsed.Program));
        return true;
    }

    public void Stop()
    {
        StopInternal(false);
    }

    /// <summary>Stops execution and restores the robot's scene-start pose.</summary>
    public void StopAndReset()
    {
        StopInternal(true);
    }

    private void StopInternal(bool resetRobot)
    {
        if (isRunning)
        {
            if (execution != null) StopCoroutine(execution);
            execution = null;
            robotController.CancelMovement();
            isRunning = false;
            if (resetRobot) robotController.ResetToStartPoint();
            Report("Выполнение программы остановлено.");
            return;
        }

        if (resetRobot && robotController != null) robotController.ResetToStartPoint();
    }

    private IEnumerator ExecuteProgram(ProgramAst program)
    {
        yield return ExecuteNodes(program.Children);
        execution = null;
        if (!isRunning) yield break;
        isRunning = false;
        Report("Программа выполнена.");
    }

    private IEnumerator ExecuteNodes(System.Collections.Generic.IReadOnlyList<ProgramNode> nodes)
    {
        foreach (ProgramNode node in nodes)
        {
            if (!isRunning) yield break;

            if (node is CommandNode commandNode)
            {
                currentSourceLine = commandNode.SourceLine;
                if (executedCommands >= maxExpandedCommands)
                {
                    ErrorLineReported?.Invoke(currentSourceLine);
                    AbortWithError($"Строка {commandNode.SourceLine}: превышен лимит выполненных команд ({maxExpandedCommands}).");
                    yield break;
                }

                if ((commandNode.Command.Type == RobotCommandType.MoveRelative || commandNode.Command.Type == RobotCommandType.MoveAbsolute) &&
                    robotController.TryGetWallBeforeMove(commandNode.Command, out Collider wallCollider))
                {
                    if (collisionHandler != null)
                        collisionHandler.HandleRaycastWall(wallCollider);
                    else
                    {
                        Debug.LogError("РОБОТ СТОЛКНУЛСЯ СО СТЕНОЙ! Выполнение программы остановлено.", this);
                        StopForWallCollision();
                    }
                    yield break;
                }

                executedCommands++;
                yield return robotController.Execute(commandNode.Command);
                if ((commandNode.Command.Type == RobotCommandType.PickUp || commandNode.Command.Type == RobotCommandType.Place) &&
                    !robotController.LastCargoSucceeded)
                {
                    ErrorLineReported?.Invoke(commandNode.SourceLine);
                    AbortWithError($"Строка {commandNode.SourceLine}: невозможно выполнить действие с грузом.");
                    yield break;
                }
                // Let the physics callbacks for the final movement step run before
                // the next command can advance the program.
                yield return new WaitForFixedUpdate();
            }
            else if (node is LoopNode loopNode)
            {
                for (int i = 0; i < loopNode.Repetitions; i++)
                {
                    if (!isRunning) yield break;
                    yield return ExecuteNodes(loopNode.Children);
                }
            }
            else if (node is WhileNode whileNode)
            {
                int iterations = 0;
                while (isRunning)
                {
                    if (!TryEvaluateCondition(whileNode.Condition, whileNode.SourceLine, out bool condition)) yield break;
                    if (!condition) break;
                    if (iterations >= maxWhileIterations)
                    {
                        ErrorLineReported?.Invoke(whileNode.SourceLine);
                        AbortWithError($"Строка {whileNode.SourceLine}: цикл «нц пока» превысил лимит итераций ({maxWhileIterations}).");
                        yield break;
                    }

                    iterations++;
                    yield return ExecuteNodes(whileNode.Children);
                }
            }
            else if (node is IfNode ifNode)
            {
                if (!TryEvaluateCondition(ifNode.Condition, ifNode.SourceLine, out bool condition)) yield break;
                if (condition)
                    yield return ExecuteNodes(ifNode.Children);
                else if (ifNode.ElseBlock != null)
                    yield return ExecuteNodes(ifNode.ElseBlock.Children);
            }
            else if (node is BlockNode blockNode)
            {
                yield return ExecuteNodes(blockNode.Children);
            }
        }
    }

    private bool TryEvaluateCondition(ConditionExpression condition, int sourceLine, out bool result)
    {
        if (robotEnvironment == null || !robotEnvironment.IsConfigured)
        {
            AbortWithError($"Строка {sourceLine}: RobotEnvironment не настроен: назначьте Grid и слой Wall.");
            result = false;
            return false;
        }
        result = condition.Evaluate(robotEnvironment);
        return true;
    }

    private void AbortWithError(string message)
    {
        if (!isRunning) return;
        robotController.CancelMovement();
        isRunning = false;
        Report(message);
    }

    private void Report(string message)
    {
        Debug.Log(message, this);
        StatusChanged?.Invoke(message);
    }
}
