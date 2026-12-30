Shader "NocturneVR/Bar hardware" {
    Properties { [NoScaleOffset] _Studio ("Reflection",Cube)=""{} }
    SubShader {
        Tags {"RenderType"="Opaque" "DisableBatching"="True"}
        Pass {
            Cull Off
            CGPROGRAM
            #pragma target 4.0
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "UnityCG.cginc"
            #include "BarFinish.cginc"
            samplerCUBE _Studio;
            struct V {float4 p:POSITION;float3 n:NORMAL;float2 uv:TEXCOORD0;UNITY_VERTEX_INPUT_INSTANCE_ID};
            struct F {float4 p:SV_POSITION;float3 w:TEXCOORD0;float3 n:TEXCOORD1;float3 local:TEXCOORD2;float2 uv:TEXCOORD3; UNITY_VERTEX_OUTPUT_STEREO};
            F vert(V v){
                F o;
                UNITY_SETUP_INSTANCE_ID(v);UNITY_INITIALIZE_OUTPUT(F,o);UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.p=UnityObjectToClipPos(v.p);o.local=v.p.xyz*1000;
                o.w=mul(unity_ObjectToWorld,v.p).xyz;
                o.n=UnityObjectToWorldNormal(v.n);o.uv=v.uv;
                if(v.uv.y==1 && dot(v.n.xz,v.p.xz)<0)o.uv=float2(2,0);
                return o;
            }
            float ink(float d,float w){float aa=max(.065,.69*fwidth(d));return 1-smoothstep(w-aa,w+aa,abs(d));}
            float grain(float2 p){float3 x=frac(float3(p.xyx)*float3(.174,.113,.182));x+=dot(x,x.yzx+31.32);return frac((x.x+x.y)*x.z);}
            float4 frag(F i):SV_Target{
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float3 p=i.local;
                float a=atan2(p.x,-p.z+1e-5);
                float3 V=normalize(UnityWorldSpaceViewDir(i.w)),N=normalize(i.n);
                if(dot(V,N)<0)N=-N;
                float finish=round(i.uv.x), piece=round(i.uv.y);
                float gold=finish==1?1:0;
                float matte=finish==0?1:0;
                float hatch=0,engrave=0;
                if(piece==1){
                    float motif=abs(frac(a*.31831+.5)-.5)*3.14159;
                    float2 uv=float2(37.1*motif,p.y-73);
                    float d=length(uv),b=atan2(uv.x,uv.y+.00001);
                    float sun=max(ink(d-12,.37),ink(d-13.65,.15));
                    sun=max(sun,ink(length(uv*float2(1,1.2))-3,.71));
                    float kite=abs(uv.y)*.42+uv.x;
                    sun=max(sun,ink(kite-6.6,.23));
                    float rays=ink(sin(b*16)*max(d,2)/16,.16)*smoothstep(5,6,d)*(1-smoothstep(10,11,d));
                    sun=max(sun,rays);
                    float dash=ink(uv.x,.19)*smoothstep(15,17,abs(uv.y))*(1-smoothstep(23,27,abs(uv.y)));
                    gold=max(sun,dash);
                    float bottom=1-smoothstep(15,38,p.y+5*cos(8*a));
                    float top=smoothstep(90,116,p.y+4*cos(12*a));
                    hatch=(bottom+top)*pow(abs(sin(42*a)),12);
                    gold=max(gold,.74*hatch);
                    gold=max(gold,ink(p.y-27-4*cos(8*a),.22));
                    gold=max(gold,ink(p.y-103+3*cos(12*a),.16));
                }else if(piece==2){
                    hatch=pow(abs(sin(36*a)),9)*smoothstep(10,24,p.y);
                }else if(piece==3){
                    float r=length(p.xz);
                    engrave=smoothstep(1.4,1.15,length(float2(r-11,sin(a*8)*1.36)));
                    engrave=max(engrave,smoothstep(1.4,1.15,length(float2(r-6,sin(a*4)*1.6))));
                }else if(piece==4){
                    float ticks=max(ink(p.y-81.3,.27),max(ink(p.y-97.6,.28),ink(p.y-109.8,.31)));
                    float u=abs(frac(a*.63662+.5)-.5);
                    engrave=ticks*(1-smoothstep(.10,.11,u));
                    engrave=max(engrave,ink(sin(a*48),.17)*smoothstep(102,103,p.y)*(1-smoothstep(105.3,105.8,p.y)));
                    engrave=max(engrave,ink(abs(p.y-20)*.68+u*20-5,.17));
                }
                float brush=barBrush(p.y);
                float3 R=reflect(-V,N);
                float rough=lerp(.38,.32,gold)+.068*matte;
                float3 env=texCUBElod(_Studio,float4(R,rough*6)).rgb;
                float3 soft=texCUBElod(_Studio,float4(R,3.85)).rgb;
                float f=pow(1-saturate(dot(V,N)),4);
                float3 light=barReflection(env*.71+.24*soft+.069);
                float3 tint=lerp(barSteel,float3(.025,.043,.064),matte);
                if(finish==3)tint=float3(.016,.32,.36);
                float3 col=lerp(lerp(light*tint,barBrass(light),gold),light,f*.25);
                col+=matte*(1-gold)*float3(.007,.013,.024);
                col*=1+.6*brush-.19*hatch;
                if(finish==3)col+=float3(.006,.15,.19)*(.5+.5*cos(9*a));
                if(finish==4)col=float3(.015,.009,.006)*(.61+.7*grain(floor(p.xz*5)))+.022*soft;
                col=lerp(col,.025*col+.007,engrave);
                float3 high=max(0,col-.51);
                return float4(min(.51,col)+.489*high/(high+.489),1);
            }
            ENDCG
        }
    }
}
