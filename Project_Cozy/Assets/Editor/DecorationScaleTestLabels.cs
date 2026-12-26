using System.Collections.Generic;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>장식 크기 비교 씬의 Scene/Game 뷰에만 시트 행 번호를 표시합니다.</summary>
[InitializeOnLoad]
internal static class DecorationScaleTestLabels
{
    private const string ScenePath = "Assets/Scenes/ArtSample/DecorationScaleTest.unity";
    private const string FontPath = "Assets/TextMesh Pro/Resources/Fonts & Materials/LiberationSans SDF.asset";

    // 'Cozy 장식배경'의 장식 탭 행 번호. 씬 배치 순서와 독립적으로 테마까지 구분합니다.
    private static readonly Dictionary<string, int> SheetRows = new()
    {
        ["RoomOfAstronomer_Observatory_Bookcase"] = 2,
        ["RoomOfAstronomer_Observatory_Desk"] = 3,
        ["RoomOfAstronomer_Observatory_Globe"] = 4,
        ["RoomOfAstronomer_Observatory_MoonChair"] = 5,
        ["RoomOfAstronomer_Observatory_Telescope"] = 6,
        ["RoomOfAstronomer_Desk"] = 7,
        ["ToyShop_PatchworkBunny"] = 8,
        ["ToyShop_PullDuck"] = 9,
        ["ToyShop_Robot"] = 10,
        ["ToyShop_RockingHorse"] = 11,
        ["ToyShop_StarDisplay"] = 12,
        ["ToyShop_Train"] = 13,
        ["OldFashionedTheater_DoubleSeat"] = 14,
        ["OldFashionedTheater_Popcorn"] = 15,
        ["OldFashionedTheater_PopcornCart"] = 16,
        ["OldFashionedTheater_PosterStand"] = 17,
        ["OldFashionedTheater_Projector"] = 18,
        ["OldFashionedTheater_PropSword"] = 19,
        ["OldFashionedTheater_SingleSeat"] = 20,
        ["OldFashionedTheater_Soda"] = 21,
        ["OldFashionedTheater_StarFrame"] = 22,
        ["OldFashionedTheater_Ticket"] = 23,
        ["OldFashionedTheater_TicketCounter"] = 24,
        ["BedsideCabinet"] = 25,
        ["FlowerVase"] = 26,
        ["LandscapeFrame"] = 27,
        ["LiddedBasket"] = 28,
        ["OvalFrame"] = 29,
        ["OvalMirror"] = 30,
        ["PottedPlantBushy"] = 31,
        ["PottedPlantTall"] = 32,
        ["RoundTable"] = 33,
        ["Teapot"] = 34,
        ["ThrowPillow"] = 35,
        ["WallClock"] = 36,
        ["WoodenBench"] = 37,
        ["CozyLoveseat"] = 38,
    };

    private static readonly List<GameObject> Labels = new();
    private static Material labelMaterial;

    static DecorationScaleTestLabels()
    {
        EditorApplication.delayCall += Refresh;
        EditorSceneManager.activeSceneChangedInEditMode += (_, _) => Refresh();
        EditorSceneManager.sceneOpened += (_, _) => Refresh();
        EditorSceneManager.sceneSaved += scene => { if (scene.path == ScenePath) Refresh(); };
        EditorApplication.playModeStateChanged += OnPlayModeChanged;
        AssemblyReloadEvents.beforeAssemblyReload += Clear;
        EditorApplication.quitting += Clear;
    }

    private static void OnPlayModeChanged(PlayModeStateChange state)
    {
        if (state is PlayModeStateChange.ExitingEditMode or PlayModeStateChange.ExitingPlayMode)
            Clear();
        else
            Refresh();
    }

    private static void Refresh()
    {
        Clear();
        Scene scene = SceneManager.GetActiveScene();
        if (!scene.isLoaded || scene.path != ScenePath) return;

        TMP_FontAsset font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontPath);
        // 어두운 Scene 뷰에서도 숫자가 보이도록 미리보기 전용 재질 하나만 공유합니다.
        labelMaterial = new Material(font.material) { hideFlags = HideFlags.HideAndDontSave };
        labelMaterial.EnableKeyword("OUTLINE_ON");
        labelMaterial.SetColor("_OutlineColor", new Color32(255, 246, 223, 255));
        labelMaterial.SetFloat("_OutlineWidth", 0.28f);
        labelMaterial.SetFloat("_FaceDilate", 0.21f);
        foreach (GameObject group in scene.GetRootGameObjects())
        foreach (Transform item in group.transform)
        {
            if (!SheetRows.TryGetValue(item.name, out int row) ||
                !item.TryGetComponent(out SpriteRenderer sprite)) continue;

            // 프리팹의 배율을 상속하지 않고, 씬을 저장해도 남지 않는 미리보기입니다.
            GameObject label = EditorUtility.CreateGameObjectWithHideFlags(
                $"Sheet row {row}", HideFlags.HideAndDontSave, typeof(RectTransform), typeof(TextMeshPro));
            Labels.Add(label);
            var text = label.GetComponent<TextMeshPro>();
            text.font = font;
            text.fontSharedMaterial = labelMaterial;
            text.fontSize = 4.6f;
            text.fontStyle = FontStyles.Bold;
            text.color = new Color32(92, 56, 40, 255);
            text.alignment = TextAlignmentOptions.Center;
            text.rectTransform.sizeDelta = new Vector2(1f, 0.6f);
            text.text = row.ToString();
            text.ForceMeshUpdate();
            Bounds bounds = sprite.bounds;
            label.transform.position = new Vector3(bounds.center.x, bounds.max.y + 0.29f, -0.1f)
                                       - text.textBounds.center;
        }
        SceneView.RepaintAll();
        EditorApplication.QueuePlayerLoopUpdate();
    }

    private static void Clear()
    {
        foreach (GameObject label in Labels)
            if (label != null) Object.DestroyImmediate(label);
        Labels.Clear();
        if (labelMaterial != null) Object.DestroyImmediate(labelMaterial);
    }
}
