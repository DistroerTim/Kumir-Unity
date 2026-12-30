using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

/// <summary>Connects scene-authored Canvas controls to the code editor and robot.</summary>
public sealed class CodeInputUI : MonoBehaviour
{
    [Header("Program controls")]
    [SerializeField] private TMP_InputField inputField;
    [SerializeField, Min(0.1f)] private float codeScrollSensitivity = 3f;
    [SerializeField] private Button runButton;
    [SerializeField] private TMP_Text runButtonLabel;
    [SerializeField] private ProgramRunner programRunner;
    [SerializeField] private string runText = "Run";
    [SerializeField] private string stopText = "Stop";

    [Header("Code size controls")]
    [SerializeField] private Slider codeSizeSlider;
    [SerializeField] private TMP_Text codeSizeLabel;

    [Header("Robot speed controls")]
    [SerializeField] private Button[] speedButtons = new Button[3];
    [SerializeField] private RobotController robotController;

    private readonly float[] speedValues = { 1f, 2f, 10f };
    private UnityAction[] speedHandlers;
    private float baseCodeFontSize;

    private void Update()
    {
        if (Input.GetKeyDown(KeyCode.F1)) OpenLanguageGuide();
    }

    public void OpenLanguageGuide()
    {
        string path = System.IO.Path.Combine(Application.streamingAssetsPath, "robot-language-guide.html");
        if (!System.IO.File.Exists(path))
        {
            Debug.LogWarning("Руководство по языку робота не найдено: " + path, this);
            return;
        }
        Application.OpenURL(new System.Uri(path).AbsoluteUri);
    }

    private void Awake()
    {
        if (inputField != null)
        {
            inputField.lineType = TMP_InputField.LineType.MultiLineNewline;
            inputField.scrollSensitivity = codeScrollSensitivity;
        }
        if (inputField == null) Debug.LogError("CodeInputUI: не назначен TMP_InputField.", this);
        if (runButton == null) Debug.LogError("CodeInputUI: не назначена кнопка запуска.", this);
        if (programRunner == null) Debug.LogError("CodeInputUI: не назначен ProgramRunner.", this);
        if (codeSizeSlider == null) Debug.LogError("CodeInputUI: не назначен слайдер размера кода.", this);
        if (robotController == null && programRunner != null)
            robotController = programRunner.GetComponent<RobotController>();
        if (runButtonLabel == null && runButton != null)
            runButtonLabel = runButton.GetComponentInChildren<TMP_Text>(true);

        baseCodeFontSize = inputField != null && inputField.textComponent != null
            ? inputField.textComponent.fontSize
            : 54f;

        if (codeSizeSlider != null)
        {
            codeSizeSlider.onValueChanged.AddListener(OnCodeSizeChanged);
            OnCodeSizeChanged(codeSizeSlider.value);
        }

        if (robotController != null) robotController.SetSpeedMultiplier(speedValues[0]);
        RefreshSpeedButtons(0);
        RefreshButtonLabel();
    }

    private void OnEnable()
    {
        if (runButton != null) runButton.onClick.AddListener(RunProgram);
        if (programRunner != null) programRunner.StatusChanged += OnProgramStatusChanged;
        if (speedButtons == null) return;

        speedHandlers = new UnityAction[speedButtons.Length];
        for (int i = 0; i < speedButtons.Length; i++)
        {
            if (speedButtons[i] == null) continue;
            int buttonIndex = i;
            speedHandlers[i] = () => SelectSpeed(buttonIndex);
            speedButtons[i].onClick.AddListener(speedHandlers[i]);
        }
    }

    private void OnDisable()
    {
        if (runButton != null) runButton.onClick.RemoveListener(RunProgram);
        if (programRunner != null) programRunner.StatusChanged -= OnProgramStatusChanged;
        if (speedButtons == null) return;

        if (speedHandlers == null) return;
        for (int i = 0; i < speedButtons.Length; i++)
            if (speedButtons[i] != null && speedHandlers[i] != null)
                speedButtons[i].onClick.RemoveListener(speedHandlers[i]);
    }

    public void RunProgram()
    {
        if (programRunner == null) return;
        if (programRunner.IsRunning)
        {
            programRunner.StopAndReset();
            return;
        }

        if (inputField != null) programRunner.Run(inputField.text);
        RefreshButtonLabel();
    }

    public void StopProgram()
    {
        if (programRunner != null) programRunner.StopAndReset();
    }

    private void OnProgramStatusChanged(string _)
    {
        RefreshButtonLabel();
    }

    private void RefreshButtonLabel()
    {
        if (runButtonLabel != null && programRunner != null)
            runButtonLabel.text = programRunner.IsRunning ? stopText : runText;
    }

    private void OnCodeSizeChanged(float percent)
    {
        if (inputField != null && inputField.textComponent != null)
            inputField.textComponent.fontSize = baseCodeFontSize * percent / 100f;
        if (codeSizeLabel != null) codeSizeLabel.text = $"{Mathf.RoundToInt(percent)}%";
    }

    public float CodeSizePercent => codeSizeSlider != null ? codeSizeSlider.value : 100f;

    public void SetCodeSizePercent(float percent)
    {
        if (codeSizeSlider != null) codeSizeSlider.value = percent;
    }

    private void SelectSpeed(int index)
    {
        if (index < 0 || index >= speedValues.Length) return;
        if (robotController != null) robotController.SetSpeedMultiplier(speedValues[index]);
        RefreshSpeedButtons(index);
    }

    private void RefreshSpeedButtons(int selectedIndex)
    {
        if (speedButtons == null) return;
        for (int i = 0; i < speedButtons.Length; i++)
        {
            if (speedButtons[i] == null) continue;
            Image image = speedButtons[i].targetGraphic as Image;
            if (image != null)
                image.color = i == selectedIndex
                    ? new Color(0.40f, 0.80f, 0.30f, 1f)
                    : new Color(0.10f, 0.11f, 0.12f, 0.82f);
        }
    }
}
