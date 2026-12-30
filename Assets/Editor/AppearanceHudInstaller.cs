using System;
using System.IO;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

/// <summary>Authors ordinary, editable scene objects. Nothing is instantiated by the player.</summary>
[InitializeOnLoad]
public static class AppearanceHudInstaller
{
    private const string ScenePath = "Assets/Scenes/SampleScene.unity";
    private const string Request = "Temp/install-appearance-ui.request";
    private static readonly Color Dark = new Color(.10f, .11f, .12f, .94f);
    private static readonly Color ButtonDark = new Color(.16f, .17f, .18f, 1f);
    private static readonly Color Green = new Color(.40f, .80f, .30f, 1f);
    private static TMP_FontAsset font;

    static AppearanceHudInstaller()
    {
        if (File.Exists(Request)) EditorApplication.update += ProcessRequest;
    }

    private static void ProcessRequest()
    {
        if (EditorApplication.isCompiling || EditorApplication.isUpdating || EditorApplication.isPlayingOrWillChangePlaymode) return;
        EditorApplication.update -= ProcessRequest;
        if (!File.Exists(Request)) return;
        File.Delete(Request);
        try { Install(); }
        catch (Exception exception) { Debug.LogException(exception); }
    }

    [MenuItem("Tools/Kumir/Install Appearance UI")]
    public static void Install()
    {
        var scene = EditorSceneManager.GetActiveScene();
        if (scene.isDirty) throw new InvalidOperationException("Save the current scene before installing appearance UI.");
        if (scene.path != ScenePath) scene = EditorSceneManager.OpenScene(ScenePath);
        GameObject canvasObject = GameObject.Find("Canvas");
        GameObject codeObject = GameObject.Find("CodeInputField");
        GameObject groundObject = GameObject.Find("Ground");
        GameObject runObject = GameObject.Find("Button");
        if (canvasObject == null || codeObject == null || groundObject == null || runObject == null)
            throw new InvalidOperationException("Canvas, code, ground or run button is missing.");
        Transform canvas = canvasObject.transform;
        if (canvas.Find("Appearance Settings UI") != null)
            throw new InvalidOperationException("Appearance UI already exists.");
        var input = codeObject.GetComponent<TMP_InputField>();
        var syntax = codeObject.GetComponent<SyntaxHighlightSettings>();
        var codeUI = canvasObject.GetComponent<CodeInputUI>();
        if (input == null || syntax == null || codeUI == null)
            throw new InvalidOperationException("Code editor components are missing.");
        font = input.textComponent.font;

        var scaler = canvasObject.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = .5f;
        var codeRect = codeObject.GetComponent<RectTransform>();
        codeRect.anchorMin = new Vector2(.625f, 0);
        codeRect.anchorMax = Vector2.one;
        codeRect.offsetMin = codeRect.offsetMax = Vector2.zero;
        if (input.textViewport != null)
        {
            input.textViewport.offsetMin = new Vector2(16, 76);
            input.textViewport.offsetMax = new Vector2(-16, -16);
        }
        runObject.transform.SetParent(codeRect, false);
        Place(runObject.GetComponent<RectTransform>(), new Vector2(0, 0), new Vector2(12, 64), new Vector2(150, 52));
        Button settingsButton = MakeButton(codeRect, "Settings Button", "Settings", new Vector2(1, 0), new Vector2(-246, 64), new Vector2(135, 52));
        Button copyButton = MakeButton(codeRect, "Copy Button", "Copy", new Vector2(1, 0), new Vector2(-103, 64), new Vector2(95, 52));
        Transform sizeControl = canvas.Find("Code Size Control");
        if (sizeControl != null) sizeControl.gameObject.SetActive(false);

        var handleObject = Box(canvas, "Code Pane Resize Handle", new Color(.06f, .06f, .06f, .85f));
        var handle = handleObject.GetComponent<RectTransform>();
        handle.anchorMin = new Vector2(.625f, 0);
        handle.anchorMax = new Vector2(.625f, 1);
        handle.pivot = new Vector2(.5f, .5f);
        handle.sizeDelta = new Vector2(12, 0);
        handle.anchoredPosition = Vector2.zero;
        var resizer = handleObject.AddComponent<CodePanelResizer>();
        Assign(resizer, "codePanel", codeRect);
        Assign(resizer, "handle", handle);

        var panel = Box(codeRect, "Appearance Settings UI", Dark);
        Place(panel.GetComponent<RectTransform>(), Vector2.zero, new Vector2(-12, 12), new Vector2(460, 750), new Vector2(1, 0));
        Label(panel.transform, "Settings", new Vector2(0, 1), new Vector2(16, -54), new Vector2(330, 44), 32);
        Button closeSettings = MakeButton(panel.transform, "Close Settings", "×", new Vector2(1, 1), new Vector2(-48, -50), new Vector2(36, 36));
        Label(panel.transform, "Code text size", new Vector2(0, 1), new Vector2(16, -108), new Vector2(150, 32), 20);
        Slider fontSlider = MakeSlider(panel.transform, "Font Size", new Vector2(0, 1), new Vector2(166, -108), new Vector2(158, 32), 50, 150, 100);
        TMP_Text fontLabel = Label(panel.transform, "100%", new Vector2(0, 1), new Vector2(336, -108), new Vector2(90, 32), 20);

        string[] names = { "Command", "Argument", "Loop keyword", "Condition keyword", "Logical AND", "Logical OR", "Wall / free", "Direction", "Invalid line", "Default text", "Ground 1", "Ground 2" };
        var rows = new EditorAppearanceUI.ColorRow[names.Length];
        for (int i = 0; i < names.Length; i++)
        {
            float y = -158 - i * 47;
            Label(panel.transform, names[i], new Vector2(0, 1), new Vector2(16, y), new Vector2(190, 36), 19);
            Button select = MakeButton(panel.transform, names[i] + " Color", "", new Vector2(0, 1), new Vector2(208, y), new Vector2(150, 36));
            Button reset = MakeButton(panel.transform, names[i] + " Reset", "Reset", new Vector2(0, 1), new Vector2(370, y), new Vector2(64, 36));
            rows[i] = new EditorAppearanceUI.ColorRow { select = select, swatch = select.GetComponent<Image>(), reset = reset };
        }

        var picker = Box(canvas, "Color Picker", Dark);
        Place(picker.GetComponent<RectTransform>(), new Vector2(.5f, .5f), Vector2.zero, new Vector2(380, 280));
        Label(picker.transform, "Choose color", new Vector2(0, 1), new Vector2(16, -46), new Vector2(230, 36), 24);
        Button closePicker = MakeButton(picker.transform, "Close Picker", "Done", new Vector2(1, 1), new Vector2(-90, -46), new Vector2(74, 36));
        var preview = Box(picker.transform, "Preview", Color.white).GetComponent<Image>();
        Place(preview.rectTransform, new Vector2(0, 1), new Vector2(16, -90), new Vector2(80, 32));
        TMP_Text hex = Label(picker.transform, "#FFFFFF", new Vector2(0, 1), new Vector2(110, -90), new Vector2(150, 32), 20);
        Slider[] channels = new Slider[3];
        for (int i = 0; i < 3; i++)
        {
            string channel = new[] { "R", "G", "B" }[i];
            float y = -134 - i * 43;
            Label(picker.transform, channel, new Vector2(0, 1), new Vector2(16, y), new Vector2(32, 32), 20);
            channels[i] = MakeSlider(picker.transform, channel, new Vector2(0, 1), new Vector2(52, y), new Vector2(310, 32), 0, 1, 1);
        }
        var controller = canvasObject.AddComponent<EditorAppearanceUI>();
        Assign(controller, "code", input);
        Assign(controller, "codeUI", codeUI);
        Assign(controller, "syntax", syntax);
        Assign(controller, "ground", groundObject.GetComponent<Renderer>());
        Assign(controller, "settingsButton", settingsButton);
        Assign(controller, "closeSettings", closeSettings);
        Assign(controller, "copyButton", copyButton);
        Assign(controller, "closePicker", closePicker);
        Assign(controller, "settingsPanel", panel);
        Assign(controller, "pickerPanel", picker);
        Assign(controller, "fontSlider", fontSlider);
        Assign(controller, "fontLabel", fontLabel);
        Assign(controller, "hexLabel", hex);
        Assign(controller, "preview", preview);
        Assign(controller, "red", channels[0]);
        Assign(controller, "green", channels[1]);
        Assign(controller, "blue", channels[2]);
        var serialized = new SerializedObject(controller);
        var array = serialized.FindProperty("rows");
        array.arraySize = rows.Length;
        for (int i = 0; i < rows.Length; i++)
        {
            var row = array.GetArrayElementAtIndex(i);
            row.FindPropertyRelative("select").objectReferenceValue = rows[i].select;
            row.FindPropertyRelative("swatch").objectReferenceValue = rows[i].swatch;
            row.FindPropertyRelative("reset").objectReferenceValue = rows[i].reset;
        }
        serialized.ApplyModifiedPropertiesWithoutUndo();
        panel.SetActive(false);
        picker.SetActive(false);
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Debug.Log("Appearance UI installed in SampleScene.");
    }

