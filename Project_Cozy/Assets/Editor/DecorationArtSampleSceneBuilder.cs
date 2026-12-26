using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

/// <summary>장식 프리팹을 게임 배율 그대로 확인하는 아트 샘플 씬 생성 메뉴.</summary>
public static class DecorationArtSampleSceneBuilder
{
    private const string ComparisonMenu = "Cozy/Art/장식과 캐릭터 크기 비교 테스트 씬 만들기";
    private const string DecorationRoot = "Assets/Resources/Decorations";
    private const string SceneFolder = "Assets/Scenes/ArtSample";
    private const float GapPixels = 80f;
    private const float PixelsPerUnit = 100f;

    [MenuItem(ComparisonMenu)]
    public static void CreateComparisonScene()
    {
        var paths = FindDecorationPaths();
        if (paths.Count == 0)
            throw new InvalidOperationException("장식 프리팹이 없습니다.");
        var pose = AssetDatabase
            .LoadAllAssetsAtPath("Assets/Art/CheeseCat/Image/idle.png")
            .OfType<Sprite>()
            .Single(s => s.name == "idle_0");
        var character = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Characters/Character.prefab");
        using var controller = new SerializedObject(character.GetComponent<BaseCharacterController>());
        Vector3 scale = controller.FindProperty("_scale._baseScale").vector3Value;
        Bounds silhouette = GetSilhouette(pose, scale);

        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            return;
        Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        var rows = paths.GroupBy(Theme).OrderBy(group => group.Key);
        var lineups = new List<Transform>();
        float width = 0;
        float top = 0;
        const float gap = 0.48f;
        foreach (var group in rows)
        {
            var row = new GameObject(group.Key).transform;
            var reference = new GameObject("Cheese - Standing Reference").AddComponent<SpriteRenderer>();
            reference.transform.SetParent(row, false);
            reference.sprite = pose;
            reference.transform.localScale = scale;
            reference.transform.localPosition = -silhouette.min;
            float height = silhouette.size.y;
            float cursor = silhouette.size.x + gap;
            foreach (var path in group.OrderByDescending(p => DecorationName(p) == "CozyLoveseat"))
            {
                GameObject instance = CreateDecoration(path, row, scene);
                Bounds bounds = GetVisibleBounds(instance);
                instance.transform.position += new Vector3(cursor - bounds.min.x, -bounds.min.y, 0);
                height = Mathf.Max(height, bounds.size.y);
                cursor += bounds.size.x + gap;
            }
            width = Mathf.Max(width, cursor - gap);
            row.position = Vector3.up * (top - height);
            top = row.position.y - 0.72f;
            lineups.Add(row);
        }

        // 각 줄의 양 끝을 맞추되 캐릭터와 장식의 배율은 바꾸지 않습니다.
        foreach (Transform row in lineups)
        {
            float space = width - GetVisibleBounds(row.GetChild(row.childCount - 1).gameObject).max.x;
            for (int i = 1; i < row.childCount; i++)
                row.GetChild(i).position += Vector3.right * (space * i / (row.childCount - 1));
        }
        float bottom = lineups.Last().position.y;
        var camera = new GameObject("Main Camera").AddComponent<Camera>();
        camera.tag = "MainCamera";
        camera.orthographic = true;
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = new Color32(241, 234, 220, 255);
        camera.transform.position = new Vector3(width / 2, bottom / 2, -10);
        camera.orthographicSize = Mathf.Max(-bottom, width / Mathf.Min(camera.aspect, 16f / 9f)) / 2 + 0.6f;
        CreateLighting();
        SaveScene(scene, "DecorationScaleTest");
        FrameSceneView(camera);
    }

    private static string DecorationName(string path) => Path.GetFileName(Path.GetDirectoryName(path));

    private static string Theme(string path)
    {
        string name = DecorationName(path);
        int separator = name.IndexOf('_');
        return separator < 0 ? "Common" : name.Substring(0, separator);
    }

    // 대기 프레임의 투명 여백을 제외해 발과 장식의 아래 끝을 같은 선에 맞춥니다.
    private static Bounds GetSilhouette(Sprite pose, Vector3 scale)
    {
        Rect rect = pose.rect;
        int width = (int)rect.width,
            height = (int)rect.height;
        Color[] pixels = pose.texture.GetPixels((int)rect.x, (int)rect.y, width, height);
        int left = width,
            right = 0,
            bottom = height,
            top = 0;
        for (int y = 0; y < height; y++)
        for (int x = 0; x < width; x++)
        {
            if (pixels[y * width + x].a < 0.1f)
                continue;
            left = Mathf.Min(left, x);
            right = Mathf.Max(right, x + 1);
            bottom = Mathf.Min(bottom, y);
            top = Mathf.Max(top, y + 1);
        }
        if (left >= right)
            throw new InvalidOperationException("치즈의 대기 프레임이 비어 있습니다.");
        Vector3 Point(int x, int y) => Vector3.Scale(new Vector2(x, y) - pose.pivot, scale) / pose.pixelsPerUnit;
        var bounds = new Bounds();
        bounds.SetMinMax(Point(left, bottom), Point(right, top));
        return bounds;
    }

