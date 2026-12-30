using TMPro;
using UnityEngine;

/// <summary>Inserts block indentation on Enter and removes one level on Shift+Tab.</summary>
[DefaultExecutionOrder(11000)]
public sealed class CodeEditorIndentation : MonoBehaviour
{
    [SerializeField] private TMP_InputField inputField;

    private readonly IBlockHeaderParser[] blockHeaderParsers =
    {
        new WhileHeaderParser(),
        new LoopHeaderParser(),
        new IfHeaderParser()
    };

    private void Awake()
    {
        if (inputField == null) inputField = GetComponent<TMP_InputField>();
    }

    private void LateUpdate()
    {
        if (inputField == null || !inputField.isFocused) return;
        bool shiftPressed = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
        if (Input.GetKeyDown(KeyCode.Tab))
        {
            if (shiftPressed) RemoveOneIndentLevel();
            else InsertTabAtCaret();
        }
        else if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter))
            InsertIndentAfterNewline();
    }

    private void InsertIndentAfterNewline()
    {
        string text = inputField.text;
        int caret = Mathf.Clamp(inputField.caretPosition, 0, text.Length);
        if (caret == 0 || text[caret - 1] != '\n') return;

        int lineEnd = caret - 1;
        int previousBreak = lineEnd > 0 ? text.LastIndexOf('\n', lineEnd - 1) : -1;
        int lineStart = previousBreak + 1;
        string previousLine = text.Substring(lineStart, lineEnd - lineStart);
        int indent = 0;
        while (indent < previousLine.Length && previousLine[indent] == '\t') indent++;

        string content = previousLine.Substring(indent).TrimEnd();
        if (LanguageWords.Is(content, "иначе", "else") || IsValidBlockHeader(content, indent))
            indent++;
        if (indent == 0) return;

        string tabs = new string('\t', indent);
        inputField.text = text.Insert(caret, tabs);
        inputField.caretPosition = caret + tabs.Length;
    }

    private bool IsValidBlockHeader(string text, int indent)
    {
        var line = new ProgramLine(text, 1, indent);
        foreach (IBlockHeaderParser parser in blockHeaderParsers)
        {
            if (parser.IsCandidate(text)) return parser.Parse(line).Success;
        }
        return false;
    }

    private void RemoveOneIndentLevel()
    {
        string text = inputField.text;
        int caret = Mathf.Clamp(inputField.caretPosition, 0, text.Length);
        int previousBreak = caret > 0 ? text.LastIndexOf('\n', caret - 1) : -1;
        int lineStart = previousBreak + 1;
        if (lineStart >= text.Length || text[lineStart] != '\t') return;

        inputField.text = text.Remove(lineStart, 1);
        inputField.caretPosition = Mathf.Max(lineStart, caret - 1);
    }

    private void InsertTabAtCaret()
    {
        string text = inputField.text;
        int start = Mathf.Clamp(inputField.caretPosition, 0, text.Length);
        int end = start;
        int selectionAnchor = inputField.selectionAnchorPosition;
        int selectionFocus = inputField.selectionFocusPosition;
        if (selectionAnchor != selectionFocus)
        {
            start = Mathf.Clamp(selectionAnchor, 0, text.Length);
            end = Mathf.Clamp(selectionFocus, 0, text.Length);
            if (start > end)
            {
                int swap = start;
                start = end;
                end = swap;
            }
        }

        inputField.text = text.Remove(start, end - start).Insert(start, "\t");
        inputField.caretPosition = start + 1;
        inputField.selectionAnchorPosition = start + 1;
        inputField.selectionFocusPosition = start + 1;
    }
}
