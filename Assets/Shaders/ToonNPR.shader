Shader "Custom/ToonNPR"
{
    Properties
    {
        _BaseColor("Base Color", Color) = (1,1,1,1)
        _ShadowTint("Shadow Tint", Range(0,1)) = 0.4
        _SideLitTone("Side Lit Brightness", Range(0.3,1)) = 0.62
        _TopTone("Top Face Brightness", Range(0.5,2)) = 1.5
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" }
        Cull Off

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode"="UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float4 color : COLOR; // 파티클 시스템의 startColor/colorOverLifetime 틴트+알파용 (몸통 메시는 정점 색이 없어 기본값 흰색 1,1,1,1)
            };

            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                float3 normalWS : TEXCOORD0;
                float4 vertexColor : TEXCOORD1;
            };

            CBUFFER_START(UnityPerMaterial)
            float4 _BaseColor;
            float _ShadowTint;
            float _SideLitTone;
            float _TopTone;
            CBUFFER_END

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                VertexPositionInputs vpi = GetVertexPositionInputs(IN.positionOS.xyz);
                OUT.positionHCS = vpi.positionCS;
                OUT.normalWS = TransformObjectToWorldNormal(IN.normalOS);
                OUT.vertexColor = IN.color;
                return OUT;
            }

            // 앰비언트(SampleSH)나 림 라이트처럼 표면 법선 방향에 따라 부드럽게 변하는 항을 전부 없애고,
            // 빛을 받는지 여부만으로 단계를 나눠 단색에 가깝게 칠한다(곡면에서도 얼룩 없음).
            // 윗면(위를 향하는 노멀)은 조명 방향과 무관하게 항상 가장 밝은 톤으로 고정해,
            // 옆면(빛을 받든 안 받든)과 항상 뚜렷하게 구별되도록 한다.
            float4 frag(Varyings IN) : SV_Target
            {
                float3 normalWS = normalize(IN.normalWS);
                Light mainLight = GetMainLight();

                float NdotL = dot(normalWS, mainLight.direction);
                float sideBand = NdotL > 0.0 ? _SideLitTone : _ShadowTint;

                float upFactor = saturate(normalWS.y);

                float3 baseColor = _BaseColor.rgb * IN.vertexColor.rgb;
                float3 sideColor = baseColor * sideBand;
                // 윗면은 밝기만 올리는 게 아니라 흰색 쪽으로도 살짝 당겨서(색상 자체가 달라지도록),
                // 얇은 띠 형태 캡에서 안티앨리어싱으로 옆면과 픽셀이 섞여도 여전히 뚜렷하게 구별되게 한다.
                float3 topColor = lerp(baseColor, float3(1, 1, 1), 0.35) * _TopTone;
                float3 litColor = lerp(sideColor, topColor, upFactor);

                return float4(litColor, _BaseColor.a * IN.vertexColor.a);
            }
            ENDHLSL
        }
    }
    FallBack "Universal Render Pipeline/Unlit"
}
