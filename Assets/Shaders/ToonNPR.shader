Shader "Custom/ToonNPR"
{
    Properties
    {
        _BaseColor("Base Color", Color) = (1,1,1,1)
        _ShadowTint("Shadow Tint", Range(0,1)) = 0.4
        _SideLitTone("Side Lit Brightness", Range(0.3,1)) = 0.62
        _TopTone("Top Face Brightness", Range(0.5,2)) = 1.5
        _TopThreshold("Top Face Threshold", Range(0.5,1)) = 0.9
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
                float4 color : COLOR; // 파티클 시스템의 startColor/colorOverLifetime 틴트 + 알파용 (몸통 메시는 정점 색이 없어 기본값 흰색 1,1,1,1)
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
            float _TopThreshold;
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

            // 윗면 (Y 축 방향 노멀) 은 ZX 평면과 평행한 면만 따로 구분하여 항상 밝게,
            // 옆면은 조명 방향에 따라서만 밝기 결정 (lerp 없이 threshold 로 딱 자름).
            float4 frag(Varyings IN) : SV_Target
            {
                float3 normalWS = normalize(IN.normalWS);
                Light mainLight = GetMainLight();

                float NdotL = dot(normalWS, mainLight.direction);
                float upFactor = saturate(normalWS.y);

                float3 baseColor = _BaseColor.rgb * IN.vertexColor.rgb;

                // 윗면 (normal.y >= threshold): ZX 평면과 평행한 면 - 무조건 가장 밝게
                if (upFactor >= _TopThreshold)
                {
                    return float4(baseColor * _TopTone, _BaseColor.a * IN.vertexColor.a);
                }
                // 옆면: 조명 방향에 따라서만 밝기 결정
                else
                {
                    float sideBand = NdotL > 0.0 ? _SideLitTone : _ShadowTint;
                    return float4(baseColor * sideBand, _BaseColor.a * IN.vertexColor.a);
                }
            }
            ENDHLSL
        }
    }
    FallBack "Universal Render Pipeline/Unlit"
}
