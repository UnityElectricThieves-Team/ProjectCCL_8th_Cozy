using UnityEngine;

/// <summary>
/// 메뉴 바 [도감] 버튼의 빨간 원. 캐릭터가 처음 소녀가 됐는데 도감에서 아직 보지 않았으면 켜고, 보면 끈다(Figma 도감 댓글).
/// 무엇을 아직 안 봤는지는 <see cref="CharacterOwnership"/>의 기록이 들고, 여기서는 그 상태를 보여 주기만 한다.
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(AlarmDot))]
public sealed class CollectionAlarm : MonoBehaviour
{
    private AlarmDot _dot;
    private CharacterOwnership _ownership;

    private void Start()
    {
        _dot = GetComponent<AlarmDot>();
        _ownership = CharacterOwnership.Instance;
        if (_ownership != null)
            _ownership.RecordChanged += OnRecordChanged;
        Refresh();
    }

    private void OnDestroy()
    {
        if (_ownership != null)
            _ownership.RecordChanged -= OnRecordChanged;
    }

    private void OnRecordChanged(string _) => Refresh();

    private void Refresh()
    {
        if (_ownership != null && _ownership.FindPendingGirlNotice() != null)
            _dot.Activate();
        else
            _dot.Deactivate();
    }
}
