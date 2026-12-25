using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.U2D;
using UnityEngine;
using UnityEngine.U2D;

/// <summary>
/// 상점에서 파는 장식의 그림을 Sprite Atlas 하나로 묶는다. 장식 시트는 압축하지 않은 채로 상주하는데, 그림 사이 여백과
/// 상품이 아닌 그림까지 함께 메모리를 쓴다. 아틀라스는 상품이 쓰는 그림만 여백을 잘라 담고, 빌드에는 시트 대신 아틀라스가 들어간다.
///
/// 담을 그림은 목록으로 적지 않고 상품 정의(<see cref="ShopItemDefinition.decorationPrefab"/>)에서 찾는다.
/// 장식 상품을 더하거나 뺐을 때, 장식 프리팹의 그림을 바꿨을 때 메뉴로 갱신한다. <see cref="CharacterAtlasBuilder"/>처럼 자동으로는 돌지 않는다.
/// 테마별로 나누지 않은 것은, 상점이 모든 장식 프리팹을 늘 물고 있어 나눠도 한꺼번에 올라오고 빈칸만 늘기 때문이다.
///
/// 설정 이유:
/// - 압축 안 함·필터·투명 가장자리 채우기 — 원본 시트와 같게 두어 그림이 달라지지 않는다.
/// - Read/Write 끔 — 장식은 픽셀 판정을 하지 않는다. 켜면 메모리를 한 벌 더 쓴다.
/// - Tight Packing·Allow Rotation 끔 — UI Image는 그림을 사각형으로 그려서, 나중에 같은 그림을 UI에 쓰면 옆 그림이 비친다.
/// </summary>
public static class DecorationAtlasBuilder
{
    private const string AtlasPath = "Assets/Art/Common/Props/Decorations.spriteatlasv2";

    // 한 페이지의 최대 변. 가장 큰 장식(팝콘, 982x1345)보다 커야 그림이 줄지 않는다.
    private const int PageSize = 2048;

    [MenuItem("Cozy/Art/장식 아틀라스 갱신")]
    public static void UpdateAll()
    {
        List<Sprite> sprites = CollectSprites();
        if (sprites.Count == 0)
        {
            Debug.LogWarning($"[{nameof(DecorationAtlasBuilder)}] 담을 그림이 없어 갱신하지 않았다: {AtlasPath}");
            return;
        }

        var atlas = new SpriteAtlasAsset();
        atlas.Add(sprites.ToArray<Object>());
        SpriteAtlasAsset.Save(atlas, AtlasPath);
        AssetDatabase.ImportAsset(AtlasPath);
        Configure((SpriteAtlasImporter)AssetImporter.GetAtPath(AtlasPath));

        // 빠진 상품이 없는지 사람이 볼 수 있게 이름까지 남긴다
        string names = string.Join(", ", sprites.Select(sprite => sprite.name));
        Debug.Log($"[{nameof(DecorationAtlasBuilder)}] {AtlasPath}에 그림 {sprites.Count}장을 담았다: {names}");
    }

    private static List<Sprite> CollectSprites()
    {
        return AssetDatabase
            .FindAssets($"t:{nameof(ShopItemDefinition)}")
            .Select(AssetDatabase.GUIDToAssetPath)
            .Select(AssetDatabase.LoadAssetAtPath<ShopItemDefinition>)
            .Where(item => item.decorationPrefab != null)
            .SelectMany(item => item.decorationPrefab.GetComponentsInChildren<SpriteRenderer>(true))
            .Select(renderer => renderer.sprite)
            .Where(sprite => sprite != null)
            .Distinct()
            .OrderBy(AssetDatabase.GetAssetPath, System.StringComparer.Ordinal)
            .ThenBy(sprite => sprite.name, System.StringComparer.Ordinal)
            .ToList();
    }

    private static void Configure(SpriteAtlasImporter importer)
    {
        importer.includeInBuild = true;
        importer.packingSettings = new SpriteAtlasPackingSettings
        {
            blockOffset = 1,
            padding = 4,
            enableRotation = false,
            enableTightPacking = false,
            enableAlphaDilation = true,
        };
        importer.textureSettings = new SpriteAtlasTextureSettings
        {
            readable = false,
            generateMipMaps = false,
            sRGB = true,
            filterMode = FilterMode.Bilinear,
            anisoLevel = 1,
        };
        TextureImporterPlatformSettings platform = importer.GetPlatformSettings("DefaultTexturePlatform");
        platform.maxTextureSize = PageSize;
        platform.format = TextureImporterFormat.Automatic;
        platform.textureCompression = TextureImporterCompression.Uncompressed;
        importer.SetPlatformSettings(platform);
        importer.SaveAndReimport();
    }
}
