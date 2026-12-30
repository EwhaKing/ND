using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// 프로젝트의 모든 TMP 글꼴을 메인 / UI / 타이틀로 나눠 한 번에 바꾸는 에디터 도구.
/// 메뉴: Tools > 글꼴 전체 교체
/// 대상: Assets 안의 프리팹과 씬 (TextMesh Pro 폴더 제외)
///
/// 자기나 부모 오브젝트의 이름으로 구분한다. 위에서부터 먼저 맞는 쪽을 따른다.
/// 1. 타이틀: 타이틀 이름이 들어 있는 글자 (챕터 제목 같은 연출)
/// 2. UI: UI 이름이 들어 있는 글자 (메뉴, 설정, 저장창 등)
/// 3. 메인: 나머지 전부 (대사, 단서 내용, 선택지 등)
/// </summary>
public class FontReplacer : EditorWindow
{
    // 창을 열 때 자동으로 넣을 글꼴 파일 이름. 비워두면 직접 끌어다 넣는다. 예: "MyFont SDF"
    private const string FontFolder = "Assets/TextMesh Pro/Fonts/";
    private const string MainFontFile = "";
    private const string UIFontFile = "";
    private const string TitleFontFile = "";

    private enum Group { Main, UI, Title }

    [SerializeField] private TMP_FontAsset mainFont;
    [SerializeField] private TMP_FontAsset uiFont;
    [SerializeField] private TMP_FontAsset titleFont;
    [SerializeField] private string uiNames =
        "Menu, Settings, Save&Load, SkipCheck, MainInventoryPanel, FinishButton, " +
        "CoreCountText, ProgressRateText, LifeText, TutorialUI, ClueDetailManager";
    [SerializeField] private string titleNames = "ChapterTitle";

    private Vector2 scroll;
    private string report = "";
    private string[] uiKeys = new string[0];
    private string[] titleKeys = new string[0];

    [MenuItem("Tools/글꼴 전체 교체")]
    private static void Open()
    {
        GetWindow<FontReplacer>("글꼴 전체 교체");
    }

    private void OnEnable()
    {
        if (mainFont == null) mainFont = LoadFont(MainFontFile);
        if (uiFont == null) uiFont = LoadFont(UIFontFile);
        if (titleFont == null) titleFont = LoadFont(TitleFontFile);
    }

