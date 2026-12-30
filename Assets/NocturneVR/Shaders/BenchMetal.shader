Shader "NocturneVR/Bench Metal" {
    Properties {
        [NoScaleOffset] _Studio ("Studio",Cube)=""{}
        _Kind ("Finish",Float)=0
        _Marks ("Large marks",Vector)=(85,98,110,0)
        _Minor ("Small marks",Vector)=(25,17,10,0)
        _Target ("Amount selected",Float)=0
        _Dose ("Current ml",Float)=0
    }
    SubShader {
        Tags { "RenderType"="Opaque" "DisableBatching"="True" "VRCFallback"="Standard" }
        Pass {
            Cull Off
            CGPROGRAM
            #pragma target 4.5
            #pragma vertex opticVert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Optics.cginc"
            #include "BarFinish.cginc"
            float _Kind,_Target,_Dose;
            float4 _Marks,_Minor;
            float stripe(float x,float r){
                float aa=clamp(.58*fwidth(x),.025,.75);
                return 1-smoothstep(r-aa,r+aa,abs(x));
            }
            float box2(float2 p,float2 r){
                float2 d=abs(p)-r;
                return 1-smoothstep(-.05,.05,max(d.x,d.y));
            }
            float glyph(float2 p,int n){
                int bits=n==0?63:n==1?6:n==2?91:n==3?79:n==4?102:n==5?109:n==6?125:n==7?7:n==8?127:111;
                float2 h=float2(.87,.155),v=h.yx;
                float c=0;
                if(bits&1)c+=box2(p-float2(0,2),h);
                if(bits&2)c+=box2(p-float2(1,1),v);
                if(bits&4)c+=box2(p-float2(1,-1),v);
                if(bits&8)c+=box2(p-float2(0,-2),h);
                if(bits&16)c+=box2(p-float2(-1,-1),v);
                if(bits&32)c+=box2(p-float2(-1,1),v);
                if(bits&64)c+=box2(p,h);
                return saturate(c);
            }
            float number(float2 p,float value){
                int n=(int)clamp(floor(value+.5),0,99);
                return glyph(p+float2(1.51,0),n/10)+glyph(p-float2(1.51,0),n%10);
            }
            float4 frag(OpticVertex i):SV_Target{
                UNITY_SETUP_INSTANCE_ID(i);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float3 p=i.local*1000,V=normalize(UnityWorldSpaceViewDir(i.world)),N=normalize(i.normal);
                if(dot(V,N)<0)N=-N;
                float3 R=reflect(-V,N);
                float cutlery=step(3.5,_Kind);
                float cap=step(.96,abs(dot(N,UnityObjectToWorldDir(float3(0,1,0)))));
                float brush=barBrush(lerp(lerp(p.y,length(p.xz),cap),p.z,cutlery));
                float3 spec=texCUBElod(_Studio,float4(R,2.62-.55*cutlery)).rgb;
                float3 soft=texCUBElod(_Studio,float4(R,4.65)).rgb;
                float a=atan2(p.x,-p.z+.00001);
                float3 light=barReflection(.07+.68*spec+.27*soft);
                float3 silver=light*barSteel*(1+brush);
                float3 gold=barBrass(light)*(1+.46*brush);
                float3 navy=barReflection(.055+soft)*float3(.042,.072,.109)+.007;
                float3 col=silver;
                if(_Kind<2.5){
                    float h=_Kind<1.5?p.y:112-p.y;
                    float end=_Kind<1.5?150:112;
                    float dash=stripe(h-15,.4)+stripe(h-18,.7)+stripe(h-end+8,.4);
                    float trimLine=step(end-4,h)+step(h,6);
                    float2 q=float2((frac(a*.31831+.5)-.5)*109,h-end*.51);
                    float d=length(q);
                    float crest=stripe(d-12,.46)+stripe(d-10.7,.18);
                    crest+=stripe(abs(q.x)+abs(q.y)*.55-4,.34);
                    crest+=stripe(abs(q.y)-17,.45)*stripe(q.x,3);
                    col=lerp(silver,navy,.86*stripe(h-end*.51,23));
                    col=lerp(col,gold,saturate(trimLine+dash+crest));
                }else if(_Kind<3.5){
                    bool flipped=_Target>0&&_Target<=30;
                    float h=flipped?124-p.y:p.y;
                    float angle=flipped?-a:a;
                    float x=(frac(angle*.477465+.5)-.5)*2.094*length(p.xz);
                    float d=min(min(abs(p.y-_Marks.x),abs(p.y-_Marks.y)),abs(p.y-_Marks.z));
                    d=min(d,min(min(abs(p.y-_Minor.x),abs(p.y-_Minor.y)),abs(p.y-_Minor.z)));
                    float mark=stripe(d,.29)*(.33+.67*stripe(abs(x)-.01,6));
                    col=lerp(gold,navy,saturate(mark));
                    col=lerp(col,navy,stripe(p.y-55,4.5));
                    float glass=flipped?69:55;
                    float live=flipped?99:90;
                    if(abs(p.y-55)<4.6&&abs(x)<6){
                        float t=number(float2(x,h-glass)/1.36,_Target);
                        col=lerp(col,float3(1,.74,.29),t);
                    }
                    if(_Dose>=0&&abs(h-live)<5.3&&abs(x)<7){
                        col=navy+number(float2(x,h-live)/1.84,_Dose)*float3(.39,1,.92);
                    }
                    if(p.y<1.2||p.y>122.8)col=silver;
                }else col=lerp(gold,silver,step(-.5,p.y)*step(-40,p.z));
                return float4(col,1);
            }
            ENDCG
        }
    }
}
