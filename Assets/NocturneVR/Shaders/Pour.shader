Shader "NocturneVR/Pour" {
    Properties {
        _IOR ("IOR",Float)=1.358
        _Roughness ("Roughness",Float)=.055
        _Reflection ("Reflection",Float)=.84
        _StudioMix ("Studio",Range(0,1))=1
        [NoScaleOffset] _Studio ("Softboxes",Cube)=""{}
    }
    SubShader {
        Tags { "Queue"="Transparent+3" "RenderType"="Transparent" "DisableBatching"="True" }
        GrabPass { "_VRBarSolids" }
        Pass {
            Tags { "LightMode"="ForwardBase" }
            Cull Off ZWrite On
            CGPROGRAM
            #pragma target 5.0
            #pragma only_renderers d3d11
            #pragma vertex flowing
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma multi_compile_fwdbase nolightmap nodirlightmap nodynlightmap novertexlight
            #include "Optics.cginc"
            UNITY_DECLARE_SCREENSPACE_TEXTURE(_VRBarSolids);
            float4 _BarTint,_Potion,_Radiance;
            float4 _Lip, _Target, _Travel;
            float4 _ThreadRoot, _Finish; // elapsed since shut-off, draw, pinch time, radius
            float4 _Width0,_Width1,_Width2;
            float widthAt(int i){
                int slot=clamp(i,0,11)&3;
                float value=i<8?_Width1[slot]:_Width2[slot];
                return i<4?_Width0[slot]:value;
            }
            float3 pointAt(float u){
                float3 p=lerp(_Lip.xyz,_Target.xyz,u);
                p.y+=4.905*_Target.w*_Target.w*u*(1-u);
                return p;
            }
            float _Body,_Cream,_CustomDrink;
            float4 _StudioGlow;
            OpticVertex flowing(VertexIn v) {
                OpticVertex o=opticVert(v);
                // One mesh contains the live jet, a thinning bridge and two rounded beads.
                float marker=v.vertex.x;
                float progress=saturate(_Finish.x/max(.001,_Finish.z));
                float elapsed=_Finish.x;
                float draw=_Finish.y;
                if(marker>1.5){
                    if(elapsed<0||_Finish.w<.00001){o.pos=float4(0,0,0,1);return o;}
                    float t=saturate(elapsed/max(.001,_Target.w));
                    float3 head=pointAt(t);
                    float3 root=_ThreadRoot.xyz-float3(0,_Finish.w*(.32+.65*progress),0);
                    if(marker<2.5){
                        float age=elapsed/max(.001,min(_Target.w*.81,_Finish.z*.74));
                        if(age>=1||draw<.025||t>=1){o.pos=float4(0,0,0,1);return o;}
                        float f=v.vertex.y;
                        float split=.30+.17*frac(_Travel.w*11);
                        float retract=smoothstep(.67,1.,age);
                        // Snap near the narrowest neck, then recoil toward both ends.
                        if(retract>0)f=lerp(f,step(split,f),retract);
                        float3 d=normalize(head-root+float3(0,-.00001,0));
                        float3 across=normalize(cross(d,float3(.0001,0,1)));
                        float3 n=across*v.normal.x+cross(d,across)*v.normal.z;
                        float waist=1-exp(-Sq((f-split)*4.));
                        float radius=_Finish.w*draw*(.24+.41*waist)/(1+2.2*age);
                        radius*=smoothstep(.0,.23,waist+1.-smoothstep(.4,.69,age))*(1-retract);
                        if(abs(v.vertex.y-split)<.065&&age>.67)radius=0;
                        o.world=lerp(root,head,f)+n*radius;
                        o.normal=normalize(n+.25*d*(1-2*f)*waist);
                    }else{
                        if(marker>3.5){o.pos=float4(0,0,0,1);return o;}
                        float u=saturate((elapsed-_Finish.z)/max(.001,_Target.w));
                        if(u>=1){o.pos=float4(0,0,0,1);return o;}
                        float3 center=pointAt(u)+(root-_Lip.xyz)*(1-u);
                        float size=_Finish.w*(.13+.87*smoothstep(.1,.92,progress));
                        float hanging=smoothstep(.35,1.,progress)*(1-smoothstep(0,.34,u));
                        float elongate=1+.46*hanging+.12*draw*sin(16*u)*exp(-3*u);
                        float2 polar=v.normal.xz*rsqrt(elongate)*(1-.41*hanging*v.normal.y);
                        o.world=center+size*float3(polar.x,v.normal.y*elongate,polar.y);
                        float3 sn=v.normal;
                        sn.y=sn.y/elongate+.26*hanging*(1-sn.y*sn.y);
                        o.normal=normalize(sn);
                    }
                    o.pos=UnityWorldToClipPos(o.world);
                    return o;
                }
                if(_Travel.x>=_Travel.y||_Travel.y<.0001){o.pos=float4(0,0,0,1);return o;}
                float u=lerp(_Travel.x,max(_Travel.x,_Travel.y),v.vertex.y);
                float3 p=lerp(_Lip.xyz,_Target.xyz,u);
                float dt=_Target.w*u;
                p.y+=4.905*dt*_Target.w*(1-u);
                float fluidity=1-.65*_Body;
                float t=(_Travel.z-dt)*(23-9*_Body)+_Travel.w*1.798;
                float2 wiggle=float2(sin(t*1.83+.36*cos(t)),cos(t*2.73))+.35*float2(sin(4*t),sin(3*t));
                p.xz+=.0018*fluidity*wiggle*sin(3.14159*u)*smoothstep(0.,.02,dt-max(elapsed,0));
                float since=dt-max(0,elapsed);
                float index=clamp((since-_ThreadRoot.w)*40,0,11);
                int k=(int)floor(index);
                float stored=lerp(widthAt(k),widthAt(k+1),frac(index));
                float startRadius=lerp(_Lip.w,stored,saturate(since/max(.001,_ThreadRoot.w)));
                float r=.88*startRadius*rsqrt(max(.48,9.81*dt+.18));
                r*=1+.058*_Body+fluidity*(.084*sin(1.78*t)+.053*sin(t*3.82+2*v.normal.z)+.048*sin(t*.6));
                float tailLength=(u-_Travel.x)*_Target.w;
                if(elapsed>=0){
                    r*=lerp(.07,1.,smoothstep(0,.033,tailLength));
                    r*=1-smoothstep(.71,1.,_Travel.x);
                }
                r*=1-.15*draw*sin(3.14159*u);
                float3 axis=normalize(_Target.xyz-_Lip.xyz+float3(.000001,4.905*_Target.w*_Target.w*(1-2*u),0));
                float3 side=normalize(cross(axis,float3(0,0,1)));
                float3 N=side*v.normal.x+cross(axis,side)*v.normal.z;
                o.normal=normalize(N+fluidity*axis*(.06*sin(5*t)+.043*cos(3*t+N.x)));
                o.world=p+N*r;
                o.pos=UnityWorldToClipPos(o.world);
                return o;
            }
            float4 frag(OpticVertex i):SV_Target{
                UNITY_SETUP_INSTANCE_ID(i);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float3 V=normalize(UnityWorldSpaceViewDir(i.world));
                float3 N=normalize(i.normal);
                if(dot(V,N)<0) N=-N;
                float F=F_Dielectric_Exact(saturate(dot(V,N)),_IOR);
                float3 D=refract(-V,N,1/_IOR);
                float2 uv=projectUV(i.world);
                float3 bg=UNITY_SAMPLE_SCREENSPACE_TEXTURE(_VRBarSolids,safeUV(uv,projectUV(i.world+D*.016)-uv)).rgb;
                float3 side=environment(reflect(D,N),.095);
                float3 spec=reflected(i.world,V,N,_Roughness);
                float edge=1-saturate(dot(N,V));
                float3 tint=_BarTint.a>.5?pow(max(.001,_BarTint.rgb),.29):float3(1,.52,.15);
                float3 c=(bg*.99+.21*min(3.5,side)+.073)*tint;
                c+=tint*tint*.096*(1-edge);
                c=lerp(c,lerp(float3(1,.84,.62),_BarTint.rgb,_CustomDrink)*(.67+.33*saturate(dot(N,float3(.4,.83,-.36)))),saturate(_Cream));
                float vein=sin(422*i.world.y+_Potion.x*57+5*N.z);
                c+=_Radiance.rgb*_Potion.w*(.36+.29*vein*vein);
                float band=exp(-Sq((edge-.22)*8));
                c*=1-.34*band;
                c+=_StudioGlow.rgb;
                c=lerp(c,spec,saturate(.065+F*1.24+band*.068)*(1-.72*saturate(_Cream)));
                return float4(c/(1+c*.26),1);
            }
            ENDCG
        }
    }
}