    private static TMP_FontAsset LoadFont(string fileName)
    {
        if (string.IsNullOrEmpty(fileName)) return null;

        TMP_FontAsset font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontFolder + fileName + ".asset");
        if (font == null) Debug.LogWarning($"[FontReplacer] {FontFolder}{fileName}.asset 파일을 찾지 못했습니다.");
        return font;
    }

    private void OnGUI()
    {
        EditorGUILayout.HelpBox("바꾸기 전에 지금 작업을 커밋해 두세요. 되돌리기(Ctrl+Z)가 되지 않습니다.", MessageType.Warning);

        mainFont = FontField("메인 글꼴 (대사, 단서)", mainFont);
        uiFont = FontField("UI 글꼴", uiFont);
        titleFont = FontField("타이틀 글꼴", titleFont);

        EditorGUILayout.LabelField("UI 오브젝트 이름");
        uiNames = EditorGUILayout.TextArea(uiNames);
        EditorGUILayout.LabelField("타이틀 오브젝트 이름");
        titleNames = EditorGUILayout.TextArea(titleNames);

        EditorGUILayout.HelpBox(
            "이름이 들어간 오브젝트와 그 아래 글자가 UI / 타이틀로 분류되고, 나머지는 모두 메인입니다.\n" +
            "여러 개면 쉼표로 나눠 적으세요. 글꼴 칸을 비워두면 그쪽 글자는 건드리지 않습니다.", MessageType.Info);

        bool hasFont = mainFont != null || uiFont != null || titleFont != null;
        using (new EditorGUI.DisabledScope(!hasFont || EditorApplication.isPlayingOrWillChangePlaymode))
        {
            if (GUILayout.Button("1. 몇 개가 바뀌는지 미리 보기")) Run(false);
            if (GUILayout.Button("2. 전체 교체") &&
                EditorUtility.DisplayDialog("글꼴 전체 교체",
                    $"메인: {NameOf(mainFont)}\nUI: {NameOf(uiFont)}\n타이틀: {NameOf(titleFont)}\n\n이대로 바꿀까요?", "바꾸기", "취소"))
            {
                Run(true);
            }
        }

        scroll = EditorGUILayout.BeginScrollView(scroll);
        EditorGUILayout.TextArea(report, GUILayout.ExpandHeight(true));
        EditorGUILayout.EndScrollView();
    }

    private static TMP_FontAsset FontField(string label, TMP_FontAsset font)
    {
        return (TMP_FontAsset)EditorGUILayout.ObjectField(label, font, typeof(TMP_FontAsset), false);
    }

    private static string[] SplitNames(string names)
    {
        return names.Split(',').Select(key => key.Trim()).Where(key => key.Length > 0).ToArray();
    }

    private void Run(bool apply)
    {
        // 저장 안 한 씬이 있으면 먼저 물어본다
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

        uiKeys = SplitNames(uiNames);
        titleKeys = SplitNames(titleNames);

        SceneSetup[] openedScenes = EditorSceneManager.GetSceneManagerSetup();
        List<string> lines = new List<string>();
        List<string>[] members = { new List<string>(), new List<string>(), new List<string>() };
        int[] total = new int[3];

        try
        {
            // 프리팹을 먼저 바꿔야 씬에 놓인 프리팹이 자동으로 따라온다
            foreach (string path in FindPaths("t:Prefab"))
            {
                GameObject root = PrefabUtility.LoadPrefabContents(path);
                int[] count = new int[3];
                Replace(root.GetComponentsInChildren<TMP_Text>(true), apply, count, members);
                if (apply && count.Sum() > 0) PrefabUtility.SaveAsPrefabAsset(root, path);
                PrefabUtility.UnloadPrefabContents(root);

                AddLine(lines, path, count);
                for (int i = 0; i < total.Length; i++) total[i] += count[i];
            }

            foreach (string path in FindPaths("t:Scene"))
            {
                Scene scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
                int[] count = new int[3];
                foreach (GameObject root in scene.GetRootGameObjects())
                    Replace(root.GetComponentsInChildren<TMP_Text>(true), apply, count, members);

                if (apply && count.Sum() > 0)
                {
                    EditorSceneManager.MarkSceneDirty(scene);
                    EditorSceneManager.SaveScene(scene);
                }

                AddLine(lines, path, count);
                for (int i = 0; i < total.Length; i++) total[i] += count[i];
            }

            if (apply)
            {
                if (mainFont != null) SetDefaultFont();
                AssetDatabase.SaveAssets();
            }
        }
        finally
        {
            // 원래 열려 있던 씬으로 돌아간다
            if (openedScenes.Length > 0 && openedScenes.All(s => !string.IsNullOrEmpty(s.path)))
                EditorSceneManager.RestoreSceneManagerSetup(openedScenes);
        }

        report = (apply ? "교체 완료" : "바뀔 글자") + ": " + Describe(total) + "\n\n" + string.Join("\n", lines);
        foreach (Group group in new[] { Group.Title, Group.UI, Group.Main })
        {
            List<string> paths = members[(int)group];
            if (paths.Count == 0) continue;
            report += $"\n\n[{LabelOf(group)}(으)로 분류된 글자]\n" + string.Join("\n", paths.Distinct());
        }
        Debug.Log("[FontReplacer] " + report);
    }

    private void Replace(TMP_Text[] texts, bool apply, int[] count, List<string>[] members)
    {
        foreach (TMP_Text text in texts)
        {
            Group group = GroupOf(text.transform);
            members[(int)group].Add(PathOf(text.transform));

            TMP_FontAsset newFont = group == Group.Title ? titleFont : group == Group.UI ? uiFont : mainFont;
            if (newFont == null) continue;

            SerializedObject data = new SerializedObject(text);
            SerializedProperty font = data.FindProperty("m_fontAsset");
            SerializedProperty material = data.FindProperty("m_sharedMaterial");

            // 프리팹에서 온 글자는 프리팹 쪽에서 바뀌므로 건너뛴다.
            // 여기서 따로 글꼴을 지정했거나, 놓인 자리 때문에 분류가 달라진 경우만 바꾼다
            if (PrefabUtility.IsPartOfPrefabInstance(text) && !font.prefabOverride && !material.prefabOverride)
            {
                TMP_Text source = PrefabUtility.GetCorrespondingObjectFromSource(text);
                if (source == null || GroupOf(source.transform) == group) continue;
            }

            if (font.objectReferenceValue == newFont && material.objectReferenceValue == newFont.material) continue;

            count[(int)group]++;
            if (!apply) continue;

            font.objectReferenceValue = newFont;
            material.objectReferenceValue = newFont.material;
            data.ApplyModifiedPropertiesWithoutUndo();
        }
    }

    private Group GroupOf(Transform target)
    {
        if (HasName(target, titleKeys)) return Group.Title;
        if (HasName(target, uiKeys)) return Group.UI;
        return Group.Main;
    }

    // 자기부터 맨 위 부모까지 이름을 확인한다
    private static bool HasName(Transform target, string[] keys)
    {
        for (Transform current = target; current != null; current = current.parent)
        {
            string objectName = current.name;
            if (keys.Any(key => objectName.IndexOf(key, StringComparison.OrdinalIgnoreCase) >= 0)) return true;
        }
        return false;
    }

    // 앞으로 새로 만드는 텍스트는 메인 글꼴로 시작하게 한다
    private void SetDefaultFont()
    {
        if (TMP_Settings.instance == null) return;

        SerializedObject settings = new SerializedObject(TMP_Settings.instance);
        SerializedProperty font = settings.FindProperty("m_defaultFontAsset");
        if (font == null) return;

        font.objectReferenceValue = mainFont;
        settings.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(TMP_Settings.instance);
    }

    private static IEnumerable<string> FindPaths(string filter)
    {
        return AssetDatabase.FindAssets(filter, new[] { "Assets" })
            .Select(guid => AssetDatabase.GUIDToAssetPath(guid))
            .Where(path => !path.StartsWith("Assets/TextMesh Pro/"))
            .Distinct()
            .OrderBy(path => path)
            .ToList();
    }

    private static void AddLine(List<string> lines, string path, int[] count)
    {
        if (count.Sum() > 0) lines.Add(Describe(count) + "  " + path);
    }

    private static string Describe(int[] count)
    {
        return $"메인 {count[(int)Group.Main]}개, UI {count[(int)Group.UI]}개, 타이틀 {count[(int)Group.Title]}개";
    }

    private static string LabelOf(Group group)
    {
        return group == Group.Main ? "메인" : group == Group.UI ? "UI" : "타이틀";
    }

    private static string PathOf(Transform target)
    {
        string path = target.name;
        for (Transform current = target.parent; current != null; current = current.parent)
            path = current.name + "/" + path;
        return path;
    }

    private static string NameOf(TMP_FontAsset font)
    {
        return font != null ? font.name : "(바꾸지 않음)";
    }
}