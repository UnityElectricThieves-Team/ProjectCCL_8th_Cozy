// 장식 설치 모드에서 들고 다니는 장식(고스트)에 쓰는 스프라이트 셰이더.
// 기획: "아이템 투명도 70%, 위에 컬러 덧입히기: #009000(가능) / #FF0000(불가) + 투명도 30%".
// SpriteRenderer.color는 곱하기라 "색을 덧입히기"가 안 된다 — 흰 부분만 그 색이 되고 어두운 부분은 그대로 남는다.
// 그래서 그림을 투명도대로 깔고 그 위에 색을 덮는 셰이더를 따로 둔다. 고스트의 머티리얼은 에셋으로 두지 않고 코드가 만든다.
// 놓인 장식의 호버 강조, 튜토리얼 패널의 꽃병, 캐릭터의 변신 가능 빛 테두리(ReadyGlow)도 쓴다.
// SpriteRenderer.flipX는 반영하지 않는다.
Shader "Cozy/SpriteTintOverlay"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite", 2D) = "white" {}
        _OverlayColor ("Overlay Color", Color) = (0, 0.5647, 0, 1)
        _OverlayAmount ("Overlay Amount", Range(0, 1)) = 0.3
        _Alpha ("Alpha", Range(0, 1)) = 0.7
    }

    SubShader
    {
        Tags
        {
            "Queue" = "Transparent"
            "RenderType" = "Transparent"
            "RenderPipeline" = "UniversalPipeline"
            "IgnoreProjector" = "True"
            "CanUseSpriteAtlas" = "True"
        }

        // frag가 알파를 이미 곱한 색을 내보내므로 여기서 다시 곱하지 않는다. 투명 창은 Windows가 sRGB 값으로
        // 바탕화면과 합치는데, 블렌드가 Linear에서 알파를 곱하면 밝은 바탕화면 위에서 색이 하얗게 뜬다.
        Blend One OneMinusSrcAlpha
        Cull Off
        ZWrite Off

        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"

            struct Attributes
            {
                float3 positionOS : POSITION;
                float4 color      : COLOR;
                float2 uv         : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                half4  color      : COLOR;
                float2 uv         : TEXCOORD0;
            };

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);

            CBUFFER_START(UnityPerMaterial)
                half4 _OverlayColor;
                half  _OverlayAmount;
                half  _Alpha;
            CBUFFER_END

            Varyings vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS);
                output.color = input.color;
                output.uv = input.uv;
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                half4 c = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, input.uv) * input.color;

                // 그림을 _Alpha로 깔고, 그 위에 색을 _OverlayAmount로 덮는다. sRGB 값으로 섞고 알파까지 곱한다.
                half imageWeight = _Alpha * (1 - _OverlayAmount);
                half3 rgb = LinearToSRGB(c.rgb) * imageWeight + LinearToSRGB(_OverlayColor.rgb) * _OverlayAmount;

                // 그림과 렌더러 자체의 알파(c.a)는 Linear에서 곱한다. 이것까지 sRGB로 곱하면
                // 알파가 오르내리는 빛 테두리(ReadyGlow)가 밝은 게임 배경 위에서 배경보다 어두워진다.
                return half4(SRGBToLinear(rgb) * c.a, (imageWeight + _OverlayAmount) * c.a);
            }
            ENDHLSL
        }
    }
}
