// ──────────────────────────────────────────────────────────────────────────────
// ArrowProjectile.shader
// Standard Built-in Pipeline CG shader for the Ranger's arrow projectile.
// Renders an elongated shape with a directional trail glow and team colour.
// ──────────────────────────────────────────────────────────────────────────────
Shader "Custom/ArrowProjectile"
{
    Properties
    {
        // Core colour of the arrow (set by script based on team)
        _BaseColor ("Base Color", Color) = (0.8, 0.6, 0.2, 1.0)

        // Emissive trail intensity
        _TrailIntensity ("Trail Intensity", Range(0.5, 8)) = 3.0

        // How much the trail effect extends along the surface
        _TrailFalloff ("Trail Falloff", Range(0.5, 5)) = 2.5

        // Fresnel power for edge highlighting
        _FresnelPower ("Fresnel Power", Range(0.5, 5)) = 1.5
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "Queue" = "Transparent"
        }

        Pass
        {
            Name "ArrowTrail"
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Back

            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            #include "UnityCG.cginc"

            // ── Uniforms ────────────────────────────────────────────────
            fixed4 _BaseColor;
            float  _TrailIntensity;
            float  _TrailFalloff;
            float  _FresnelPower;

            // ── Vertex Input / Output ───────────────────────────────────
            struct appdata
            {
                float4 vertex : POSITION;
                float3 normal : NORMAL;
                float2 uv     : TEXCOORD0;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float3 normalWS : TEXCOORD0;
                float3 viewDirWS : TEXCOORD1;
                float2 uv       : TEXCOORD2;
                float3 posOS    : TEXCOORD3;
            };

            // ── Vertex Shader ───────────────────────────────────────────
            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);

                // Normal in world space
                o.normalWS = UnityObjectToWorldNormal(v.normal);

                // View direction in world space
                float3 worldPos = mul(unity_ObjectToWorld, v.vertex).xyz;
                o.viewDirWS = normalize(UnityWorldSpaceViewDir(worldPos));

                o.uv = v.uv;
                o.posOS = v.vertex.xyz;

                return o;
            }

            // ── Fragment Shader ─────────────────────────────────────────
            fixed4 frag(v2f i) : SV_Target
            {
                float3 normalWS  = normalize(i.normalWS);
                float3 viewDirWS = normalize(i.viewDirWS);

                // Fresnel rim highlight
                float fresnel = pow(1.0 - saturate(dot(normalWS, viewDirWS)), _FresnelPower);

                // Directional trail: brighter at the rear (negative Y in object space
                // for a capsule oriented along its local Y axis)
                float trailGrad = saturate(-i.posOS.y + 0.5);
                float trail = pow(trailGrad, _TrailFalloff) * _TrailIntensity;

                // Combine base colour with trail glow and rim
                float3 baseCol  = _BaseColor.rgb;
                float3 glowCol  = baseCol * (1.0 + trail + fresnel * 1.5);

                // Alpha: solid core with fading trail at the rear
                float alpha = saturate(0.8 + fresnel * 0.2) * _BaseColor.a;

                // Slight flicker for a "flying" feeling
                float flicker = 0.9 + 0.1 * sin(_Time.y * 15.0 + i.posOS.y * 10.0);
                glowCol *= flicker;

                return fixed4(glowCol, alpha);
            }
            ENDCG
        }
    }
    Fallback "Sprites/Default"
}
