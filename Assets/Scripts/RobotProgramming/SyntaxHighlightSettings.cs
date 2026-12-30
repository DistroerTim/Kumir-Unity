using UnityEngine;

/// <summary>Inspector-configurable colors and validation timing for the code editor.</summary>
public sealed class SyntaxHighlightSettings : MonoBehaviour
{
    [SerializeField] private Color runtimeErrorColor = new Color32(255, 75, 75, 255);
    public Color RuntimeErrorColor => runtimeErrorColor;
    public enum ColorSlot
    {
        Command, Argument, LoopKeyword, ConditionKeyword, LogicalAnd, LogicalOr,
        ConditionState, Direction, InvalidLine, DefaultText
    }

    public event System.Action ColorsChanged;

    public Color GetColor(ColorSlot slot) => slot switch
    {
        ColorSlot.Command => commandColor,
        ColorSlot.Argument => argumentColor,
        ColorSlot.LoopKeyword => loopKeywordColor,
        ColorSlot.ConditionKeyword => conditionKeywordColor,
        ColorSlot.LogicalAnd => logicalAndColor,
        ColorSlot.LogicalOr => logicalOrColor,
        ColorSlot.ConditionState => conditionStateColor,
        ColorSlot.Direction => directionColor,
        ColorSlot.InvalidLine => invalidLineColor,
        _ => defaultTextColor
    };

    public void SetColor(ColorSlot slot, Color color)
    {
        switch (slot)
        {
            case ColorSlot.Command: commandColor = color; break;
            case ColorSlot.Argument: argumentColor = color; break;
            case ColorSlot.LoopKeyword: loopKeywordColor = color; break;
            case ColorSlot.ConditionKeyword: conditionKeywordColor = color; break;
            case ColorSlot.LogicalAnd: logicalAndColor = color; break;
            case ColorSlot.LogicalOr: logicalOrColor = color; break;
            case ColorSlot.ConditionState: conditionStateColor = color; break;
            case ColorSlot.Direction: directionColor = color; break;
            case ColorSlot.InvalidLine: invalidLineColor = color; break;
            case ColorSlot.DefaultText: defaultTextColor = color; break;
        }
        ColorsChanged?.Invoke();
    }
    [SerializeField] private Color commandColor = new Color32(56, 207, 197, 255);
    [SerializeField] private Color argumentColor = new Color32(255, 157, 66, 255);
    [SerializeField] private Color loopKeywordColor = new Color32(184, 138, 255, 255);
    [SerializeField] private Color conditionKeywordColor = new Color32(184, 138, 255, 255);
    [SerializeField] private Color logicalAndColor = new Color32(255, 195, 77, 255);
    [SerializeField] private Color logicalOrColor = new Color32(255, 138, 101, 255);
    [SerializeField] private Color conditionStateColor = new Color32(132, 196, 255, 255);
    [SerializeField] private Color directionColor = new Color32(56, 207, 197, 255);
    [SerializeField] private Color invalidLineColor = new Color32(146, 146, 146, 255);
    [SerializeField] private Color defaultTextColor = new Color32(229, 229, 229, 255);
    [SerializeField] private bool highlightingEnabled = true;
    [SerializeField, Min(0f)] private float validationDelay = 0.4f;
    [SerializeField] private bool instantValidation = true;
    [SerializeField, Range(1, 16)] private int visualTabSize = 4;

    public Color CommandColor => commandColor;
    public Color ArgumentColor => argumentColor;
    public Color LoopKeywordColor => loopKeywordColor;
    public Color ConditionKeywordColor => conditionKeywordColor;
    public Color LogicalAndColor => logicalAndColor;
    public Color LogicalOrColor => logicalOrColor;
    public Color ConditionStateColor => conditionStateColor;
    public Color DirectionColor => directionColor;
    public Color InvalidLineColor => invalidLineColor;
    public Color DefaultTextColor => defaultTextColor;
    public bool HighlightingEnabled => highlightingEnabled;
    public float ValidationDelay => validationDelay;
    public bool InstantValidation => instantValidation;
    public int VisualTabSize => visualTabSize;
}
