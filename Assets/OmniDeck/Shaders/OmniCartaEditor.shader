// Imagem de carta do editor de deck: cantos arredondados, cor apagada para o que falta e recorte da lista.
Shader "OmniDeck/Carta do Editor"
{
    Properties
    {
        [PerRendererData] _MainTex ("Carta", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        _Saturacao ("Saturacao", Range(0, 1)) = 1
        _Brilho ("Brilho", Range(0, 1)) = 1
        _Raio ("Raio do canto (parte da largura)", Range(0, 0.2)) = 0.045
        _Proporcao ("Largura / altura", Float) = 0.686
        [HideInInspector] _StencilComp ("Stencil Comparison", Float) = 8
        [HideInInspector] _Stencil ("Stencil ID", Float) = 0
        [HideInInspector] _StencilOp ("Stencil Operation", Float) = 0
        [HideInInspector] _StencilWriteMask ("Stencil Write Mask", Float) = 255
        [HideInInspector] _StencilReadMask ("Stencil Read Mask", Float) = 255
        [HideInInspector] _ColorMask ("Color Mask", Float) = 15
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "IgnoreProjector"="True" "RenderType"="Transparent" "PreviewType"="Plane" }
        Stencil { Ref [_Stencil] Comp [_StencilComp] Pass [_StencilOp] ReadMask [_StencilReadMask] WriteMask [_StencilWriteMask] }
        Cull Off Lighting Off ZWrite Off
        ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha, One OneMinusSrcAlpha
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

            sampler2D _MainTex; fixed4 _Color; float4 _ClipRect; float _Saturacao, _Brilho, _Raio, _Proporcao;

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
                fixed4 cor = tex2Dbias(_MainTex, float4(i.uv, 0, -0.6)) * i.color;
                cor.rgb = lerp(dot(cor.rgb, fixed3(0.213, 0.715, 0.072)).xxx, cor.rgb, _Saturacao) * _Brilho;
                // Distancia ate o retangulo de cantos redondos, em partes da largura.
                float2 meio = float2(0.5, 0.5 / _Proporcao);
                float2 q = abs(i.uv - 0.5) * float2(1, 1 / _Proporcao) - meio + _Raio;
                float d = length(max(q, 0)) + min(max(q.x, q.y), 0) - _Raio;
                cor.a *= saturate(0.5 - d / max(fwidth(d), 1e-5));
                #ifdef UNITY_UI_CLIP_RECT
                cor.a *= UnityGet2DClipping(i.local, _ClipRect);
                #endif
                return cor;
            }
            ENDCG
        }
    }
}
