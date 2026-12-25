using System;
using UnityEngine;

/// <summary>
/// 게임에 들어 있는 배경음악 목록. 게임 내내 바뀌지 않는 정의 데이터만 담는다 —
/// 지금 어떤 곡을 고르고 있는지는 유저 설정(<see cref="SettingsManager"/>)이 곡 id로 든다.
///
/// 음원이 있는 첫 항목이 기본 곡이다. 설정 패널 배경음악 드롭다운은 시작할 때 이 목록의 순서와 이름으로 옵션을 만든다 —
/// 곡을 추가하거나 순서를 바꿀 때 고칠 곳은 여기 하나뿐이다.
/// 곡마다 .asset을 나누지 않고 한 에셋에 모은 것은, 이 순서를 한 곳에서 보이게 하려는 것이다.
///
/// 곡은 파일 경로가 아니라 <see cref="AudioClip"/>을 직접 참조한다 — 경로 문자열은 파일을 옮기거나
/// 이름을 바꾸면 조용히 끊기지만, 참조는 Unity가 따라간다.
///
/// id가 <see cref="RandomId"/>인 항목은 곡이 아니라 "한 곡이 끝날 때마다 무작위로 다음 곡" 선택지다. 음원은 비워 둔다.
/// 곡과 같은 목록에 두어, 드롭다운에 보일 이름과 자리도 다른 곡처럼 여기서 정한다.
///
/// 우클릭 Create → Cozy/Audio/Bgm Catalog.
/// </summary>
[CreateAssetMenu(menuName = "Cozy/Audio/Bgm Catalog")]
public sealed class BgmCatalog : ScriptableObject
{
    [Serializable]
    public sealed class Entry
    {
        [Tooltip("설정 파일에 저장되는 안정적 식별자. 예: bgm_cozy_morning. 한번 정하면 바꾸지 않는다.")]
        public string id;

        [Tooltip("드롭다운에 보일 곡 이름. 번역하지 않고 모든 언어에서 이 글자 그대로 보인다.")]
        public string displayName;

        [Tooltip("Assets/Audio/BGM/ 의 음원.")]
        public AudioClip clip;
    }

    /// <summary>무작위 재생 항목의 id. 설정 파일에 저장되므로 바꾸지 않는다.</summary>
    public const string RandomId = "random";

    [SerializeField]
    private Entry[] _entries = Array.Empty<Entry>();

    public int Count => _entries.Length;

    public Entry this[int index] => _entries[index];

    /// <summary>
    /// 저장된 곡 id를 실제로 틀 곡으로 바꾼다. id가 비었거나 목록에 없으면(곡이 빠졌거나 파일을 손으로 고친 경우)
    /// 음원이 있는 첫 곡, 목록이 비어 있으면 null. "없는 id면 첫 곡" 판단은 여기 한 곳에서만 한다.
    /// </summary>
    public Entry Resolve(string id)
    {
        int index = IndexOf(id);
        return index < 0 ? null : _entries[index];
    }

    /// <summary>
    /// 음원이 있는 곡 중 하나를 무작위로 고른다. 같은 곡이 이어지지 않게 <paramref name="except"/>는 뺀다.
    /// 고를 곡이 그것뿐이면 그대로 돌려준다.
    /// </summary>
    public AudioClip PickRandomClip(AudioClip except)
    {
        AudioClip picked = null;
        int seen = 0;
        foreach (var entry in _entries)
        {
            if (entry.clip == null || entry.clip == except)
                continue;
            // 앞에서부터 보며 n번째 후보를 1/n 확률로 바꿔 든다. 목록을 따로 만들지 않고도 고르게 뽑힌다.
            seen++;
            if (UnityEngine.Random.Range(0, seen) == 0)
                picked = entry.clip;
        }
        return picked != null ? picked : except;
    }

    /// <summary><see cref="Resolve"/>와 같은 규칙으로 고른 곡의 위치. 목록이 비어 있으면 -1.</summary>
    public int IndexOf(string id)
    {
        if (_entries.Length == 0)
            return -1;
        if (!string.IsNullOrEmpty(id))
        {
            for (int i = 0; i < _entries.Length; i++)
                if (_entries[i].id == id)
                    return i;
        }
        // 목록 맨 위의 Random은 곡이 아니므로 기본 곡이 되지 않게 건너뛴다.
        for (int i = 0; i < _entries.Length; i++)
            if (_entries[i].clip != null)
                return i;
        return 0;
    }
}
