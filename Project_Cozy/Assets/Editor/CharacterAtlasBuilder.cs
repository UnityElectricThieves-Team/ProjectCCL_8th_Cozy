using UnityEditor;
using UnityEditor.U2D;
using UnityEngine;
using UnityEngine.U2D;

/// <summary>
/// 캐릭터 애니메이션 시트를 Sprite Atlas로 묶는다. 시트 셀은 투명 여백이 80% 넘게 차지하는데,
/// 아틀라스는 프레임마다 여백을 잘라 담아서 빌드의 텍스처 메모리가 크게 준다. 빌드에는 원본 시트 대신 아틀라스가 들어간다.
///
/// 흰 고양이 기본 시트(Assets/Assets/ProtoTypeCharacter)는 작아서 묶어도 거의 줄지 않아 넣지 않았다.
/// 목록의 아틀라스가 없으면 에디터가 켜질 때(컴파일 뒤 포함) 만든다. 아틀라스를 빼려면 목록에서 지운 뒤 에셋을 지운다.
/// 설정 이유:
/// - Tight Packing·Allow Rotation 끔 — <see cref="OpaqueHoverable"/>이 아틀라스 안 픽셀을 사각형으로 찾는다.
/// - Read/Write 켬 — 같은 픽셀 판정이 아틀라스 텍스처를 읽는다.
/// - 필터·sRGB·압축은 원본 시트 임포트 설정과 같게. 페이지 크기는 <see cref="PageSize"/>.
/// </summary>
[InitializeOnLoad]
internal static class CharacterAtlasBuilder
{
    // 아틀라스 경로와 담을 것(폴더 또는 시트). 담긴 그림은 쓰든 안 쓰든 빌드에 들어가므로,
    // 쓰지 않는 시트가 섞인 폴더는 시트를 하나씩 적는다(Hera의 special_idle_spare).
    private static readonly (string atlas, string[] sources)[] Atlases =
    {
        ("Assets/Art/CheeseCat/CheeseCat.spriteatlasv2", new[] { "Assets/Art/CheeseCat/Image" }),
        (
            "Assets/Art/Hera/Hera.spriteatlasv2",
            new[]
            {
                "Assets/Art/Hera/Image/falling_loop.png",
                "Assets/Art/Hera/Image/grabbed.png",
                "Assets/Art/Hera/Image/idle.png",
                "Assets/Art/Hera/Image/petting.png",
                "Assets/Art/Hera/Image/sleep_loop.png",
                "Assets/Art/Hera/Image/special_idle.png",
                "Assets/Art/Hera/Image/walk_loop.png",
            }
        ),
        ("Assets/Art/MaidGirl/MaidGirl.spriteatlasv2", new[] { "Assets/Art/MaidGirl/Image" }),
        ("Assets/Art/SicklyGirl/SicklyGirl.spriteatlasv2", new[] { "Assets/Art/SicklyGirl/Image" }),
    };

    static CharacterAtlasBuilder()
    {
        EditorApplication.delayCall += CreateMissing;
    }

    [MenuItem("Cozy/Art/캐릭터 아틀라스 만들기")]
    private static void CreateMissing()
    {
        foreach (var (atlasPath, sources) in Atlases)
        {
            if (AssetDatabase.LoadMainAssetAtPath(atlasPath) == null)
            {
                Create(atlasPath, sources);
                continue;
            }
            // 이미 있는 아틀라스도 페이지 크기가 다르면 설정을 다시 건다(처음 만든 치즈는 8192였다)
            var importer = (SpriteAtlasImporter)AssetImporter.GetAtPath(atlasPath);
            if (importer.GetPlatformSettings("DefaultTexturePlatform").maxTextureSize != PageSize)
                Configure(importer, atlasPath);
        }
    }

    // 아틀라스 한 장(페이지)의 최대 변. 넘치면 페이지가 늘어난다.
    // 8192로 두면 치즈가 8192x8192 한 장에 들어가 62%가 빈칸이었다(2의 거듭제곱 정사각으로 키우기 때문).
    // 프레임 하나(최대 1280x720)는 2048 안에 들어가므로 그림이 줄지 않고, 마지막 페이지의 빈칸만 남는다.
    private const int PageSize = 2048;

    private static void Create(string atlasPath, string[] sourcePaths)
    {
        var sources = new Object[sourcePaths.Length];
        for (int i = 0; i < sourcePaths.Length; i++)
        {
            sources[i] = AssetDatabase.LoadMainAssetAtPath(sourcePaths[i]);
            if (sources[i] == null)
            {
                Debug.LogWarning(
                    $"[{nameof(CharacterAtlasBuilder)}] 담을 것이 없어 아틀라스를 만들지 않았다: {sourcePaths[i]}"
                );
                return;
            }
        }

        var atlas = new SpriteAtlasAsset();
        atlas.Add(sources);
        SpriteAtlasAsset.Save(atlas, atlasPath);
        AssetDatabase.ImportAsset(atlasPath);
        Configure((SpriteAtlasImporter)AssetImporter.GetAtPath(atlasPath), atlasPath);
    }

    private static void Configure(SpriteAtlasImporter importer, string atlasPath)
    {
        importer.includeInBuild = true;
        importer.packingSettings = new SpriteAtlasPackingSettings
        {
            blockOffset = 1,
            padding = 4,
            enableRotation = false,
            enableTightPacking = false,
            enableAlphaDilation = false,
        };
        importer.textureSettings = new SpriteAtlasTextureSettings
        {
            readable = true,
            generateMipMaps = false,
            sRGB = true,
            filterMode = FilterMode.Bilinear,
            anisoLevel = 1,
        };
        TextureImporterPlatformSettings platform = importer.GetPlatformSettings("DefaultTexturePlatform");
        platform.maxTextureSize = PageSize;
        platform.format = TextureImporterFormat.Automatic;
        platform.textureCompression = TextureImporterCompression.Compressed;
        importer.SetPlatformSettings(platform);
        importer.SaveAndReimport();

        Debug.Log($"[{nameof(CharacterAtlasBuilder)}] 아틀라스 설정을 걸었다: {atlasPath}");
    }
}
