Shader "Custom/ToonNPR"
{
    Properties
    {
        _BaseColor("Base Color", Color) = (1,1,1,1)
        _ShadowTint("Shadow Tint", Range(0,1)) = 0.55
        _RimColor("Rim Color", Color) = (1,1,1,1)
        _RimPower("Rim Power", Range(0.1,8)) = 3
        _RimIntensity("Rim Intensity", Range(0,1)) = 0.25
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
                float3 positionWS : TEXCOORD1;
                float4 vertexColor : TEXCOORD2;
            };

            CBUFFER_START(UnityPerMaterial)
            float4 _BaseColor;
            float _ShadowTint;
            float4 _RimColor;
            float _RimPower;
            float _RimIntensity;
            CBUFFER_END

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                VertexPositionInputs vpi = GetVertexPositionInputs(IN.positionOS.xyz);
                OUT.positionHCS = vpi.positionCS;
                OUT.positionWS = vpi.positionWS;
                OUT.normalWS = TransformObjectToWorldNormal(IN.normalOS);
                OUT.vertexColor = IN.color;
                return OUT;
            }

            float4 frag(Varyings IN) : SV_Target
            {
                float3 normalWS = normalize(IN.normalWS);
                Light mainLight = GetMainLight();

                // 부드러운 그라데이션 대신 2단계로 딱 잘라 카툰 느낌의 명/암만 표현한다.
                float NdotL = dot(normalWS, mainLight.direction);
                float band = NdotL > 0.0 ? 1.0 : _ShadowTint;

                float3 ambient = SampleSH(normalWS);
                float3 baseColor = _BaseColor.rgb * IN.vertexColor.rgb;
                float3 litColor = baseColor * (mainLight.color * band + ambient);

                float3 viewDirWS = normalize(GetWorldSpaceViewDir(IN.positionWS));
                float rim = pow(1.0 - saturate(dot(normalWS, viewDirWS)), _RimPower);
                litColor += _RimColor.rgb * rim * _RimIntensity;

                return float4(litColor, _BaseColor.a * IN.vertexColor.a);
            }
            ENDHLSL
        }
    }
    FallBack "Universal Render Pipeline/Unlit"
}