    private static void Assign(UnityEngine.Object target, string field, UnityEngine.Object value)
    {
        var serialized = new SerializedObject(target);
        serialized.FindProperty(field).objectReferenceValue = value;
        serialized.ApplyModifiedPropertiesWithoutUndo();
    }

    private static GameObject Box(Transform parent, string name, Color color)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image));
        go.layer = 5;
        go.transform.SetParent(parent, false);
        go.GetComponent<Image>().color = color;
        return go;
    }

    private static void Place(RectTransform rect, Vector2 anchor, Vector2 position, Vector2 size)
        => Place(rect, anchor, position, size, new Vector2(0, 1));

    private static void Place(RectTransform rect, Vector2 anchor, Vector2 position, Vector2 size, Vector2 pivot)
    {
        rect.anchorMin = rect.anchorMax = anchor;
        rect.pivot = pivot;
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
    }

    private static TMP_Text Label(Transform parent, string text, Vector2 anchor, Vector2 pos, Vector2 size, float fontSize)
    {
        var go = new GameObject(text + " Label", typeof(RectTransform), typeof(TextMeshProUGUI));
        go.layer = 5;
        go.transform.SetParent(parent, false);
        Place(go.GetComponent<RectTransform>(), anchor, pos, size);
        var label = go.GetComponent<TextMeshProUGUI>();
        label.font = font;
        label.text = text;
        label.fontSize = fontSize;
        label.color = Color.white;
        label.alignment = TextAlignmentOptions.MidlineLeft;
        label.raycastTarget = false;
        return label;
    }

    private static Button MakeButton(Transform parent, string name, string text, Vector2 anchor, Vector2 pos, Vector2 size)
    {
        var go = Box(parent, name, ButtonDark);
        Place(go.GetComponent<RectTransform>(), anchor, pos, size);
        var button = go.AddComponent<Button>();
        button.targetGraphic = go.GetComponent<Image>();
        button.navigation = new Navigation { mode = Navigation.Mode.None };
        if (text.Length > 0)
        {
            var label = Label(go.transform, text, Vector2.zero, Vector2.zero, Vector2.zero, 20);
            label.rectTransform.anchorMin = Vector2.zero;
            label.rectTransform.anchorMax = Vector2.one;
            label.rectTransform.offsetMin = label.rectTransform.offsetMax = Vector2.zero;
            label.alignment = TextAlignmentOptions.Center;
        }
        return button;
    }

    private static Slider MakeSlider(Transform parent, string name, Vector2 anchor, Vector2 pos, Vector2 size, float min, float max, float value)
    {
        var root = Box(parent, name, ButtonDark);
        Place(root.GetComponent<RectTransform>(), anchor, pos, size);
        var slider = root.AddComponent<Slider>();
        var area = new GameObject("Handle Area", typeof(RectTransform));
        area.transform.SetParent(root.transform, false);
        var areaRect = area.GetComponent<RectTransform>();
        areaRect.anchorMin = Vector2.zero;
        areaRect.anchorMax = Vector2.one;
        areaRect.offsetMin = new Vector2(12, 0);
        areaRect.offsetMax = new Vector2(-12, 0);
        var handle = Box(area.transform, "Handle", Green);
        var handleRect = handle.GetComponent<RectTransform>();
        handleRect.anchorMin = new Vector2(0, 0);
        handleRect.anchorMax = new Vector2(0, 1);
        handleRect.anchoredPosition = Vector2.zero;
        handleRect.sizeDelta = new Vector2(20, 0);
        slider.handleRect = handleRect;
        slider.targetGraphic = handle.GetComponent<Image>();
        slider.minValue = min;
        slider.maxValue = max;
        slider.value = value;
        slider.navigation = new Navigation { mode = Navigation.Mode.None };
        return slider;
    }
}

