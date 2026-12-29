// Luz da abertura de pacotes: soma o desenho ao que esta atras. A mistura pode ser trocada no material.
Shader "OmniDeck/Soma"
{
    Properties
    {
        [PerRendererData] _MainTex ("Desenho", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        [Enum(UnityEngine.Rendering.BlendMode)] _Origem ("Mistura da origem", Float) = 5
        [Enum(UnityEngine.Rendering.BlendMode)] _Destino ("Mistura do destino", Float) = 1
        _Cantos ("Canto redondo do recorte (parte da largura)", Range(0, 0.2)) = 0
        [HideInInspector] _StencilComp ("Stencil Comparison", Float) = 8
        [HideInInspector] _Stencil ("Stencil ID", Float) = 0
        [HideInInspector] _StencilOp ("Stencil Operation", Float) = 0
        [HideInInspector] _StencilWriteMask ("Stencil Write Mask", Float) = 255
        [HideInInspector] _StencilReadMask ("Stencil Read Mask", Float) = 255
        [HideInInspector] _ColorMask ("Color Mask", Float) = 15
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "IgnoreProjector"="True" "RenderType"="Transparent" "PreviewType"="Plane" "CanUseSpriteAtlas"="True" }
        Stencil { Ref [_Stencil] Comp [_StencilComp] Pass [_StencilOp] ReadMask [_StencilReadMask] WriteMask [_StencilWriteMask] }
        Cull Off Lighting Off ZWrite Off
        ZTest [unity_GUIZTestMode]
        Blend [_Origem] [_Destino], Zero One
        ColorMask [_ColorMask]
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            #include "UnityUI.cginc"
            #pragma multi_compile_local _ UNITY_UI_CLIP_RECT

            struct appdata { float4 vertex : POSITION; float4 color : COLOR; float2 uv : TEXCOORD0; };
            struct v2f { float4 vertex : SV_POSITION; fixed4 color : COLOR; float2 uv : TEXCOORD0; float2 local : TEXCOORD1; };

            sampler2D _MainTex; fixed4 _Color; float4 _ClipRect; float _Cantos;

            v2f vert(appdata v)
            {
                v2f o;
                o.vertex = UnityObjectToClipPos(v.vertex);
                o.local = v.vertex.xy;
                o.uv = v.uv;
                o.color = v.color * _Color;
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                fixed4 cor = tex2D(_MainTex, i.uv) * i.color;
                #ifdef UNITY_UI_CLIP_RECT
                cor.a *= UnityGet2DClipping(i.local, _ClipRect);
                float2 meio = (_ClipRect.zw - _ClipRect.xy) / 2;
                float raio = _Cantos * meio.x * 2;
                float2 q = abs(i.local - (_ClipRect.xy + _ClipRect.zw) / 2) - meio + raio;
                cor.a *= _Cantos > 0 ? saturate(0.5 - (length(max(q, 0)) - raio) / max(fwidth(i.local.x), 1e-5)) : 1;
                #endif
                return cor;
            }
            ENDCG
        }
    }
}
