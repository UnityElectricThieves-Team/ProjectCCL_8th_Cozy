using System;
using System.IO;
using UnityEngine;

/// <summary>
/// 게임이 다루는 모든 데이터 파일 경로를 한 곳에서 관리하는 중앙 레지스트리.
/// 경로는 성격에 따라 두 종류로 나뉘며, 새 데이터 파일을 추가할 때 반드시 올바른 쪽에 두어야 한다.
///
/// 1) 배포 데이터 (읽기 전용, 암호화): StreamingAssets 하위. Tool이 만들어 빌드에 포함되는 산출물.
///    설치 폴더에 위치하므로 게임이 여기에 쓰기를 시도하면 안 된다(권한 없음, 업데이트 시 덮어써짐).
/// 2) 유저 데이터 (쓰기): persistentDataPath 하위. 플레이하며 쌓이는 모든 기록(하트, 스폰 기운, 설정 등).
///    설치/업데이트와 무관하게 유지되어야 하므로 반드시 이쪽에 쓴다.
///    전부 UserDataSaveIO 경유 — 에디터 평문(.json), 배포 암호화(.dat).
///    캐주얼 치트(메모장 수정)의 문턱을 높이되, 개발 중 디버깅 편의는 유지하기 위함.
///
/// UnityEngine에 의존하므로 Tool(WPF)과 공유하지 않는다(게임 전용). Tool 쪽 경로는 RepoPaths가 담당.
/// </summary>
public static class GameDataPaths
{
    /// <summary>정식 이름을 정하기 전의 Product Name. 그때 만든 저장 폴더와 자동 실행 등록을 찾을 때만 쓴다.</summary>
    public const string LegacyProductName = "Project_Cozy";

    // 정식 이름을 정하기 전의 Company Name(Unity 기본값). 그때 만든 저장 폴더를 찾을 때만 쓴다.
    private const string LegacyCompanyName = "DefaultCompany";

    // ── 배포 데이터 (읽기 전용, 암호화) ──
    public static string CollectionData => StreamingAssetsPaths.GetPath("CollectionData/collection.dat");

    // ── 유저 데이터 (쓰기) ──
    // persistentDataPath는 Company Name과 Product Name을 따라가므로, 둘 중 하나만 바꿔도 저장 폴더가 바뀐다.
    private static string _saveRoot;
    private static string SaveRoot => _saveRoot ??= PrepareSaveRoot();

    // 저장 방식이 모드에 따라 갈리므로 확장자도 함께 갈린다 (UserDataSaveIO와 짝).
#if UNITY_EDITOR
    private const string UserDataExtension = ".json";
#else
    private const string UserDataExtension = ".dat";
#endif
    public static string SpawnEnergy => Path.Combine(SaveRoot, "spawnEnergy" + UserDataExtension);
    public static string Hearts => Path.Combine(SaveRoot, "hearts" + UserDataExtension);
    public static string ShopInventory => Path.Combine(SaveRoot, "shopInventory" + UserDataExtension);
    public static string Backgrounds => Path.Combine(SaveRoot, "backgrounds" + UserDataExtension);
    public static string CharacterOwnership => Path.Combine(SaveRoot, "characterOwnership" + UserDataExtension);
    public static string Viewport => Path.Combine(SaveRoot, "viewport" + UserDataExtension);
    public static string Settings => Path.Combine(SaveRoot, "settings" + UserDataExtension);
    public static string Tutorial => Path.Combine(SaveRoot, "tutorial" + UserDataExtension);

    // 새 폴더가 아직 없고 옛 이름의 폴더가 있으면 한 번 복사해 진행을 이어받는다. 옛 폴더는 지우지 않는다.
    private static string PrepareSaveRoot()
    {
        string root = Path.Combine(Application.persistentDataPath, "SaveData");
        string legacyRoot = Directory.Exists(root) ? null : FindLegacySaveRoot();
        if (legacyRoot == null)
            return root;

        try
        {
            // 복사하다 끊기면 일부만 있는 폴더가 진짜로 보이므로, 임시 폴더에 다 옮긴 뒤 이름을 바꾼다.
            string temp = root + ".tmp";
            if (Directory.Exists(temp))
                Directory.Delete(temp, true);
            Directory.CreateDirectory(temp);
            foreach (string file in Directory.GetFiles(legacyRoot))
                File.Copy(file, Path.Combine(temp, Path.GetFileName(file)));
            Directory.Move(temp, root);
            return root;
        }
        catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
        {
            // 빈 새 폴더로 시작하면 다음부터 이어받지 못한다. 이번 실행은 옛 폴더를 쓰고 다음에 다시 시도한다.
            Debug.LogWarning($"[{nameof(GameDataPaths)}] 옛 저장을 옮기지 못해 옛 폴더를 씁니다: {e.Message}");
            return legacyRoot;
        }
    }

    // 옛 이름으로 만든 저장 폴더. 둘 다 남아 있으면 나중에 쓰던 쪽(제품 이름이 지금과 같은 폴더)을 고른다. 없으면 null.
    private static string FindLegacySaveRoot()
    {
        // 제품 폴더 이름은 Unity가 금지 문자를 바꿔 쓴 것이라, Product Name 대신 지금 경로에서 가져온다.
        string productFolder = Path.GetFileName(Application.persistentDataPath);
        string companyParent = Path.GetDirectoryName(Path.GetDirectoryName(Application.persistentDataPath));
        string legacyCompanyRoot = Path.Combine(companyParent, LegacyCompanyName);

        foreach (string product in new[] { productFolder, LegacyProductName })
        {
            string candidate = Path.Combine(legacyCompanyRoot, product, "SaveData");
            if (Directory.Exists(candidate))
                return candidate;
        }
        return null;
    }
}
