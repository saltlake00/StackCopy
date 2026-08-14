Shader "Custom/ToonNPR"
{
    Properties
    {
        _BaseColor("Base Color", Color) = (1,1,1,1)
        _ShadowTint("Shadow Tint", Range(0,1)) = 0.55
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
            // 빛을 받는지 여부만으로 딱 두 단계(밝음/어두움)로 나눠 단색에 가깝게 칠한다.
            // 곡면(링) 표면에서도 얼룩진 그라데이션 없이 깔끔하게 보인다.
            float4 frag(Varyings IN) : SV_Target
            {
                float3 normalWS = normalize(IN.normalWS);
                Light mainLight = GetMainLight();

                float NdotL = dot(normalWS, mainLight.direction);
                float band = NdotL > 0.0 ? 1.0 : _ShadowTint;

                float3 baseColor = _BaseColor.rgb * IN.vertexColor.rgb;
                float3 litColor = baseColor * band;

                return float4(litColor, _BaseColor.a * IN.vertexColor.a);
            }
            ENDHLSL
        }
    }
    FallBack "Universal Render Pipeline/Unlit"
}
