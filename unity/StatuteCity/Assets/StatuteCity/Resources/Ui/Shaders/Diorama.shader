Shader "Hidden/StatuteCity/Diorama"
{
    // Flat-shaded terrain model material (UI spec §16 D13): no lights, no real-time shadows. Shading is baked into the
    // mesh vertex colours; the texture multiplies them (wood, blob shadows) or supplies the building glyph strokes
    // (white strokes with alpha over the tinted side). Built-in render pipeline, render queues set per material.
    Properties
    {
        _MainTex ("Texture", 2D) = "white" {}
        _GlyphInk ("Glyph Ink", Color) = (0.17, 0.11, 0.05, 1)
        _GlyphMix ("Glyph Mix", Range(0, 1)) = 0
        _Color ("Color", Color) = (1, 1, 1, 1)
    }
    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "IgnoreProjector" = "True" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite On
        Cull Off
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            fixed4 _GlyphInk;
            float _GlyphMix;
            fixed4 _Color;

            struct appdata
            {
                float4 vertex : POSITION;
                float2 uv : TEXCOORD0;
                fixed4 color : COLOR;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
                fixed4 color : COLOR;
            };

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                o.color = v.color * _Color;
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                fixed4 t = tex2D(_MainTex, i.uv);
                fixed4 c = i.color;
                fixed3 rgb = c.rgb * t.rgb;
                float glyph = saturate(t.a * _GlyphMix);
                rgb = lerp(rgb, c.rgb * _GlyphInk.rgb, glyph);
                float alpha = _GlyphMix > 0.5 ? c.a : c.a * t.a;
                return fixed4(rgb, alpha);
            }
            ENDCG
        }
    }
}
