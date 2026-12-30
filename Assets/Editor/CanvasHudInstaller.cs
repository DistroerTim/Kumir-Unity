using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>One-time scene authoring helper. The installed controls remain ordinary editable Canvas objects.</summary>
public static class CanvasHudInstaller
{
    private static readonly Color HudDark = new Color(0.10f, 0.11f, 0.12f, 0.82f);
    private static readonly Color HudGreen = new Color(0.40f, 0.80f, 0.30f, 1f);

    [MenuItem("Tools/Kumir/Install Canvas HUD")]
    public static void Install()
    {
        var scene = OpenSampleScene();
        GameObject canvasObject = GameObject.Find("Canvas");
        GameObject codeFieldObject = GameObject.Find("CodeInputField");
        GameObject runObject = GameObject.Find("Button");
        if (canvasObject == null || codeFieldObject == null || runObject == null)
            throw new System.InvalidOperationException("Canvas, CodeInputField or Run Button was not found in SampleScene.");

        Canvas canvas = canvasObject.GetComponent<Canvas>();
        TMP_InputField input = codeFieldObject.GetComponent<TMP_InputField>();
        Button runButton = runObject.GetComponent<Button>();
        CodeInputUI ui = canvasObject.GetComponent<CodeInputUI>();
        if (canvas == null || input == null || runButton == null || ui == null)
            throw new System.InvalidOperationException("Required Canvas UI components are missing.");

        TMP_Text runLabel = runObject.GetComponentInChildren<TMP_Text>(true);
        Image runImage = runObject.GetComponent<Image>();
        RectTransform codeRect = codeFieldObject.GetComponent<RectTransform>();
        codeRect.anchorMin = new Vector2(0.625f, 0f);
        codeRect.anchorMax = Vector2.one;
        codeRect.offsetMin = Vector2.zero;
        codeRect.offsetMax = Vector2.zero;
        Image codeBackground = codeFieldObject.GetComponent<Image>();
        if (codeBackground != null) codeBackground.color = new Color(0.15f, 0.15f, 0.15f, 0.70f);

        RectTransform runRect = runObject.GetComponent<RectTransform>();
        SetRect(runRect, new Vector2(1f, 0f), new Vector2(1f, 0f),
            new Vector2(1f, 0f), new Vector2(-296f, 14f), new Vector2(164f, 50f));
        runButton.navigation = new Navigation { mode = Navigation.Mode.None };
        if (runImage != null) runImage.color = HudGreen;
        if (runLabel != null)
        {
            runLabel.fontSize = 24f;
            runLabel.fontStyle = FontStyles.Bold;
            runLabel.color = new Color(0.12f, 0.13f, 0.14f, 1f);
        }

        RemoveIfExists(canvas.transform, "Speed Controls");
        RemoveIfExists(canvas.transform, "Code Size Control");

        GameObject speedGroup = CreateUIObject("Speed Controls", canvas.transform);
        RectTransform speedGroupRect = speedGroup.GetComponent<RectTransform>();
        SetRect(speedGroupRect, Vector2.zero, Vector2.zero, Vector2.zero, new Vector2(14f, 14f), new Vector2(228f, 64f));
        Image speedGroupImage = speedGroup.AddComponent<Image>();
        CopySprite(speedGroupImage, runImage);
        speedGroupImage.color = HudDark;
        speedGroupImage.raycastTarget = false;

        Button[] speedButtons = new Button[3];
        string[] speedLabels = { "1х", "2х", "10х" };
        for (int i = 0; i < speedButtons.Length; i++)
        {
            GameObject buttonObject = CreateUIObject($"Speed {speedLabels[i]} Button", speedGroup.transform);
            RectTransform buttonRect = buttonObject.GetComponent<RectTransform>();
            SetRect(buttonRect, Vector2.zero, Vector2.zero, Vector2.zero, new Vector2(i * 76f, 0f), new Vector2(76f, 64f));
            Image image = buttonObject.AddComponent<Image>();
            CopySprite(image, runImage);
            image.color = i == 0 ? HudGreen : HudDark;

            Button button = buttonObject.AddComponent<Button>();
            button.targetGraphic = image;
            button.transition = Selectable.Transition.None;
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            TMP_Text label = CreateLabel(buttonObject.transform, $"Speed {speedLabels[i]} Label", speedLabels[i],
                runLabel, 34f, TextAlignmentOptions.Center, FontStyles.Bold);
            label.raycastTarget = false;
            speedButtons[i] = button;
        }

        GameObject sizeObject = CreateUIObject("Code Size Control", canvas.transform);
        RectTransform sizeRect = sizeObject.GetComponent<RectTransform>();
        SetRect(sizeRect, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f),
            new Vector2(-16f, 24f), new Vector2(270f, 34f));
        Image track = sizeObject.AddComponent<Image>();
        CopySprite(track, runImage);
        track.color = new Color(0.10f, 0.11f, 0.12f, 0.84f);

        Slider slider = sizeObject.AddComponent<Slider>();
        slider.minValue = 50f;
        slider.maxValue = 150f;
        slider.wholeNumbers = true;
        slider.value = 100f;
        slider.direction = Slider.Direction.LeftToRight;
        slider.navigation = new Navigation { mode = Navigation.Mode.None };

