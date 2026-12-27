// One pass, built-in pipeline. Bright pass, a wide blur from a handful of taps,
// a filmic tonemap, a vignette and a split tone with warm highlights and cool
// shadows. No second buffer, no compute, no URP: OnRenderImage hands the whole
// frame in and this returns it graded.
Shader "Areka/PostFx"
{
    Properties
    {
        _MainTex ("Base", 2D) = "white" {}
    }
    SubShader
    {
        Cull Off ZWrite Off ZTest Always
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            float4 _MainTex_TexelSize;
            float _Bloom;
            float _Threshold;
            float _Vignette;
            float _Exposure;
            float4 _ShadowTint;
            float4 _HighlightTint;

            struct v2f
            {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            v2f vert(appdata_img v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.texcoord;
                return o;
            }

            float3 Bright(float3 c)
            {
                float l = dot(c, float3(0.2126, 0.7152, 0.0722));
                return c * saturate((l - _Threshold) / max(0.0001, 1.0 - _Threshold));
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float2 t = _MainTex_TexelSize.xy;
                float3 base = tex2D(_MainTex, i.uv).rgb;

                // Nine taps in a ring plus the centre: a wide, soft glow for the
                // cost of one pass. Only what is brighter than the threshold
                // contributes, so the pitch stays sharp and the gold and the lamps
                // bleed.
                // Written out rather than looped over an array: GLES3 compilers are
                // inconsistent about local array initialisers in a fragment shader,
                // and a shader that fails to compile is a black screen.
                float2 o = t * 14.0;
                float3 glow = Bright(base) * 0.25;
                glow += Bright(tex2D(_MainTex, i.uv + float2( o.x, 0.0)).rgb) * 0.09375;
                glow += Bright(tex2D(_MainTex, i.uv + float2(-o.x, 0.0)).rgb) * 0.09375;
                glow += Bright(tex2D(_MainTex, i.uv + float2(0.0,  o.y)).rgb) * 0.09375;
                glow += Bright(tex2D(_MainTex, i.uv + float2(0.0, -o.y)).rgb) * 0.09375;
                glow += Bright(tex2D(_MainTex, i.uv + float2( o.x,  o.y) * 0.7).rgb) * 0.09375;
                glow += Bright(tex2D(_MainTex, i.uv + float2(-o.x,  o.y) * 0.7).rgb) * 0.09375;
                glow += Bright(tex2D(_MainTex, i.uv + float2( o.x, -o.y) * 0.7).rgb) * 0.09375;
                glow += Bright(tex2D(_MainTex, i.uv + float2(-o.x, -o.y) * 0.7).rgb) * 0.09375;
                float3 c = base + glow * _Bloom;

                // Exposure then a filmic curve: highlights roll off instead of
                // clipping, which is what makes a floodlit cage read as bright
                // rather than as blown out.
                c *= _Exposure;
                c = (c * (2.51 * c + 0.03)) / (c * (2.43 * c + 0.59) + 0.14);
                c = saturate(c);

                // Split tone: warm the highlights, cool the shadows.
                float l = dot(c, float3(0.2126, 0.7152, 0.0722));
                float3 tint = lerp(_ShadowTint.rgb, _HighlightTint.rgb, saturate(l * 1.4));
                c = lerp(c, c * tint, 0.55);

                // Heavy vignette: the corner of a phone screen is where attention
                // leaks, and a cage should feel lit from inside.
                float2 d = i.uv - 0.5;
                float v = 1.0 - saturate(dot(d, d) * _Vignette);
                c *= v * v;

                return fixed4(c, 1.0);
            }
            ENDCG
        }
    }
    Fallback Off
}
