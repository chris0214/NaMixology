Shader "NocturneVR/Garden" {
    Properties { _Leaf("Mint",Float)=0 }
    SubShader {
        Tags {"RenderType"="Opaque" "DisableBatching"="True"}
        Pass {
            Cull Off
            CGPROGRAM
            #pragma target 3.5
            #pragma vertex shape
            #pragma fragment fruit
            #pragma multi_compile_instancing
            #include "UnityCG.cginc"
            struct V {float4 v:POSITION;float3 n:NORMAL;float2 uv:TEXCOORD0;UNITY_VERTEX_INPUT_INSTANCE_ID};
            struct F {float4 p:SV_POSITION;float3 n:TEXCOORD0;float3 local:TEXCOORD1;float2 uv:TEXCOORD2;float3 w:TEXCOORD3;UNITY_VERTEX_OUTPUT_STEREO};
            float _Leaf;
            F shape(V v){
                F o;UNITY_SETUP_INSTANCE_ID(v);UNITY_INITIALIZE_OUTPUT(F,o);UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.p=UnityObjectToClipPos(v.v);o.local=v.v.xyz;
                o.n=UnityObjectToWorldNormal(v.n);o.uv=v.uv;o.w=mul(unity_ObjectToWorld,v.v).xyz;
                return o;
            }
            float speck(float2 p){float3 h=frac(p.xyx*float3(.142,.223,.178));h+=dot(h,h.zxy+24.1);return frac((h.x+h.z)*h.y);}
            float4 fruit(F i):SV_Target{
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float3 V=normalize(UnityWorldSpaceViewDir(i.w));
                float3 N=normalize(i.n), L=normalize(float3(-.47,.81,-.58));
                float3 c;
                if(_Leaf>.5){
                    float x=abs(i.uv.x),t=i.uv.y;
                    float a=abs(frac((t-x*.117-x*x*.09)*7.4)-.5);
                    float ridge=exp(-30*x)+exp(-28*a)*.49;
                    float bumps=speck(floor(i.uv*float2(59,81)));
                    float nl=saturate(.37+.32*t+.27*bumps+.13*sin(t*36+x*3)-.34*x*x);
                    c=lerp(float3(.006,.063,.012),float3(.114,.49,.058),nl*nl);
                    c+=ridge*float3(.18,.21,.042)*(1-.68*t);
                }else{
                    float2 p=i.local.xz/.030;
                    float r=length(p),a=atan2(p.y,p.x+.00001);
                    float d=abs(frac(1.43239*a+.031*sin(3*a)+.024*sin(11*a))-.5)*r;
                    float mottled=speck(floor(float2(a*32+r*4,r*21+a*2)));
                    float flecks=speck(floor(i.local.xz*1640+i.local.y*672));
                    float pulp=saturate(.54*mottled+.34*flecks+.19*sin(a*165+r*8));
                    c=lerp(float3(.95,.39,.013),float3(1,.87,.23),pulp);
                    float pith=saturate(1-smoothstep(.008,.028,d)+smoothstep(.81,.86,r)+1-smoothstep(.06,.13,r));
                    c=lerp(c,float3(1,.919,.56),pith);
                    c=lerp(c,float3(1,.53+.077*flecks,.01),smoothstep(.926,.947,r));
                    c=.79*c+.11*pow(pulp,4);
                }
                float spec=pow(abs(dot(N,normalize(V+L))),24);
                return float4(c*(.66+.54*abs(dot(N,L)))+.14*spec,1);
            }
            ENDCG
        }
    }
}
