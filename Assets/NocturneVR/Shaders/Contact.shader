Shader "NocturneVR/Studio Contact"
{
    Properties { _Square ("Foot shape",Range(2,5))=2
        _Opacity ("Opacity",Range(0,1))=1
    }
    SubShader {
        Tags { "Queue"="Transparent-100" "RenderType"="Transparent" }
        Pass {
            ZWrite Off Cull Off Blend One OneMinusSrcAlpha
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "UnityCG.cginc"
            float _Square,_Opacity;
            struct Out {float4 vertex:SV_POSITION;float2 uv:TEXCOORD0; UNITY_VERTEX_OUTPUT_STEREO};
            Out vert(appdata_base v){
                UNITY_SETUP_INSTANCE_ID(v);
                Out o;
                UNITY_INITIALIZE_OUTPUT(Out,o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.uv=v.texcoord.xy;
                o.vertex=UnityObjectToClipPos(v.vertex);
                return o;
            }
            float4 frag(Out i):SV_Target {
                float2 p=(i.uv-.5)*5;
                float r=pow(dot(pow(abs(p),_Square),float2(1,1)),1/_Square);
                float d=.57*exp(-r*r*.96)+.46*(1-smoothstep(.87,1.1,r));
                return float4(0,0,0,saturate(d)*_Opacity);
            }
            ENDCG
        }
    }
}
