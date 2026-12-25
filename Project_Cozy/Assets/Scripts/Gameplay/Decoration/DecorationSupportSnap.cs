using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 소품을 가구 위에 올릴 때의 자리 계산. 상태가 없는 식만 모아 둔다.
/// 단위를 따지지 않는다 — 부르는 쪽이 넘기는 값끼리 단위(베이스 px 또는 월드)만 맞추면 된다.
/// </summary>
public static class DecorationSupportSnap
{
    /// <summary>
    /// 소품이 가구의 양 끝에서 벗어나도 되는 정도(소품 폭에 대한 비율). 임시값이라 화면을 보며 다시 정한다.
    /// </summary>
    private const float MAX_OVERHANG_RATIO = 0.15f;

    /// <summary>
    /// 가구를 찾을 때 소품 상자를 아래로 늘리는 길이(베이스 px). 윗면 바로 위에 살짝 뜬 자리는 올라간 것처럼 보이는데
    /// 관계가 없어서, 가구를 옮겨도 따라오지 않는다. 그런 자리를 없애려고 조금 위에서도 달라붙게 한다.
    /// </summary>
    public const float REACH_BELOW_PX = 8f;

    /// <summary>물건이 놓이는 면의 높이. 그림 상자의 위 끝에서 상품이 정한 만큼 내려온 곳이다.</summary>
    public static float SurfaceY(float supportTop, float surfaceInset) => supportTop - surfaceInset;

    /// <summary>
    /// 소품 상자 prop과 겹치는 가구의 목록 순번을 찾는다. 없으면 -1.
    /// 여럿이면 커서가 그림 안에 있는 가구, 그다음 가로 가운데가 커서에 가까운 가구, 그다음 나중에 놓은 가구다.
    /// </summary>
    public static int FindSupport(List<PlacedObstacle> obstacles, Rect prop, Vector2 cursor)
    {
        int best = -1;
        bool bestHasCursor = false;
        float bestDistance = 0f;
        for (int i = 0; i < obstacles.Count; i++)
        {
            if (obstacles[i].Traits.SupportRole != DecorationSupportRole.Support)
                continue;
            Bounds b = obstacles[i].Bounds;
            Rect support = new Rect(b.min.x, b.min.y, b.size.x, b.size.y);
            if (!support.Overlaps(prop))
                continue;

            bool hasCursor = support.Contains(cursor);
            float distance = Mathf.Abs(b.center.x - cursor.x);
            if (best >= 0 && (hasCursor != bestHasCursor ? !hasCursor : distance > bestDistance))
                continue;
            best = i;
            bestHasCursor = hasCursor;
            bestDistance = distance;
        }
        return best;
    }

    /// <summary>소품의 가로 가운데를, 가구 양 끝에서 너무 벗어나지 않는 범위로 당긴다.</summary>
    public static float ClampCenterX(float centerX, float propWidth, float supportCenterX, float supportWidth)
    {
        float maxOffset = Mathf.Max(0f, (supportWidth - propWidth) * 0.5f + propWidth * MAX_OVERHANG_RATIO);
        return Mathf.Clamp(centerX, supportCenterX - maxOffset, supportCenterX + maxOffset);
    }
}
