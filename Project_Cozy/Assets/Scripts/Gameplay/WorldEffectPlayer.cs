using UnityEngine;

/// <summary>월드에 한 번 터지는 연출의 종류.</summary>
public enum WorldEffect
{
    /// <summary>'펑' — 캐릭터를 소환할 때, 캐릭터나 구름이 새 화면 안으로 다시 놓일 때.</summary>
    Poof,

    /// <summary>튜토리얼에서 클릭 목표를 채웠을 때.</summary>
    Burst,
}

/// <summary>
/// 월드에 한 번 터지는 연출을 내는 단 한 곳. 부르는 쪽은 <see cref="Play"/>에 종류와 자리만 넘긴다(<see cref="SfxPlayer"/>와 같은 방식).
///
/// 연출마다 자식 ParticleSystem 하나를 두고 그 자리에 입자를 뿌린다. 오브젝트를 새로 만들지 않고, 여러 자리에서 한꺼번에 불려도 된다
/// (입자가 월드 공간에 남으므로 서로 끌려가지 않는다). 입자가 모두 사라지면 계산도 멈춘다.
/// 모양(그림·크기·빠르기)은 프리팹의 ParticleSystem에서 고친다. 그림은 임시라, 아트 그림이 오면 Texture Sheet Animation의 스프라이트만 바꾼다.
///
/// 설정의 "파티클 효과"(<see cref="SettingsManager.ParticleEffects"/>)가 꺼져 있으면 내지 않는다.
/// </summary>
[DisallowMultipleComponent]
public sealed class WorldEffectPlayer : MonoBehaviour
{
    public static WorldEffectPlayer Instance { get; private set; }

    [SerializeField]
    private ParticleSystem _poof;

    [SerializeField, Min(1), Tooltip("'펑' 한 번에 뿌리는 입자 수.")]
    private int _poofCount = 14;

    [SerializeField]
    private ParticleSystem _burst;

    [SerializeField, Min(1), Tooltip("튜토리얼 연출 한 번에 뿌리는 입자 수.")]
    private int _burstCount = 20;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
    }

    private void OnDestroy()
    {
        if (Instance == this)
            Instance = null;
    }

    /// <summary>연출을 낸다. WorldEffectPlayer가 없는 씬(테스트 씬 등)에서는 아무것도 하지 않는다.</summary>
    public static void Play(WorldEffect effect, Vector3 worldPosition)
    {
        if (Instance != null)
            Instance.Emit(effect, worldPosition);
    }

    private void Emit(WorldEffect effect, Vector3 worldPosition)
    {
        var settings = SettingsManager.Instance;
        if (settings != null && !settings.ParticleEffects)
            return;

        bool isPoof = effect == WorldEffect.Poof;
        ParticleSystem particles = isPoof ? _poof : _burst;
        if (particles == null)
            return;

        // 자리를 옮기는 대신 입자에 직접 준다. 그래야 프리팹의 Shape가 그 자리를 중심으로 퍼진다.
        worldPosition.z = 0f;
        var emit = new ParticleSystem.EmitParams { position = worldPosition, applyShapeToPosition = true };
        particles.Emit(emit, isPoof ? _poofCount : _burstCount);
    }
}
