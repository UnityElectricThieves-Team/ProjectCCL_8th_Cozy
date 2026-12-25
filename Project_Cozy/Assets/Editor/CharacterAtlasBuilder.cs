using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.U2D;
using UnityEngine;
using UnityEngine.U2D;

/// <summary>
/// 캐릭터 애니메이션 시트를 Sprite Atlas로 묶는다. 시트 셀은 투명 여백이 80% 넘게 차지하는데,
/// 아틀라스는 프레임마다 여백을 잘라 담아서 빌드의 텍스처 메모리가 크게 준다. 빌드에는 원본 시트 대신 아틀라스가 들어간다.
///
/// <c>Assets/Art/&lt;이름&gt;/Image</c>의 시트를 <c>Assets/Art/&lt;이름&gt;/&lt;이름&gt;.spriteatlasv2</c>에 담는다.
/// 동물 시트(<c>animal_</c>로 시작)는 <c>&lt;이름&gt;_Animal.spriteatlasv2</c>에 따로 담는다. 소녀 그림은 변신할 때만 불러오는데,
/// 한 아틀라스에 섞이면 동물 그림 한 장만 써도 소녀 그림까지 함께 메모리에 올라오기 때문이다(character-girl-form.md).
/// 시트를 더하거나 뺐을 때 메뉴로 갱신한다. 에디터를 켜는 것만으로 에셋이 바뀌지 않게 자동으로는 돌지 않는다.
/// 아틀라스 에셋만 지우면 다음 갱신 때 다시 생긴다.
/// 흰 고양이 기본 시트(Assets/Assets/ProtoTypeCharacter)는 작아서 묶어도 거의 줄지 않아 넣지 않았다.
///
/// 설정 이유:
/// - Tight Packing·Allow Rotation 끔 — <see cref="OpaqueHoverable"/>이 아틀라스 안 픽셀을 사각형으로 찾는다.
/// - Read/Write 켬 — 같은 픽셀 판정이 아틀라스 텍스처를 읽는다.
/// - 필터·sRGB·압축은 원본 시트 임포트 설정과 같게. 페이지 크기는 <see cref="PageSize"/>.
/// </summary>
public static class CharacterAtlasBuilder
{
    // 이 아래에서 Image 폴더를 가진 것이 캐릭터다. 목록으로 적지 않는 것은, 새 캐릭터를 더하는 것을 잊어도
    // 빠지지 않게 하려는 것이다. 그래서 캐릭터가 아닌 그림은 Art/<이름>/Image에 두지 않는다.
    private const string ArtRoot = "Assets/Art";
    private const string SheetFolderName = "Image";

    // 담긴 그림은 쓰든 안 쓰든 빌드에 들어가므로, 게임이 쓰지 않는 그림은 뺀다.
    // 도감에 넣는 그림(썸네일과 collection_으로 시작하는 것)은 이름으로, 애니메이션이 쓰지 않는 시트는 아래 목록으로 거른다.
    private const string AnimalSheetPrefix = "animal_";
    private const string AnimalAtlasSuffix = "_Animal";
    private const string ThumbnailSuffix = "thumbnail";
    private const string CollectionPicturePrefix = "collection_";

    private static readonly string[] UnusedSheets = { "Assets/Art/Hera/Image/special_idle_spare.png" };

    // 아틀라스 한 장(페이지)의 최대 변. 넘치면 페이지가 늘어난다.
    // 8192로 두면 치즈가 8192x8192 한 장에 들어가 62%가 빈칸이었다(2의 거듭제곱 정사각으로 키우기 때문).
    // 프레임 하나(최대 1280x720)는 2048 안에 들어가므로 그림이 줄지 않고, 마지막 페이지의 빈칸만 남는다.
    private const int PageSize = 2048;

    [MenuItem("Cozy/Art/캐릭터 아틀라스 갱신")]
    public static void UpdateAll()
    {
        // 폴더나 파일 이름이 바뀌면 제외가 풀려 안 쓰는 시트가 빌드에 들어가므로 알린다
        foreach (string unused in UnusedSheets)
            if (!File.Exists(unused))
                Debug.LogWarning($"[{nameof(CharacterAtlasBuilder)}] 제외 목록의 시트가 없다: {unused}");

        foreach (string characterFolder in AssetDatabase.GetSubFolders(ArtRoot))
        {
            string sheetFolder = $"{characterFolder}/{SheetFolderName}";
            if (!AssetDatabase.IsValidFolder(sheetFolder))
                continue;

            string atlasName = $"{characterFolder}/{Path.GetFileName(characterFolder)}";
            ILookup<bool, string> sheets = CollectSheets(sheetFolder).ToLookup(IsAnimalSheet);
            UpdateAtlas($"{atlasName}.spriteatlasv2", sheets[false].ToList());
            UpdateAtlas($"{atlasName}{AnimalAtlasSuffix}.spriteatlasv2", sheets[true].ToList());
        }
    }

    private static bool IsAnimalSheet(string path) => Path.GetFileName(path).StartsWith(AnimalSheetPrefix);

    private static List<string> CollectSheets(string sheetFolder)
    {
        return Directory
            .GetFiles(sheetFolder, "*.png")
            .Select(path => path.Replace('\\', '/'))
            .Where(path => !Path.GetFileNameWithoutExtension(path).EndsWith(ThumbnailSuffix))
            .Where(path => !Path.GetFileName(path).StartsWith(CollectionPicturePrefix))
            .Where(path => !UnusedSheets.Contains(path))
            .OrderBy(path => path, System.StringComparer.Ordinal)
            .ToList();
    }

    // 있던 아틀라스도 매번 새로 써서, 지금 시트 목록과 설정에 늘 맞춘다. meta는 그대로라 guid는 바뀌지 않는다.
    private static void UpdateAtlas(string atlasPath, List<string> sheets)
    {
        if (sheets.Count == 0)
        {
            Debug.LogWarning($"[{nameof(CharacterAtlasBuilder)}] 담을 시트가 없어 갱신하지 않았다: {atlasPath}");
            return;
        }

        var atlas = new SpriteAtlasAsset();
        atlas.Add(sheets.Select(AssetDatabase.LoadMainAssetAtPath).ToArray());
        SpriteAtlasAsset.Save(atlas, atlasPath);
        AssetDatabase.ImportAsset(atlasPath);
        Configure((SpriteAtlasImporter)AssetImporter.GetAtPath(atlasPath));

        // 안 쓰는 시트가 섞이지 않았는지 사람이 볼 수 있게 이름까지 남긴다
        string names = string.Join(", ", sheets.Select(Path.GetFileNameWithoutExtension));
        Debug.Log($"[{nameof(CharacterAtlasBuilder)}] {atlasPath}에 시트 {sheets.Count}장을 담았다: {names}");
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
    }
}
