using System.Collections;
using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEngine;

/// <summary>Draws a rich-text overlay while leaving TMP_InputField's source text untouched.</summary>
[DefaultExecutionOrder(10000)]
public sealed class CodeSyntaxHighlighter : MonoBehaviour
{
    private enum LineState { Valid, Invalid, PendingValid, PendingInvalid }

    [SerializeField] private TMP_InputField inputField;
    [SerializeField] private SyntaxHighlightSettings settings;
    [SerializeField] private ProgramRunner programRunner;
    private int runtimeErrorLine = -1;

    private readonly LineValidationManager validationManager = new LineValidationManager();
    private readonly List<LineState> lineStates = new List<LineState>();
    private readonly HashSet<int> structuralErrorLines = new HashSet<int>();
    private TMP_Text sourceText;
    private TextMeshProUGUI overlayText;
    private TMP_FontAsset originalFont;
    private TMP_FontAsset editorFont;
    private string[] previousLines = System.Array.Empty<string>();
    private Coroutine debounce;
    private Color sourceColor;
    private Color savedCaretColor;
    private bool savedCustomCaretColor;
    private bool sourceColorCaptured;
    private bool visualEnabled;

    private void Awake()
    {
        if (inputField == null) inputField = GetComponent<TMP_InputField>();
        if (settings == null) settings = GetComponent<SyntaxHighlightSettings>();
        if (inputField == null || settings == null)
        {
            Debug.LogError("CodeSyntaxHighlighter: назначьте TMP_InputField и SyntaxHighlightSettings.", this);
            enabled = false;
            return;
        }

        sourceText = inputField.textComponent;
        if (sourceText == null)
        {
            Debug.LogError("CodeSyntaxHighlighter: у TMP_InputField не назначен Text Component.", this);
            enabled = false;
            return;
        }

        sourceColor = sourceText.color;
        savedCaretColor = inputField.caretColor;
        savedCustomCaretColor = inputField.customCaretColor;
        sourceColorCaptured = true;
        ApplyEditorTabWidth();
        CreateOverlay();
    }

    private void OnEnable()
    {
        if (inputField == null || settings == null) return;
        if (programRunner == null) programRunner = FindAnyObjectByType<ProgramRunner>();
        if (programRunner != null) programRunner.ErrorLineReported += OnRuntimeError;
        inputField.onValueChanged.AddListener(OnTextChanged);
        settings.ColorsChanged += OnColorsChanged;
        SetVisualEnabled(settings.HighlightingEnabled);
        Refresh(inputField.text, true);
    }

    private void OnDisable()
    {
        if (programRunner != null) programRunner.ErrorLineReported -= OnRuntimeError;
        if (inputField != null) inputField.onValueChanged.RemoveListener(OnTextChanged);
        if (settings != null) settings.ColorsChanged -= OnColorsChanged;
        if (debounce != null)
        {
            StopCoroutine(debounce);
            debounce = null;
        }
        if (sourceColorCaptured && sourceText != null)
        {
            sourceText.color = sourceColor;
            inputField.customCaretColor = savedCustomCaretColor;
            inputField.caretColor = savedCaretColor;
        }
        if (overlayText != null) overlayText.gameObject.SetActive(false);
        visualEnabled = false;
    }

    private void OnDestroy()
    {
        if (sourceText != null && editorFont != null && sourceText.font == editorFont)
            sourceText.font = originalFont;
        if (editorFont != null)
        {
            // TMP destroys these references when a font asset is destroyed.
            // They belong to the original font and must remain alive.
            editorFont.atlasTextures = null;
            editorFont.material = null;
            Destroy(editorFont);
        }
    }

    private void LateUpdate()
    {
        if (settings == null) return;
        if (visualEnabled != settings.HighlightingEnabled)
        {
            SetVisualEnabled(settings.HighlightingEnabled);
            if (settings.HighlightingEnabled) Refresh(inputField.text, true);
        }
        if (visualEnabled && overlayText != null) SyncOverlayRect();
    }

    private void CreateOverlay()
    {
        var overlayObject = new GameObject("Syntax Highlight Overlay", typeof(RectTransform), typeof(TextMeshProUGUI));
        overlayObject.layer = sourceText.gameObject.layer;
        overlayObject.transform.SetParent(sourceText.transform.parent, false);
        overlayText = overlayObject.GetComponent<TextMeshProUGUI>();
        overlayText.raycastTarget = false;
        overlayText.maskable = true;
        overlayText.richText = true;
        CopyTextStyle();
        SyncOverlayRect();
        overlayObject.transform.SetAsLastSibling();
        overlayObject.SetActive(false);
    }