    [MenuItem("Cozy/Art/장식 전체 나열 Sample Scene 만들기")]
    public static void CreateScene()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            return;

        List<string> paths = FindDecorationPaths();
        if (paths.Count == 0)
        {
            Debug.LogWarning("장식 프리팹을 찾지 못했습니다: " + DecorationRoot);
            return;
        }

        Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        var root = new GameObject("Art Decorations - Game Scale");
        float rightEdge = PlaceDecorations(paths, root.transform, scene);
        Camera camera = CreateCamera(rightEdge);
        CreateLighting();
        SaveScene(scene);
        FrameSceneView(camera);
        Debug.Log($"장식 {paths.Count}종을 원본 프리팹 배율로 나열했습니다. Play에서 하단 스크롤바로 좌우 이동합니다.");
    }

    private static List<string> FindDecorationPaths()
    {
        var paths = new List<string>();
        foreach (string guid in AssetDatabase.FindAssets("t:Prefab", new[] { DecorationRoot }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            if (Path.GetFileName(path) == "decoration.prefab")
                paths.Add(path);
        }
        paths.Sort(StringComparer.Ordinal);
        return paths;
    }

    private static float PlaceDecorations(List<string> paths, Transform parent, Scene scene)
    {
        float cursor = 0f;
        foreach (string path in paths)
        {
            GameObject instance = CreateDecoration(path, parent, scene);
            Bounds bounds = GetVisibleBounds(instance);
            // 배율은 게임의 DecorationLayer처럼 프리팹 값을 그대로 둡니다. 아래 끝만 지면에 맞춥니다.
            instance.transform.position += new Vector3(cursor - bounds.min.x, -bounds.min.y, 0);
            cursor += bounds.size.x + GapPixels / PixelsPerUnit;
        }
        return cursor - GapPixels / PixelsPerUnit;
    }

    private static GameObject CreateDecoration(string path, Transform parent, Scene scene)
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
        instance.name = DecorationName(path);
        instance.transform.SetParent(parent, false);
        return instance;
    }

    private static Bounds GetVisibleBounds(GameObject instance)
    {
        Bounds bounds = default;
        bool found = false;
        foreach (SpriteRenderer renderer in instance.GetComponentsInChildren<SpriteRenderer>())
        {
            if (!renderer.enabled || renderer.sprite == null || !renderer.gameObject.activeInHierarchy)
                continue;
            if (!found)
                bounds = renderer.bounds;
            else
                bounds.Encapsulate(renderer.bounds);
            found = true;
        }
        if (!found)
            throw new InvalidOperationException("표시할 스프라이트가 없습니다: " + instance.name);
        return bounds;
    }

    private static Camera CreateCamera(float rightEdge)
    {
        var cameraObject = new GameObject("Main Camera");
        cameraObject.tag = "MainCamera";
        var camera = cameraObject.AddComponent<Camera>();
        camera.orthographic = true;
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = new Color(0.22f, 0.25f, 0.3f, 1);
        cameraObject.AddComponent<AudioListener>();
        cameraObject.AddComponent<DecorationArtSampleCamera>().Configure(0, rightEdge);
        return camera;
    }

    private static void CreateLighting()
    {
        var light = new GameObject("Global Light 2D").AddComponent<Light2D>();
        light.lightType = Light2D.LightType.Global;
        light.intensity = 1;
    }

    private static void SaveScene(Scene scene, string name = "DecorationLineupSample")
    {
        EnsureFolder(SceneFolder);
        string path = AssetDatabase.GenerateUniqueAssetPath(SceneFolder + "/" + name + ".unity");
        if (!EditorSceneManager.SaveScene(scene, path))
            throw new IOException("샘플 씬을 저장하지 못했습니다: " + path);
    }

    private static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path))
            return;
        string parent = Path.GetDirectoryName(path).Replace('\\', '/');
        EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
    }

    private static void FrameSceneView(Camera camera)
    {
        SceneView view = SceneView.lastActiveSceneView;
        if (view == null)
            return;
        view.in2DMode = true;
        Vector3 center = camera.transform.position;
        center.z = 0;
        view.LookAt(center, Quaternion.identity, camera.orthographicSize, true);
    }

    [MenuItem("Cozy/Art/장식 전체 나열 Sample Scene 만들기", true)]
    [MenuItem(ComparisonMenu, true)]
    private static bool CanCreateScene() => !EditorApplication.isPlayingOrWillChangePlaymode;
}