        GameObject handleObject = CreateUIObject("Handle", sizeObject.transform);
        RectTransform handleRect = handleObject.GetComponent<RectTransform>();
        SetRect(handleRect, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            Vector2.zero, new Vector2(20f, 42f));
        Image handleImage = handleObject.AddComponent<Image>();
        CopySprite(handleImage, runImage);
        handleImage.color = new Color(0.75f, 0.75f, 0.75f, 1f);
        slider.handleRect = handleRect;
        slider.targetGraphic = handleImage;

        TMP_Text percentage = CreateLabel(sizeObject.transform, "Code Size Percentage", "100%",
            runLabel, 20f, TextAlignmentOptions.Center, FontStyles.Bold);
        RectTransform percentageRect = percentage.rectTransform;
        SetRect(percentageRect, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f),
            new Vector2(-4f, 0f), new Vector2(70f, 34f));
        percentage.raycastTarget = false;

        GameObject robotObject = GameObject.Find("Robot");
        ProgramRunner runner = robotObject != null ? robotObject.GetComponent<ProgramRunner>() : null;
        RobotController robot = runner != null ? runner.GetComponent<RobotController>() : null;
        SerializedObject serializedUI = new SerializedObject(ui);
        serializedUI.FindProperty("inputField").objectReferenceValue = input;
        serializedUI.FindProperty("runButton").objectReferenceValue = runButton;
        serializedUI.FindProperty("runButtonLabel").objectReferenceValue = runLabel;
        serializedUI.FindProperty("programRunner").objectReferenceValue = runner;
        serializedUI.FindProperty("codeSizeSlider").objectReferenceValue = slider;
        serializedUI.FindProperty("codeSizeLabel").objectReferenceValue = percentage;
        serializedUI.FindProperty("robotController").objectReferenceValue = robot;
        SerializedProperty speedArray = serializedUI.FindProperty("speedButtons");
        speedArray.arraySize = speedButtons.Length;
        for (int i = 0; i < speedButtons.Length; i++)
            speedArray.GetArrayElementAtIndex(i).objectReferenceValue = speedButtons[i];
        serializedUI.ApplyModifiedPropertiesWithoutUndo();

        SetupLegacyInputModule();
        InstallRTSCameraOnMainCamera();

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Debug.Log("Installed scene-authored editable Canvas HUD in SampleScene.");
    }

    [MenuItem("Tools/Kumir/Install RTS Camera Controls")]
    public static void InstallRTSCamera()
    {
        var scene = OpenSampleScene();
        bool inputModuleChanged = SetupLegacyInputModule();
        bool cameraAdded = InstallRTSCameraOnMainCamera();
        if (inputModuleChanged || cameraAdded)
        {
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }
    }

    private static UnityEngine.SceneManagement.Scene OpenSampleScene()
    {
        const string scenePath = "Assets/Scenes/SampleScene.unity";
        var scene = EditorSceneManager.GetActiveScene();
        return scene.path == scenePath ? scene : EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
    }

    private static bool InstallRTSCameraOnMainCamera()
    {
        GameObject cameraObject = GameObject.Find("Main Camera");
        if (cameraObject == null)
            throw new System.InvalidOperationException("Main Camera was not found in SampleScene.");
        if (cameraObject.GetComponent<RTSCameraUniversal>() != null) return false;

        Undo.AddComponent<RTSCameraUniversal>(cameraObject);
        EditorUtility.SetDirty(cameraObject);
        return true;
    }

    private static bool SetupLegacyInputModule()
    {
        GameObject eventSystemObject = GameObject.Find("EventSystem");
        if (eventSystemObject == null) return false;

        bool changed = false;
        Component inputSystemModule = eventSystemObject.GetComponent("InputSystemUIInputModule");
        if (inputSystemModule != null)
        {
            Object.DestroyImmediate(inputSystemModule);
            changed = true;
        }

        if (eventSystemObject.GetComponent<StandaloneInputModule>() == null)
        {
            eventSystemObject.AddComponent<StandaloneInputModule>();
            changed = true;
        }

        if (changed) EditorUtility.SetDirty(eventSystemObject);
        return changed;
    }

    private static GameObject CreateUIObject(string name, Transform parent)
    {
        var gameObject = new GameObject(name, typeof(RectTransform));
        gameObject.layer = parent.gameObject.layer;
        gameObject.transform.SetParent(parent, false);
        return gameObject;
    }

    private static TMP_Text CreateLabel(Transform parent, string name, string text,
        TMP_Text template, float size, TextAlignmentOptions alignment, FontStyles style)
    {
        GameObject labelObject = CreateUIObject(name, parent);
        RectTransform rect = labelObject.GetComponent<RectTransform>();
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
        TMP_Text label = labelObject.AddComponent<TextMeshProUGUI>();
        if (template != null) label.font = template.font;
        label.text = text;
        label.fontSize = size;
        label.fontStyle = style;
        label.alignment = alignment;
        label.color = Color.white;
        label.raycastTarget = false;
        return label;
    }

    private static void CopySprite(Image destination, Image source)
    {
        if (source == null) return;
        destination.sprite = source.sprite;
        destination.type = source.type;
        destination.pixelsPerUnitMultiplier = source.pixelsPerUnitMultiplier;
    }

    private static void SetRect(RectTransform rect, Vector2 anchorMin, Vector2 anchorMax,
        Vector2 pivot, Vector2 position, Vector2 size)
    {
        rect.anchorMin = anchorMin;
        rect.anchorMax = anchorMax;
        rect.pivot = pivot;
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
    }

    private static void RemoveIfExists(Transform parent, string name)
    {
        Transform child = parent.Find(name);
        if (child != null) Object.DestroyImmediate(child.gameObject);
    }
}