    private void ApplyEditorTabWidth()
    {
        originalFont = sourceText.font;
        if (originalFont == null) return;
        editorFont = Instantiate(originalFont);
        editorFont.name = originalFont.name + " (Code Editor)";
        editorFont.hideFlags = HideFlags.DontSave;
        editorFont.tabSize = (byte)Mathf.Clamp(settings.VisualTabSize, 1, 16);
        sourceText.font = editorFont;
    }

    private void CopyTextStyle()
    {
        overlayText.font = sourceText.font;
        overlayText.fontSharedMaterial = sourceText.fontSharedMaterial;
        overlayText.fontSize = sourceText.fontSize;
        overlayText.fontStyle = sourceText.fontStyle;
        overlayText.fontWeight = sourceText.fontWeight;
        overlayText.enableAutoSizing = sourceText.enableAutoSizing;
        overlayText.fontSizeMin = sourceText.fontSizeMin;
        overlayText.fontSizeMax = sourceText.fontSizeMax;
        overlayText.horizontalAlignment = sourceText.horizontalAlignment;
        overlayText.verticalAlignment = sourceText.verticalAlignment;
        overlayText.textWrappingMode = sourceText.textWrappingMode;
        overlayText.overflowMode = sourceText.overflowMode;
        overlayText.margin = sourceText.margin;
        overlayText.characterSpacing = sourceText.characterSpacing;
        overlayText.wordSpacing = sourceText.wordSpacing;
        overlayText.lineSpacing = sourceText.lineSpacing;
        overlayText.paragraphSpacing = sourceText.paragraphSpacing;
        overlayText.isRightToLeftText = sourceText.isRightToLeftText;
        overlayText.color = settings.DefaultTextColor;
    }

    private void SyncOverlayRect()
    {
        if (overlayText == null || sourceText == null) return;
        RectTransform source = sourceText.rectTransform;
        RectTransform overlay = overlayText.rectTransform;
        overlay.anchorMin = source.anchorMin;
        overlay.anchorMax = source.anchorMax;
        overlay.pivot = source.pivot;
        overlay.anchoredPosition3D = source.anchoredPosition3D;
        overlay.sizeDelta = source.sizeDelta;
        overlay.localRotation = source.localRotation;
        overlay.localScale = source.localScale;
        overlayText.font = sourceText.font;
        overlayText.fontSharedMaterial = sourceText.fontSharedMaterial;
        overlayText.fontSize = sourceText.fontSize;
        overlayText.horizontalAlignment = sourceText.horizontalAlignment;
        overlayText.verticalAlignment = sourceText.verticalAlignment;
        overlayText.margin = sourceText.margin;
    }

    private void SetVisualEnabled(bool value)
    {
        visualEnabled = value;
        if (overlayText == null || sourceText == null) return;
        overlayText.gameObject.SetActive(value);
        if (value)
        {
            Color hidden = sourceColor;
            hidden.a = 0f;
            sourceText.color = hidden;
            inputField.customCaretColor = true;
            inputField.caretColor = savedCaretColor;
        }
        else
        {
            sourceText.color = sourceColor;
            inputField.customCaretColor = savedCustomCaretColor;
            inputField.caretColor = savedCaretColor;
        }
    }

    private void OnRuntimeError(int line)
    {
        runtimeErrorLine = line - 1;
        if (visualEnabled && overlayText != null) Render(previousLines);
    }

    private void OnTextChanged(string value)
    {
        runtimeErrorLine = -1;
        Refresh(value, false);
    }

    private void OnColorsChanged()
    {
        if (visualEnabled && overlayText != null) Render(previousLines);
    }

