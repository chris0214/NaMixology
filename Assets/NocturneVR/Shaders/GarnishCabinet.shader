Shader "NocturneVR/Garnish Cabinet" {
 Properties {
    [NoScaleOffset] _Studio ("Studio",Cube)=""{}
    [NoScaleOffset] _Type ("Name plates",2D)="white"{}
    [NoScaleOffset] _Shade ("Contact",2D)="black"{}
    _Style ("Finish",Float)=0
    _Page ("Drawer",Float)=0
    [HideInInspector] _EmptyPans ("Empty pans",Float)=0
    [HideInInspector] _InlayBlend ("Base beneath inlay",Float)=0
    [HideInInspector] _DepthWrite ("Write depth",Float)=1
 }
 SubShader {
    Tags {"RenderType"="Opaque" "DisableBatching"="True" "VRCFallback"="Standard"}
    Pass {
        Cull Off
        Blend One [_InlayBlend]
        ZWrite [_DepthWrite]
        CGPROGRAM
        #pragma target 4.5
        #pragma vertex vert
        #pragma fragment frag
        #pragma multi_compile_instancing
        #include "UnityCG.cginc"
        #include "BarFinish.cginc"
        struct I {float4 vertex:POSITION;float3 n:NORMAL;float2 uv:TEXCOORD0;UNITY_VERTEX_INPUT_INSTANCE_ID};
        struct O {float4 pos:SV_POSITION;float3 n:TEXCOORD0;float3 p:TEXCOORD1;float3 w:TEXCOORD2;float2 uv:TEXCOORD3;UNITY_VERTEX_OUTPUT_STEREO};
        O vert(I i){
            O o;UNITY_SETUP_INSTANCE_ID(i);UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
            o.pos=UnityObjectToClipPos(i.vertex);o.n=UnityObjectToWorldNormal(i.n);
            o.p=i.vertex.xyz*1000;o.w=mul(unity_ObjectToWorld,i.vertex).xyz;
            o.uv=i.uv;return o;
        }
        samplerCUBE _Studio;sampler2D _Type,_Shade;float _Page,_Style,_EmptyPans;
        float fillet(float x,float w){
            float aa=max(.0001,.64*fwidth(x));
            return 1-smoothstep(w-aa,w+aa,abs(x));
        }
        float walnutNoise(float2 p){
            float2 a=frac(p);
            float4 h=dot(floor(p),float2(1,79))+float4(0,1,79,80);
            h=frac(h*.1031);h*=h+33.3;h=frac(h*h*2);
            float2 t=smoothstep(0,1,a);
            float2 row=lerp(h.xz,h.yw,t.x);
            return lerp(row.x,row.y,t.y);
        }
        float3 walnut(float3 p,float3 light,float3 brass){
            // Grain follows the long rail and wraps over its inclined face.
            float2 q=float2(p.x*.014,(p.z+.41*p.y)*.34);
            float wave=walnutNoise(q*float2(.53,.087));
            q.y+=4.3*wave+1.7*walnutNoise(q*float2(.74,.19))+.54*sin(q.x*2+wave*8);
            float heart=walnutNoise(q*float2(.89,.83));
            float fibre=walnutNoise(q*float2(3.65,3.2));
            float t=q.y*1.68+heart*.64;
            float veins=.5-.5*cos(6.283185*t);
            float fade=1-smoothstep(.16,.56,fwidth(t));
            float grain=.42*heart+.44*wave+.12+fade*(.36*(fibre-.47)-.17*(veins*veins-.375));
            float3 wood=lerp(float3(.019,.004,.002),float3(.095,.028,.011),saturate(grain));
            float3 lacquer=wood*(.72+.49*light)+.018*light;
            lacquer*=.40+.60*smoothstep(10,22,p.y);
            float well=length(float2(p.x-101*clamp(round(p.x/101+.5)-.5,-3.5,3.5),p.z-12));
            lacquer*=lerp(.29,1,smoothstep(45,51,well));
            // The single wire follows the front and rear corner radii of the deck.
            float2 xy=abs(float2(p.x,p.z-16.5));
            float radius=p.z>16.5?29:11;
            float2 edge=xy-float2(490,62.5)+radius;
            float dist=length(max(edge,0))+min(max(edge.x,edge.y),0)-radius;
            float wire=fillet(dist+4.8,.39)*smoothstep(50.7,51,p.y);
            wire*=1-step(61,p.z)*(1-smoothstep(51,54,abs(p.x)));
            return lerp(lacquer,.76*brass,wire);
        }
        float engravedArrow(float2 p){
            // A tapered point with a short, lozenge-ended shaft, in millimetres.
            float tip=saturate((p.x-3)/13);
            float head=fillet(p.y,6.2*(1-tip))*smoothstep(2.7,4,p.x+abs(p.y)*.58)*(1-smoothstep(15.2,16.4,p.x));
            float notch=smoothstep(6.8,8,p.x+abs(p.y)*.96);
            float stem=fillet(p.y,.83)*(1-smoothstep(11.7,12.7,abs(p.x+1)));
            float tail=fillet(abs(p.x+12.5)*.65+abs(p.y),2.4);
            return saturate(max(max(head*notch,stem),tail));
        }
        float4 frag(O i):SV_Target{
            UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
            float3 p=i.p,N=normalize(i.n),V=normalize(UnityWorldSpaceViewDir(i.w));
            float3 R=reflect(-V,N);
            float3 light=barReflection(.18+.51*texCUBElod(_Studio,float4(R,2.48)).rgb+.25*texCUBElod(_Studio,float4(R,4.25)).rgb);
            float3 gold=barBrass(light)*.78+float3(.065,.042,.018);
            float3 ink=float3(.009,.016,.027)+.024*light;
            float3 c=gold;
            if(_Style<.5){
                c=walnut(p,light,gold);
            }else if(_Style<1.5){
                float bin=clamp(round(p.x/101+3.5),0,7);
                float2 q=p.xz-float2((bin-3.5)*101,12);
                float d=length(q);
                float ao=tex2D(_Shade,(float2(bin,_Page)+.5+q*.01)*.125).r;
                if(((uint)_EmptyPans & (1u << (uint)bin))!=0u)ao=0;
                float3 glaze=float3(.61,.54,.43)*(.73+.22*light);
                glaze*=1-.22*smoothstep(32,41,d)-.69*ao;
                glaze+=smoothstep(40,44,d)*light*light*.19;
                c=lerp(glaze,gold,saturate(fillet(d-40,.38)+smoothstep(44,45,d)));
                c*=1-.41*smoothstep(46,47,d);
            }else if(_Style<2.5){
                float tile=floor(i.uv.x);
                float2 u=float2(frac(i.uv.x),i.uv.y);
                float2 tex=float2((fmod(tile,8)+u.x)/8,1-((tile<8?_Page:7)+1-u.y)/8);
                float letters=tex2Dgrad(_Type,tex,ddx(i.uv)/8,ddy(i.uv)/8).r;
                float3 foil=lerp(float3(.72,.49,.23),float3(.95,.76,.47),step(.47,u.y));
                float coverage=saturate(1.32*letters);
                return float4(foil*(.83+.23*light)*coverage,coverage);
            }else if(_Style<3.5){
                c=light*barSteel*(.86+.62*barBrush(length(p.xz)));
                float a=atan2(p.x,-p.z+.00001);
                float d=length(p.xz);
                float ring=saturate(fillet(d-60,.72)+fillet(d-57,.3));
                c=lerp(c,gold,ring);
                if(p.y<1&&d<56)c=ink;
            }else if(_Style<5.5){
                float mask=engravedArrow(float2(p.x*(_Style==4?-1:1)+12,p.z-6.4)*1.1);
                return float4((float3(.65,.43,.18)+.34*gold)*mask,mask);
            }else if(_Style<6.5){
                float led=clamp(round(p.x/12)+3,0,6);
                float d=length(float2(p.x-(led-3)*12,p.z));
                float selected=1-step(.1,abs(_Page-led));
                float dotMask=fillet(d,1.35+selected*1.35);
                return float4(lerp(.84*gold,float3(1,.86,.54),selected)*dotMask,dotMask);
            }
            return float4(c/(.89+.35*c),1);
        }
        ENDCG
    }
 }
}
