// Imagem de card dentro de listas com rolagem. O material do pacote do jogo ignora a mascara da lista,
// e o card aparecia por cima das bordas do painel. Este respeita o recorte e mantem a troca suave do carregamento.
Shader "OmniDeck/Carta na Lista"
{
    Properties
    {
        _MainTex ("Card", 2D) = "white" {}
        _LoadingTex ("Carregando", 2D) = "white" {}
        _LoadingBlend ("Carregando (0 a 1)", Range(0, 1)) = 0
        _Color ("Tint", Color) = (1,1,1,1)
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

            sampler2D _MainTex, _LoadingTex; fixed4 _Color; float4 _ClipRect; float _LoadingBlend;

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
                fixed4 cor = lerp(tex2D(_MainTex, i.uv), tex2D(_LoadingTex, i.uv), _LoadingBlend) * i.color;
                #ifdef UNITY_UI_CLIP_RECT
                cor.a *= UnityGet2DClipping(i.local, _ClipRect);
                #endif
                return cor;
            }
            ENDCG
        }
    }
}
