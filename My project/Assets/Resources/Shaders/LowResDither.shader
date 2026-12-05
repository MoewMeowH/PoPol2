// 저해상도 렌더 텍스처를 점 샘플링으로 확대하면서 4×4 Bayer 디더링 + 밝기 단계 제한.
// 밝기만 단계로 나누고 색조는 유지한다 (채널마다 나누면 색 잡티가 생김). 아주 어두운 곳은 디더링을 줄인다.
// 그 위에 화면 해상도 앞 그림(_FrontTex, 판 · 말)을 알파로 덮는다 — 앞 그림에는 디더링 · 단계를 걸지 않는다.
// Resources 아래에 두어 빌드에 포함된다 (Resources.Load로 찾음).
Shader "ChessRogue/LowResDither"
{
    Properties
    {
        _MainTex ("Texture", 2D) = "white" {}
        _FrontTex ("Front (full res)", 2D) = "clear" {}
        _Levels ("Brightness levels", Float) = 10
        _DitherStrength ("Dither strength", Float) = 0.8
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" }
        ZTest Always Cull Off ZWrite Off

        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            float4 _MainTex_TexelSize;
            sampler2D _FrontTex;
            float _Levels;
            float _DitherStrength;

            static const float s_Bayer[16] = { 0, 8, 2, 10, 12, 4, 14, 6, 3, 11, 1, 9, 15, 7, 13, 5 };

            fixed4 frag (v2f_img i) : SV_Target
            {
                float2 px = floor(i.uv * _MainTex_TexelSize.zw);
                float2 uv = (px + 0.5) * _MainTex_TexelSize.xy;
                float3 c = tex2D(_MainTex, uv).rgb;
                float luma = dot(c, float3(0.299, 0.587, 0.114));
                float strength = _DitherStrength * smoothstep(0.01, 0.08, luma);
                int idx = (int)(fmod(px.x, 4) + fmod(px.y, 4) * 4);
                float d = (s_Bayer[idx] / 16.0 - 0.5) * strength / _Levels;
                float q = floor((luma + d) * _Levels + 0.5) / _Levels;
                c = luma > 0.0001 ? c * (q / luma) : c;
                fixed4 front = tex2D(_FrontTex, i.uv);
                return fixed4(lerp(saturate(c), front.rgb, front.a), 1);
            }
            ENDCG
        }
    }
}
