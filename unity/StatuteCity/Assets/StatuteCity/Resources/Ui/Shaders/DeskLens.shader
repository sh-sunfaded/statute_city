// The desk's lens (UI spec §11 D6): depth of field and the warm light of a desk lamp, in one image effect for the built-in
// render pipeline. Everything the desk camera sees lies on (or a few millimetres above) the desk plane, so the depth of a
// pixel is found by intersecting its view ray with that plane instead of reading a depth buffer (uGUI writes no depth).
// The lamp is a pool of light computed on the plane (a baked-style light, no realtime shadows).
// Pass 0: downsample to half size. 1/2: separable Gaussian blur. 3: composite (blur by circle of confusion, then the lamp).
Shader "Hidden/StatuteCity/DeskLens"
{
    Properties
    {
        _MainTex ("Source", 2D) = "white" {}
        _BlurTex ("Blurred", 2D) = "black" {}
    }

    CGINCLUDE
    #include "UnityCG.cginc"

    sampler2D _MainTex;
    float4 _MainTex_TexelSize;
    sampler2D _BlurTex;
    float4 _BlurStep;      // xy: one tap in uv
    float4 _CamPos;        // xyz: camera position; w: height of the desk plane
    float4 _RayBL;         // world view ray through the bottom-left corner, scaled to a view depth of 1
    float4 _RayRight;      // added across the width
    float4 _RayUp;         // added across the height
    float4 _Focus;         // x: near edge of the sharp range, y: far edge (view depth), z: 1 / ramp length, w: strength
    float4 _LampPos;       // xz: lamp position on the desk, w: radius of the pool
    float4 _LampColor;     // rgb: warm light added at the centre of the pool
    float4 _Ambient;       // rgb: light everywhere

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

    fixed4 fragDown(v2f i) : SV_Target
    {
        float2 d = _MainTex_TexelSize.xy * 0.5;
        fixed4 c = tex2D(_MainTex, i.uv + float2(-d.x, -d.y));
        c += tex2D(_MainTex, i.uv + float2(d.x, -d.y));
        c += tex2D(_MainTex, i.uv + float2(-d.x, d.y));
        c += tex2D(_MainTex, i.uv + float2(d.x, d.y));
        return c * 0.25;
    }

    fixed4 fragBlur(v2f i) : SV_Target
    {
        float2 s = _BlurStep.xy;
        fixed4 c = tex2D(_MainTex, i.uv) * 0.2270270270;
        c += (tex2D(_MainTex, i.uv + s * 1.0) + tex2D(_MainTex, i.uv - s * 1.0)) * 0.1945945946;
        c += (tex2D(_MainTex, i.uv + s * 2.0) + tex2D(_MainTex, i.uv - s * 2.0)) * 0.1216216216;
        c += (tex2D(_MainTex, i.uv + s * 3.0) + tex2D(_MainTex, i.uv - s * 3.0)) * 0.0540540541;
        c += (tex2D(_MainTex, i.uv + s * 4.0) + tex2D(_MainTex, i.uv - s * 4.0)) * 0.0162162162;
        return c;
    }

    fixed4 fragComposite(v2f i) : SV_Target
    {
        // screen position with v = 0 at the bottom, also when the source arrives upside down
        float2 suv = i.uv;
        #if UNITY_UV_STARTS_AT_TOP
        if (_MainTex_TexelSize.y < 0) suv.y = 1.0 - suv.y;
        #endif

        float3 ray = _RayBL.xyz + suv.x * _RayRight.xyz + suv.y * _RayUp.xyz;   // view depth 1 along this ray
        float depth = ray.y < -1e-5 ? (_CamPos.w - _CamPos.y) / ray.y : 1e4;
        float3 p = _CamPos.xyz + ray * depth;

        float coc = saturate((depth - _Focus.y) * _Focus.z) + saturate((_Focus.x - depth) * _Focus.z);
        coc = saturate(coc) * _Focus.w;

        fixed4 sharp = tex2D(_MainTex, i.uv);
        fixed4 blurred = tex2D(_BlurTex, suv);
        float3 c = lerp(sharp.rgb, blurred.rgb, coc);

        float r = distance(p.xz, _LampPos.xz) / max(_LampPos.w, 1e-4);
        float pool = 1.0 / (1.0 + r * r);
        c *= _Ambient.rgb + _LampColor.rgb * pool;
        return fixed4(c, 1.0);
    }
    ENDCG

    SubShader
    {
        Cull Off ZWrite Off ZTest Always

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment fragDown
            ENDCG
        }
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment fragBlur
            ENDCG
        }
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment fragBlur
            ENDCG
        }
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment fragComposite
            ENDCG
        }
    }
    Fallback Off
}
