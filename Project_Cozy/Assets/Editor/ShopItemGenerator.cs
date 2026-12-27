using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// 장식·배경 프리팹 폴더를 훑어, 아직 상품이 없는 프리팹마다 상품(<see cref="ShopItemDefinition"/>)을 만들고
/// 상품 목록(<see cref="ShopCatalog"/>)에 넣는다. 프리팹의 파일 이름이 상품 이름이고, 아이콘은 썸네일 폴더에서 같은 이름의 그림을 찾는다.
/// 두 폴더의 위치는 아래 <see cref="ItemKind"/> 값에 있다.
///
/// 손으로 수십 개를 만들지 않으려고 둔다. 여러 번 눌러도 이미 상품이 있는 프리팹은 건드리지 않는다 —
/// "상품이 있다"는 그 프리팹을 가리키는 상품이 있다는 뜻이라, 파일 이름이 규칙과 다른 상품도 그대로 남는다.
/// 예외는 비어 있는 아이콘 하나다. 썸네일이 상품보다 늦게 오면 폴더에 넣고 다시 누르기만 하면 채워진다. 채워 둔 아이콘은 바꾸지 않는다.
///
/// 새 상품의 id는 <c>deco_</c>/<c>bg_</c> + 상품 이름 소문자다. id는 저장 키라 한번 만들면 바꾸지 않는다.
/// 이름은 번역 표에서 이 id로 찾으므로(<see cref="ShopItemDefinition.NameKey"/>), 새 상품을 만들면 번역 표에도 그 줄을 넣어야 한다.
/// 가격은 임시값으로 넣는다. 확정 가격은 상품 에셋에서 고친다.
///
/// 열린 씬의 <see cref="ShopSystem"/>·<see cref="BackgroundSystem"/>에 목록이 비어 있으면 이 목록을 걸어 준다. 씬 저장은 사람이 한다.
/// </summary>
public static class ShopItemGenerator
{
    // 장식과 배경에서 서로 다른 값.
    private readonly struct ItemKind
    {
        public readonly string PrefabFolder;
        public readonly string ThumbnailFolder;
        public readonly string IdPrefix;
        public readonly string FilePrefix;
        public readonly bool IsBackground;

        public ItemKind(
            string prefabFolder,
            string thumbnailFolder,
            string idPrefix,
            string filePrefix,
            bool isBackground
        )
        {
            PrefabFolder = prefabFolder;
            ThumbnailFolder = thumbnailFolder;
            IdPrefix = idPrefix;
            FilePrefix = filePrefix;
            IsBackground = isBackground;
        }
    }

    private static readonly ItemKind s_decoration = new(
        "Assets/Prefabs/Decorations",
        "Assets/Art/Decorations/Thumbnails",
        "deco_",
        "Deco_",
        false
    );
    private static readonly ItemKind s_background = new(
        "Assets/Prefabs/Backgrounds",
        "Assets/Art/Backgrounds/Thumbnails",
        "bg_",
        "Bg_",
        true
    );

    private const string ITEM_FOLDER = "Assets/ShopItems";
    private const string CATALOG_PATH = ITEM_FOLDER + "/ShopCatalog.asset";
    private const string STRINGS_PATH = "Assets/Localization/LocalizedStrings.json";

    // 기획이 가격을 정하기 전까지 쓰는 임시 출시 가격(하트).
    private const int TEMP_PRICE = 10;