    private void Refresh(string value, bool force)
    {
        if (!visualEnabled || overlayText == null) return;
        string normalized = (value ?? string.Empty).Replace("\r\n", "\n").Replace('\r', '\n');
        string[] lines = normalized.Split('\n');
        var nextStates = new List<LineState>(lines.Length);

        for (int i = 0; i < lines.Length; i++)
        {
            if (!force && !structuralErrorLines.Contains(i) && i < previousLines.Length && i < lineStates.Count && lines[i] == previousLines[i])
            {
                nextStates.Add(lineStates[i]);
                continue;
            }

            if (string.IsNullOrWhiteSpace(lines[i]))
            {
                nextStates.Add(LineState.Valid);
                continue;
            }

            CommandParseResult result = validationManager.Validate(lines[i]);
            LineState state = result.Success
                ? (settings.InstantValidation ? LineState.Valid : LineState.PendingValid)
                : LineState.PendingInvalid;
            nextStates.Add(state);
        }

        previousLines = lines;
        structuralErrorLines.Clear();
        lineStates.Clear();
        lineStates.AddRange(nextStates);
        Render(lines);

        if (debounce != null)
        {
            StopCoroutine(debounce);
            debounce = null;
        }
        debounce = StartCoroutine(ValidatePendingAfterDelay());
    }

    private IEnumerator ValidatePendingAfterDelay()
    {
        yield return new WaitForSeconds(settings.ValidationDelay);
        for (int i = 0; i < lineStates.Count; i++)
        {
            if (!IsPending(lineStates[i])) continue;
            lineStates[i] = validationManager.Validate(previousLines[i]).Success ? LineState.Valid : LineState.Invalid;
        }

        ProgramParseResult structure = new ProgramParser().Parse(string.Join("\n", previousLines));
        if (!structure.Success)
        {
            int errorIndex = structure.ErrorLine - 1;
            if (errorIndex >= 0 && errorIndex < lineStates.Count)
            {
                lineStates[errorIndex] = LineState.Invalid;
                structuralErrorLines.Add(errorIndex);
            }
        }
        debounce = null;
        Render(previousLines);
    }

    private void Render(string[] lines)
    {
        var builder = new StringBuilder();
        for (int i = 0; i < lines.Length; i++)
        {
            string line = lines[i];
            LineState state = i < lineStates.Count ? lineStates[i] : LineState.PendingInvalid;
            if (i == runtimeErrorLine)
            {
                AppendColored(builder, line, settings.RuntimeErrorColor);
            }
            else if (state == LineState.Invalid)
            {
                AppendColored(builder, line, settings.InvalidLineColor);
            }
            else if (state == LineState.Valid && !string.IsNullOrWhiteSpace(line))
            {
                CommandParseResult result = validationManager.Validate(line);
                AppendTokens(builder, line, result.Tokens);
            }
            else if (state == LineState.Valid)
            {
                builder.Append(Escape(line));
            }
            else if (IsPending(state))
            {
                builder.Append(Escape(line));
            }
            if (i < lines.Length - 1) builder.Append('\n');
        }

        overlayText.color = settings.DefaultTextColor;
        overlayText.text = builder.ToString();
        overlayText.ForceMeshUpdate();
    }

    private void AppendTokens(StringBuilder builder, string line, IReadOnlyList<SyntaxToken> tokens)
    {
        int cursor = 0;
        foreach (SyntaxToken token in tokens)
        {
            int start = Mathf.Clamp(token.Start, cursor, line.Length);
            int end = Mathf.Clamp(token.Start + token.Length, start, line.Length);
            builder.Append(Escape(line.Substring(cursor, start - cursor)));
            Color color = token.Kind switch
            {
                SyntaxTokenKind.Argument => settings.ArgumentColor,
                SyntaxTokenKind.LoopKeyword => settings.LoopKeywordColor,
                SyntaxTokenKind.ConditionKeyword => settings.ConditionKeywordColor,
                SyntaxTokenKind.LogicalAnd => settings.LogicalAndColor,
                SyntaxTokenKind.LogicalOr => settings.LogicalOrColor,
                SyntaxTokenKind.ConditionState => settings.ConditionStateColor,
                SyntaxTokenKind.Direction => settings.DirectionColor,
                SyntaxTokenKind.Grouping => settings.ConditionKeywordColor,
                _ => settings.CommandColor
            };
            AppendColored(builder, line.Substring(start, end - start), color);
            cursor = end;
        }
        if (cursor < line.Length) builder.Append(Escape(line.Substring(cursor)));
    }

    private static void AppendColored(StringBuilder builder, string value, Color color)
    {
        builder.Append("<color=#").Append(ColorUtility.ToHtmlStringRGBA(color)).Append('>')
            .Append(Escape(value)).Append("</color>");
    }

    private static string Escape(string value)
    {
        return value.Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;");
    }

    private static bool IsPending(LineState state) => state == LineState.PendingValid || state == LineState.PendingInvalid;
}
