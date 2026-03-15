// ──────────────────────────────────────────────────────────────────────────────
// MagicProjectile.shader
// Standard Built-in Pipeline CG shader for the Wizard's magic bolt projectile.
// Renders a glowing, pulsing orb with emissive fresnel and team-coloured tint.
// ──────────────────────────────────────────────────────────────────────────────
Shader "Custom/MagicProjectile"
{
    Properties
    {
        // Core colour of the magic bolt (set by script based on team)
        _BaseColor ("Base Color", Color) = (0.2, 0.6, 1.0, 1.0)

        // Emissive glow intensity multiplier
        _GlowIntensity ("Glow Intensity", Range(1, 10)) = 4.0

        // Speed of the pulsing animation
        _PulseSpeed ("Pulse Speed", Range(0.5, 10)) = 3.0

        // Fresnel (rim-light) power for the outer glow
        _FresnelPower ("Fresnel Power", Range(0.5, 5)) = 2.0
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
            Name "MagicBolt"
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Back

            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            #include "UnityCG.cginc"

            // ── Uniforms ────────────────────────────────────────────────
            fixed4 _BaseColor;
            float  _GlowIntensity;
            float  _PulseSpeed;
            float  _FresnelPower;

            // ── Vertex Input / Output ───────────────────────────────────
            struct appdata
            {
                float4 vertex : POSITION;
                float3 normal : NORMAL;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float3 normalWS : TEXCOORD0;
                float3 viewDirWS : TEXCOORD1;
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

                return o;
            }

            // ── Fragment Shader ─────────────────────────────────────────
            fixed4 frag(v2f i) : SV_Target
            {
                // Normalize interpolated vectors
                float3 normalWS  = normalize(i.normalWS);
                float3 viewDirWS = normalize(i.viewDirWS);

                // Fresnel rim glow — brighter at edges
                float fresnel = pow(1.0 - saturate(dot(normalWS, viewDirWS)), _FresnelPower);

                // Pulsing animation — sinusoidal oscillation over time
                float pulse = 0.7 + 0.3 * sin(_Time.y * _PulseSpeed);

                // Final emissive colour
                float3 glow = _BaseColor.rgb * _GlowIntensity * pulse;
                float3 finalColor = glow + glow * fresnel;

                // Alpha: core is opaque, edges fade via fresnel
                float alpha = saturate(0.6 + fresnel * 0.4) * _BaseColor.a;

                return fixed4(finalColor, alpha);
            }
            ENDCG
        }
    }
    Fallback "Sprites/Default"
}
