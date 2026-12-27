// The kit material: a flat colour with a thin rim where the surface turns away from
// the eye. Twelve tuned hues will never fully separate a dark body from a dark floor
// at twenty pixels, but a bright edge does it for all fourteen at once, and it reads
// as light catching a shoulder rather than as a drawn outline.
//
// A surface shader because this is the built-in pipeline: it keeps the directional
// shadows, the fog and the light passes that the Standard shader was giving us.
Shader "Areka/KitRim"
{
    Properties
    {
        _Color ("Kit", Color) = (1,1,1,1)
        _RimColor ("Rim", Color) = (1.0,0.95,0.84,1)
        _RimPower ("Rim Power", Range(0.5, 8)) = 2.6
        _RimStrength ("Rim Strength", Range(0, 1)) = 0.38
        _Smooth ("Smoothness", Range(0, 1)) = 0.14
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" }
        LOD 200

        CGPROGRAM
        #pragma surface surf Standard fullforwardshadows
        #pragma target 3.0

        fixed4 _Color;
        fixed4 _RimColor;
        half _RimPower;
        half _RimStrength;
        half _Smooth;

        struct Input
        {
            float3 viewDir;
            float3 worldNormal;
            INTERNAL_DATA
        };

        void surf(Input IN, inout SurfaceOutputStandard o)
        {
            o.Albedo = _Color.rgb;
            o.Metallic = 0.0;
            o.Smoothness = _Smooth;
            o.Alpha = 1.0;
            float3 n = WorldNormalVector(IN, o.Normal);
            half rim = 1.0 - saturate(dot(normalize(IN.viewDir), n));
            o.Emission = _RimColor.rgb * pow(rim, _RimPower) * _RimStrength;
        }
        ENDCG
    }
    Fallback "Standard"
}
