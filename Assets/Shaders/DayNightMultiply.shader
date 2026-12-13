Shader "FarmGame/Day Night Multiply"
{
    Properties
    {
        [PerRendererData] _MainTex ("UI Texture", 2D) = "white" {}
        [HideInInspector] _AmbientColor ("Ambient multiplier", Color) = (1,1,1,1)
        [HideInInspector] _ViewportRect ("Viewport", Vector) = (0,0,1,1)
    }
    SubShader
    {
        Tags { "Queue"="Overlay" "IgnoreProjector"="True" "RenderType"="Transparent" }
        Cull Off Lighting Off ZWrite Off ZTest Always
        // Multiply the existing framebuffer. No scene texture, resampling, blur or lifted blacks.
        Blend DstColor Zero
        ColorMask RGB
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"
            struct appdata { float4 vertex : POSITION; };
            struct v2f { float4 position : SV_POSITION; float4 screen : TEXCOORD0; };
            float4 _AmbientColor;
            float4 _WorldBottomLeft, _WorldRight, _WorldUp, _ViewportRect;
            float4 _NightLightPositions[8];
            float4 _NightLightColors[8];
            int _NightLightCount;
            float _WindowStrength;
            v2f vert(appdata input)
            {
                v2f output;
                output.position = UnityObjectToClipPos(input.vertex);
                output.screen = ComputeScreenPos(output.position);
                return output;
            }
            half4 frag(v2f input) : SV_Target
            {
                float2 uv = (input.screen.xy / input.screen.w - _ViewportRect.xy) / _ViewportRect.zw;
                // Do not tint letterbox bars or another camera's viewport.
                if (any(uv < 0) || any(uv > 1)) return half4(1, 1, 1, 1);
                float2 world = _WorldBottomLeft.xy + uv.x * _WorldRight.xy + uv.y * _WorldUp.xy;
                world = floor(world * 16 + .5) / 16; // Light edges follow the world's pixel grid.
                half3 multiplier = _AmbientColor.rgb;
                for (int i = 0; i < _NightLightCount; i++)
                {
                    float4 light = _NightLightPositions[i];
                    float falloff = saturate(1 - distance(world, light.xy) / max(.1, light.z));
                    falloff = falloff * falloff * (3 - 2 * falloff);
                    multiplier = lerp(multiplier, max(multiplier, _NightLightColors[i].rgb),
                        falloff * light.w * _WindowStrength);
                }
                return half4(multiplier, 1);
            }
            ENDCG
        }
    }
}
