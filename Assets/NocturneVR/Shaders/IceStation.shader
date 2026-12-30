Shader "NocturneVR/Ice Station" {
    Properties {
        [NoScaleOffset] _Studio ("Studio",Cube)=""{}
        _Kind ("Part",Float)=0
        _Pulse ("In use",Float)=0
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
            float _Kind,_Pulse;
            float band(float x,float w){
                float aa=clamp(.54*fwidth(x),.1,1.35);
                return 1-smoothstep(w-aa,w+aa,abs(x));
            }
            float segment(float2 p,float2 a,float2 b){
                float2 d=b-a;
                return length(p-a-d*saturate(dot(p-a,d)/dot(d,d)));
            }
            float4 frag(OpticVertex i):SV_Target{
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float3 p=i.local*1000,V=normalize(UnityWorldSpaceViewDir(i.world)),N=normalize(i.normal);
                float3 R=reflect(-V,N);
                bool brass=(_Kind>=3.5 && _Kind<6.5);
                float3 spec=texCUBElod(_Studio,float4(R,brass?2.19:1.65)).rgb;
                float3 env=texCUBElod(_Studio,float4(R,brass?4.2:3.6)).rgb;
                float3 light=.15+.68*spec+.27*env;
                float3 metal=barReflection(light);
                float3 gold=barBrass(metal);
                float3 ink=(brass?metal:light)*float3(.032,.073,.094)+.009;
                float3 col=gold;
                if(_Kind<2.5){
                    float2 q=p.xz;
                    float r=length(q);
                    float a=atan2(q.x,q.y+.0001);
                    float3 tone=_Kind<.5?float3(1,.38,.14):_Kind<1.5?float3(.17,.72,.84):float3(.97,.71,.32);
                    float2 u=float2(abs(q.x),q.y);
                    float d;
                    if(_Kind<.5){
                        d=min(segment(u,float2(0,13),float2(0,-9)),segment(u,float2(0,-9),float2(9,0)));
                        d=min(d,segment(u,float2(0,-14),float2(11,-14)));
                    }else if(_Kind<1.5){
                        float angle=(frac(a*.95493+.5)-.5)*1.0472;
                        float2 v=r*float2(abs(sin(angle)),cos(angle));
                        d=min(segment(v,float2(0,24),float2(0,43)),segment(v,float2(0,32),float2(7,40)));
                        d=min(d,length(v-float2(0,48))-.65);
                    }else{
                        // The return mark has a pitched roof and an arched doorway.
                        d=segment(u,float2(0,15),float2(18,1));
                        d=min(d,segment(u,float2(13,4),float2(13,-13)));
                        d=min(d,segment(u,float2(15,-13),float2(4.4,-13)));
                        d=min(d,segment(u,float2(4.4,-13),float2(4.4,-6)));
                        d=min(d,abs(length(float2(u.x,max(0,u.y+6)))-4.4)+max(0,-6-u.y));
                    }
                    float icon=band(d,_Kind<.5?1.23:1.02);
                    float perforation=band(length(frac(q/6)-.5),.202)*step(25,r)*step(r,52);
                    float groove=band(r-57,.57);
                    float3 enamel=.008+metal*float3(.028,.058,.069);
                    col=enamel*(1-.74*perforation)+tone*((icon+.76*groove)*(.86+1.75*_Pulse)+.42*_Pulse);
                }else if(_Kind<3.5)col=float3(.28,.8,1.25)+.7*spec;
                else if(_Kind>6.5)col=float3(.14,.23,.29)+light*float3(.29,.45,.56);
                else if(_Kind>4.5){
                    float a=atan2(p.x,-p.z+.001);
                    float2 q=float2((frac(a*.477465+.5)-.5)*126,p.y-55);
                    float r=length(q);
                    float mark=band(r-19,.62)+band(r-17,.23);
                    if(_Kind<5.5){
                        float2 u=float2(abs(q.x),q.y);
                        mark+=band(segment(u,float2(0,11),float2(10,5.5)),.78)
                            +band(segment(u,float2(0,0),float2(10,5.5)),.78)
                            +band(segment(u,float2(10,5.5),float2(10,-5.5)),.78)
                            +band(segment(u,float2(0,-11),float2(10,-5.5)),.78)
                            +band(segment(u,float2(0,0),float2(0,-11)),.78);
                    }else{
                        float2 t=mul(float2x2(.8,.6,-.6,.8),q);
                        mark+=band(abs(frac(t.x/8)-.5)+abs(frac(t.y/8)-.5)-.32,.09)*step(r,12);
                    }
                    float knurl=.5+.5*cos(a*128);
                    col=lerp(ink*(1+.31*knurl),gold+.045,saturate(mark+band(p.y-12,1)+band(p.y-15,.3)+band(p.y-96,.5)));
                }
                else return float4(gold*(1+.37*barBrush(length(p.xz))),1);
                return float4(col/(.87+.55*col),1);
            }
            ENDCG
        }
    }
}
