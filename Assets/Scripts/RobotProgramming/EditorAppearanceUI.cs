using System;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

/// <summary>Connects the editable Canvas controls to the code editor and ground renderer.</summary>
public sealed class EditorAppearanceUI : MonoBehaviour
{
    [Serializable]
    public sealed class ColorRow
    {
        public Button select;
        public Image swatch;
        public Button reset;
    }

    [SerializeField] private TMP_InputField code;
    [SerializeField] private CodeInputUI codeUI;
    [SerializeField] private SyntaxHighlightSettings syntax;
    [SerializeField] private Renderer ground;
    [SerializeField] private string firstProperty = "_First_color";
    [SerializeField] private string secondProperty = "_Second_color";
    [SerializeField] private Button settingsButton, closeSettings, copyButton, closePicker;
    [SerializeField] private GameObject settingsPanel, pickerPanel;
    [SerializeField] private Slider fontSlider, red, green, blue;
    [SerializeField] private TMP_Text fontLabel, hexLabel;
    [SerializeField] private Image preview;
    [SerializeField] private ColorRow[] rows;

    private Color[] initial, current;
    private UnityAction[] selectActions, resetActions;
    private MaterialPropertyBlock block;
    private int selected = -1;
    private bool syncing;
    private const int SyntaxCount = 10;
    private const string PreferencesKey = "Kumir.Appearance.v1";

    [Serializable]
    private sealed class AppearancePreferences
    {
        public Color[] colors;
        public float fontPercent;
    }

    private bool loaded;
    private bool pendingSave;
    private float saveAt;

    private void Awake()
    {
        initial = new Color[SyntaxCount + 2];
        current = new Color[initial.Length];
        for (int i = 0; i < SyntaxCount; i++)
            initial[i] = syntax.GetColor((SyntaxHighlightSettings.ColorSlot)i);
        block = new MaterialPropertyBlock();
        if (ground != null && ground.sharedMaterial != null)
        {
            Material material = ground.sharedMaterial;
            ground.GetPropertyBlock(block);
            initial[10] = material.HasProperty(firstProperty) ? material.GetColor(firstProperty) : Color.white;
            initial[11] = material.HasProperty(secondProperty) ? material.GetColor(secondProperty) : Color.gray;
        }
        Array.Copy(initial, current, initial.Length);
        settingsPanel.SetActive(false);
        pickerPanel.SetActive(false);
        settingsButton.onClick.AddListener(ToggleSettings);
        closeSettings.onClick.AddListener(CloseSettings);
        copyButton.onClick.AddListener(CopyCode);
        closePicker.onClick.AddListener(ClosePicker);
        fontSlider.onValueChanged.AddListener(ChangeFont);
        red.onValueChanged.AddListener(ChangeChannel);
        green.onValueChanged.AddListener(ChangeChannel);
        blue.onValueChanged.AddListener(ChangeChannel);
        selectActions = new UnityAction[rows.Length];
        resetActions = new UnityAction[rows.Length];
        for (int i = 0; i < rows.Length; i++)
        {
            int index = i;
            selectActions[i] = () => OpenPicker(index);
            resetActions[i] = () => SetColor(index, initial[index]);
            rows[i].select.onClick.AddListener(selectActions[i]);
            rows[i].reset.onClick.AddListener(resetActions[i]);
            RefreshSwatch(i);
        }
    }

    private void Update()
    {
        if (codeUI != null && !Mathf.Approximately(fontSlider.value, codeUI.CodeSizePercent))
        {
            SyncFont();
            if (loaded) SavePreferences();
        }
        if (pendingSave && Time.unscaledTime >= saveAt) FlushPreferences();
    }

    private void Start()
    {
        if (PlayerPrefs.HasKey(PreferencesKey))
        {
            try
            {
                var prefs = JsonUtility.FromJson<AppearancePreferences>(PlayerPrefs.GetString(PreferencesKey));
                if (prefs != null && prefs.colors != null && prefs.colors.Length == current.Length)
                {
                    for (int i = 0; i < current.Length; i++) SetColor(i, prefs.colors[i]);
                    codeUI.SetCodeSizePercent(Mathf.Clamp(prefs.fontPercent, fontSlider.minValue, fontSlider.maxValue));
                }
            }
            catch (Exception exception)
            {
                Debug.LogWarning("Не удалось загрузить настройки интерфейса: " + exception.Message, this);
            }
        }
        SyncFont();
        loaded = true;
    }