    [MenuItem("Cozy/Shop/프리팹에서 상품 만들기")]
    public static void Generate()
    {
        ShopCatalog catalog = LoadOrCreateCatalog();

        // 이미 있는 상품 전부. 목록에 없던 상품도 여기서 목록에 넣는다(목록 에셋이 생기기 전에 만든 상품들).
        var decorations = new List<ShopItemDefinition>();
        var backgrounds = new List<ShopItemDefinition>();
        var usedPrefabs = new HashSet<GameObject>();
        foreach (string guid in AssetDatabase.FindAssets("t:" + nameof(ShopItemDefinition)))
        {
            var item = AssetDatabase.LoadAssetAtPath<ShopItemDefinition>(AssetDatabase.GUIDToAssetPath(guid));
            if (item == null)
                continue;
            if (item.backgroundPrefab != null)
            {
                backgrounds.Add(item);
                usedPrefabs.Add(item.backgroundPrefab);
            }
            else if (item.decorationPrefab != null)
            {
                decorations.Add(item);
                usedPrefabs.Add(item.decorationPrefab);
            }
        }

        int iconsFilled = FillMissingIcons(s_decoration, decorations) + FillMissingIcons(s_background, backgrounds);

        int created = 0;
        // 에셋을 하나 만들 때마다 임포트하지 않고 끝에서 한 번에 한다.
        AssetDatabase.StartAssetEditing();
        try
        {
            created += CreateMissing(s_decoration, usedPrefabs, decorations);
            created += CreateMissing(s_background, usedPrefabs, backgrounds);
        }
        finally
        {
            AssetDatabase.StopAssetEditing();
        }

        // 기존 목록의 순서를 지키고, 새로 찾은 것만 뒤에 붙인다.
        catalog.decorations = Merge(catalog.decorations, decorations);
        catalog.backgrounds = Merge(catalog.backgrounds, backgrounds);
        EditorUtility.SetDirty(catalog);
        AssetDatabase.SaveAssets();

        WarnMissingNameKeys(catalog);

        bool sceneChanged = AssignToScene<ShopSystem>(catalog) | AssignToScene<BackgroundSystem>(catalog);

        Debug.Log(
            $"[{nameof(ShopItemGenerator)}] 새 상품 {created}개를 만들고, 빈 아이콘 {iconsFilled}개를 채웠습니다. 목록: 장식 {catalog.decorations.Length}개, 배경 {catalog.backgrounds.Length}개."
                + (sceneChanged ? " 씬의 시스템에 목록을 걸었습니다 — 씬을 저장하세요." : ""),
            catalog
        );
    }

    private static ShopCatalog LoadOrCreateCatalog()
    {
        var catalog = AssetDatabase.LoadAssetAtPath<ShopCatalog>(CATALOG_PATH);
        if (catalog != null)
            return catalog;

        catalog = ScriptableObject.CreateInstance<ShopCatalog>();
        AssetDatabase.CreateAsset(catalog, CATALOG_PATH);
        return catalog;
    }

    // 아이콘이 빈 상품마다 프리팹과 이름이 같은 썸네일을 찾아 넣는다. 채운 개수를 돌려준다.
    private static int FillMissingIcons(ItemKind kind, List<ShopItemDefinition> items)
    {
        int filled = 0;
        foreach (var item in items)
        {
            if (item.icon != null)
                continue;
            GameObject prefab = item.backgroundPrefab != null ? item.backgroundPrefab : item.decorationPrefab;
            Sprite icon = LoadThumbnail(kind, AssetDatabase.GetAssetPath(prefab));
            if (icon == null)
                continue;

            item.icon = icon;
            EditorUtility.SetDirty(item);
            filled++;
        }
        return filled;
    }

    // 프리팹과 이름이 같은 썸네일. 없으면 경고하고 null.
    private static Sprite LoadThumbnail(ItemKind kind, string prefabPath)
    {
        string path = kind.ThumbnailFolder + "/" + Path.GetFileNameWithoutExtension(prefabPath) + ".png";
        var thumbnail = AssetDatabase.LoadAssetAtPath<Sprite>(path);
        if (thumbnail == null)
            Debug.LogWarning(
                $"[{nameof(ShopItemGenerator)}] 썸네일 '{path}'가 없어 상품 아이콘을 비워 둡니다. 아트에 요청하세요."
            );
        return thumbnail;
    }

    // 프리팹 폴더 바로 아래의 프리팹마다, 그 프리팹을 가리키는 상품이 아직 없으면 상품을 만든다. 만든 개수를 돌려준다.
    private static int CreateMissing(ItemKind kind, HashSet<GameObject> usedPrefabs, List<ShopItemDefinition> results)
    {
        int created = 0;
        foreach (string file in Directory.GetFiles(kind.PrefabFolder, "*.prefab"))
        {
            string prefabPath = file.Replace('\\', '/');
            string itemName = Path.GetFileNameWithoutExtension(prefabPath);
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
            if (prefab == null)
            {
                Debug.LogWarning($"[{nameof(ShopItemGenerator)}] '{prefabPath}'를 불러오지 못해 건너뜁니다.");
                continue;
            }
            if (usedPrefabs.Contains(prefab))
                continue;

            // 같은 이름의 상품 파일이 이미 있으면 덮어쓰지 않는다. 덮어쓰면 고쳐 둔 가격·아이콘이 초기화된다.
            string itemPath = ITEM_FOLDER + "/" + kind.FilePrefix + itemName + ".asset";
            if (File.Exists(itemPath))
            {
                Debug.LogWarning(
                    $"[{nameof(ShopItemGenerator)}] '{itemPath}'가 이미 있지만 '{prefabPath}'를 가리키지 않아 건너뜁니다. 상품 에셋을 확인하세요."
                );
                continue;
            }

            var item = ScriptableObject.CreateInstance<ShopItemDefinition>();
            item.id = kind.IdPrefix + itemName.ToLowerInvariant();
            item.icon = LoadThumbnail(kind, prefabPath);
            item.price = TEMP_PRICE;
            if (kind.IsBackground)
                item.backgroundPrefab = prefab;
            else
                item.decorationPrefab = prefab;

            AssetDatabase.CreateAsset(item, itemPath);
            usedPrefabs.Add(prefab);
            results.Add(item);
            created++;
        }
        return created;
    }

    // 목록의 상품마다 번역 표에 이름 줄이 있는지 본다. 번역 표는 사람이 줄 단위로 관리하므로 여기서 쓰지 않는다.
    private static void WarnMissingNameKeys(ShopCatalog catalog)
    {
        if (!File.Exists(STRINGS_PATH))
        {
            Debug.LogWarning(
                $"[{nameof(ShopItemGenerator)}] 번역 표 '{STRINGS_PATH}'가 없어 이름 줄을 확인하지 못했습니다."
            );
            return;
        }

        string strings = File.ReadAllText(STRINGS_PATH);
        WarnMissingNameKeys(catalog.decorations, strings);
        WarnMissingNameKeys(catalog.backgrounds, strings);
    }

    private static void WarnMissingNameKeys(ShopItemDefinition[] items, string strings)
    {
        foreach (var item in items)
        {
            if (!strings.Contains("\"" + item.NameKey + "\""))
                Debug.LogWarning(
                    $"[{nameof(ShopItemGenerator)}] 번역 표에 '{item.NameKey}' 줄이 없습니다. {STRINGS_PATH}에 넣으세요.",
                    item
                );
        }
    }

    private static ShopItemDefinition[] Merge(ShopItemDefinition[] existing, List<ShopItemDefinition> found)
    {
        var merged = new List<ShopItemDefinition>();
        if (existing != null)
        {
            foreach (var item in existing)
            {
                if (item != null && !merged.Contains(item))
                    merged.Add(item);
            }
        }
        foreach (var item in found)
        {
            if (!merged.Contains(item))
                merged.Add(item);
        }
        return merged.ToArray();
    }

    // 열린 씬의 시스템에 목록이 비어 있으면 건다. 바꿨으면 true.
    private static bool AssignToScene<T>(ShopCatalog catalog)
        where T : MonoBehaviour
    {
        var system = Object.FindFirstObjectByType<T>();
        if (system == null)
            return false;

        var serialized = new SerializedObject(system);
        SerializedProperty property = serialized.FindProperty("_catalog");
        if (property == null || property.objectReferenceValue != null)
            return false;

        property.objectReferenceValue = catalog;
        serialized.ApplyModifiedProperties();
        EditorSceneManager.MarkSceneDirty(system.gameObject.scene);
        return true;
    }
}