    private void SavePreferences()
    {
        if (!loaded) return;
        pendingSave = true;
        saveAt = Time.unscaledTime + 0.4f;
    }

    private void FlushPreferences()
    {
        if (!pendingSave) return;
        var prefs = new AppearancePreferences { colors = current, fontPercent = codeUI.CodeSizePercent };
        PlayerPrefs.SetString(PreferencesKey, JsonUtility.ToJson(prefs));
        PlayerPrefs.Save();
        pendingSave = false;
    }

    private void OnApplicationPause(bool paused) { if (paused) FlushPreferences(); }
    private void OnApplicationQuit() => FlushPreferences();

    private void SyncFont()
    {
        fontSlider.SetValueWithoutNotify(codeUI.CodeSizePercent);
        fontLabel.text = $"{Mathf.RoundToInt(codeUI.CodeSizePercent)}%";
    }

    private void ChangeFont(float value)
    {
        codeUI.SetCodeSizePercent(value);
        fontLabel.text = $"{Mathf.RoundToInt(value)}%";
        SavePreferences();
    }

    private void ToggleSettings()
    {
        if (settingsPanel.activeSelf) CloseSettings();
        else
        {
            SyncFont();
            settingsPanel.SetActive(true);
        }
    }

    private void CloseSettings()
    {
        ClosePicker();
        settingsPanel.SetActive(false);
    }

    private void CopyCode()
    {
        GUIUtility.systemCopyBuffer = code.text;
    }

    private void OpenPicker(int index)
    {
        selected = index;
        Color color = current[index];
        syncing = true;
        red.SetValueWithoutNotify(color.r);
        green.SetValueWithoutNotify(color.g);
        blue.SetValueWithoutNotify(color.b);
        syncing = false;
        RefreshPreview(color);
        pickerPanel.SetActive(true);
    }

    private void ClosePicker()
    {
        selected = -1;
        pickerPanel.SetActive(false);
    }

    private void ChangeChannel(float _)
    {
        if (syncing || selected < 0) return;
        Color color = new Color(red.value, green.value, blue.value, current[selected].a);
        SetColor(selected, color);
        RefreshPreview(color);
    }

    private void RefreshPreview(Color color)
    {
        preview.color = color;
        hexLabel.text = "#" + ColorUtility.ToHtmlStringRGB(color);
    }

    private void SetColor(int index, Color color)
    {
        current[index] = color;
        if (index < SyntaxCount) syntax.SetColor((SyntaxHighlightSettings.ColorSlot)index, color);
        else if (ground != null)
        {
            ground.GetPropertyBlock(block);
            block.SetColor(index == 10 ? firstProperty : secondProperty, color);
            ground.SetPropertyBlock(block);
        }
        RefreshSwatch(index);
        SavePreferences();
    }

    private void RefreshSwatch(int index) => rows[index].swatch.color = current[index];

    private void OnDestroy()
    {
        FlushPreferences();
        if (settingsButton != null) settingsButton.onClick.RemoveListener(ToggleSettings);
        if (closeSettings != null) closeSettings.onClick.RemoveListener(CloseSettings);
        if (copyButton != null) copyButton.onClick.RemoveListener(CopyCode);
        if (closePicker != null) closePicker.onClick.RemoveListener(ClosePicker);
        if (fontSlider != null) fontSlider.onValueChanged.RemoveListener(ChangeFont);
        if (red != null) red.onValueChanged.RemoveListener(ChangeChannel);
        if (green != null) green.onValueChanged.RemoveListener(ChangeChannel);
        if (blue != null) blue.onValueChanged.RemoveListener(ChangeChannel);
        if (rows == null || selectActions == null) return;
        for (int i = 0; i < rows.Length; i++)
        {
            rows[i].select.onClick.RemoveListener(selectActions[i]);
            rows[i].reset.onClick.RemoveListener(resetActions[i]);
        }
    }
}
