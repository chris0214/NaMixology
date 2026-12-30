Shader "NocturneVR/On Ice" {
    Properties {
        _IOR ("Ice IOR",Range(1,1.6))=1.309
        _Roughness ("Frost",Range(.01,.42))=.086
        _Reflection ("Wet highlights",Range(0,2))=1
        _Cloud ("Air pockets",Range(0,1))=.47
        _StudioMix ("Studio",Range(0,1))=1
        [NoScaleOffset] _Studio ("Softboxes",Cube)=""{}
        [HideInInspector] _Cut ("Cut",Float)=0
        [HideInInspector] _Level ("Whisky level",Float)=0
    }
    SubShader {
        Tags { "Queue"="Transparent-3" "RenderType"="Transparent" "DisableBatching"="True" }
        GrabPass { "_VRBarSolids" }
        Pass {
            Tags { "LightMode"="ForwardBase" }
            ZWrite On Cull Back
            CGPROGRAM
            #pragma target 5.0
            #pragma only_renderers d3d11
            #pragma vertex opticVert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma multi_compile_fwdbase nolightmap nodirlightmap nodynlightmap novertexlight
            #include "Optics.cginc"
            #include "BasinOptics.cginc"
            float4 _BallCell,_WetPlane;
            float3 _CupRight,_CupUp,_CupFront;
            float4 _Bourbon,_Strike,_Film;
            UNITY_DECLARE_SCREENSPACE_TEXTURE(_VRBarSolids);
            float _Cloud,_Level,_Cut;
            float rand3(float3 p){
                p=frac(p*.1031);p+=dot(p,p.zyx+31.32);
                return frac((p.x+p.y)*p.z);
            }
            float frost(float3 p){
                float3 c=floor(p),t=frac(p);t=t*t*(3-2*t);
                float3 a=float3(1,0,0);
                return lerp(lerp(lerp(rand3(c),rand3(c+a),t.x),lerp(rand3(c+a.yxz),rand3(c+a+a.yxz),t.x),t.y),
                    lerp(lerp(rand3(c+a.zyx),rand3(c+a+a.zyx),t.x),lerp(rand3(c+a.yxz+a.zyx),rand3(c+1),t.x),t.y),t.z);
            }
            // Positions are local to a unit diameter ball. A ray passing a trapped
            // bubble sees a dark core and a pale rim, both filtered at pixel scale.
            float bubble(float3 p, float3 ray, float4 pocket) {
                float3 v=pocket.xyz-p;
                float3 offset=ray*dot(ray,v)-v;
                float d=length(offset);
                float aa=max(.001,fwidth(d));
                float r=pocket.w;
                float rim=smoothstep(.24*r,.84*r,d)*(.68+.31*offset.y/r);
                return (1-smoothstep(r-aa,r+aa,d))*(rim-.19)*saturate(r/aa);
            }
            float inclusions(float3 p,float3 chord) {
                float3 ray=chord/max(1e-6,length(chord));
                float air=bubble(p,ray,float4(-.086,.136,-.052,.009))
                         +bubble(p,ray,float4(-.107,.162,-.024,.005))
                         +bubble(p,ray,float4(-.049,.181,.066,.006))
                         +bubble(p,ray,float4(.123,-.044,-.106,.008))
                         +bubble(p,ray,float4(.159,-.062,-.078,.004));
                // Intersect a short internal fracture instead of painting the skin.
                float3 plane=float3(-.36,.32,1);
                float a=dot(chord,plane);
                float t=(.04-dot(p,plane))/(abs(a)<1e-5?1e-5:a);
                float3 hit=p+saturate(t)*chord;
                float grain=frost(hit*16);
                float gap=hit.y-.5*hit.x-.097+.056*(grain-.5)+.012*(frost(hit*58)-.5);
                float width=max(.003,fwidth(gap));
                float crack=(1-smoothstep(0,width*1.4,abs(gap)))*(.003/width);
                float fade=1-smoothstep(.065,.22,length(hit.xy-float2(-.10,.047)));
                return air+.51*crack*fade*smoothstep(.23,.68,grain)*smoothstep(.0,.18,abs(a))*step(0,t)*step(t,1);
            }
            float4 frag(OpticVertex i):SV_Target{
                UNITY_SETUP_INSTANCE_ID(i);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float3 V=normalize(UnityWorldSpaceViewDir(i.world));
                float3 p=i.local;
                float noise=frost(p*6);
                float3 N=normalize(i.normal+.033*(noise-.5)+.026*sin(p*17));
                bool moving=dot(_WetPlane.xyz,_WetPlane.xyz)>.5;
                float depth=moving?_WetPlane.w-dot(_WetPlane.xyz,i.world):_Level-i.world.y;
                float wet=smoothstep(-.001,.001,depth);
                float2 runoff=i.world.xz-_Strike.xz;
                float a=atan2(runoff.x,runoff.y+.000001), r=length(runoff);
                float sheet=saturate(_Strike.w*1.45)*smoothstep(-.002,.002,-depth);
                float ribbon=.5+.5*sin(6*a+.38*sin(13*a)+_Film.w*3);
                float cover=sheet*(1-smoothstep(.004,.018+.021*ribbon,r));
                float wave=sin(r*867-_Film.w*54+2*ribbon);
                N=normalize(N+cover*(.09*wave+.12*ribbon)*float3(sin(a),0,cos(a)));
                // Use the same liquid plane for both interfaces. The surrounding
                // drink uses a representative index for the existing bar recipes.
                const float drinkIOR=1.35;
                float eta=_IOR/lerp(1.,drinkIOR,wet);
                float3 D=refract(-V,N,rcp(eta));
                if(dot(D,D)<.001)D=-V;
                float3 d=mul((float3x3)unity_WorldToObject,D);
                // Exit point of a true sphere of unit diameter before the model scale.
                float len=max(0,-2*dot(p,d)/max(1e-7,dot(d,d)));
                // Rounded cubes use the far slab of the box. Loose chips use a short
                // effective chord so adjacent shards do not act as one large lens.
                if(_Cut>.5){
                    float3 farT=(.5-sign(d)*p)/max(abs(d),1e-6);
                    len=_Cut<1.5?max(0,min(farT.x,min(farT.y,farT.z))):.21/max(length(d),1e-6);
                }
                float3 q=p+d*len;
                float3 back=_Cut<.5?UnityObjectToWorldNormal(normalize(q)):
                    _Cut<1.5?UnityObjectToWorldNormal(normalize(q-clamp(q,-.41,.41))):-N;
                float exitDepth=depth-(moving?dot(D,_WetPlane.xyz):D.y)*len;
                float exitWet=smoothstep(-.001,.001,exitDepth);
                float3 outDir=refract(D,-back,_IOR/lerp(1.,drinkIOR,exitWet));
                float internal=1-step(.1,dot(outDir,outDir));
                outDir=lerp(outDir,reflect(D,back),internal);
                float2 uv=projectUV(i.world);
                float2 shift=projectUV(i.world+D*len+outDir*.013)-uv;
                float3 bg=UNITY_SAMPLE_SCREENSPACE_TEXTURE(_VRBarSolids,safeUV(uv,shift*.88)).rgb;
                float3 env=environment(outDir,.18);
                // A ray leaving the underside of a wet sphere continues through the drink.
                float amber=saturate(exitDepth*116);
                float3 lightPath=lerp(bg,min(2,env),.29+.28*internal);
                float3 drink=_Bourbon.rgb;
                if(_Volume>.001){
                    float diameter=_BallCell.w>0?_BallCell.w:.058;
                    float3 chord=_BallCell.xyz+q*diameter;
                    float3 cupDir=mul((float3x3)unity_WorldToObject,outDir)*diameter;
                    float3 frontCell=_BallCell.xyz+p*diameter*1.052;
                    if(moving){
                        float3x3 basis=float3x3(_CupRight,_CupUp,_CupFront);
                        float3 offset=i.world-mul(unity_ObjectToWorld,float4(0,0,0,1)).xyz;
                        chord=_BallCell.xyz+mul(basis,offset+D*len);
                        frontCell=_BallCell.xyz+mul(basis,offset)*1.052;
                        cupDir=mul(basis,outDir);
                    }
                    float3 behind=chord+cupDir*.006;
                    if(_Clarity.x>.001 && _Calm<1){
                        float3 gradient=sampleGrid(_LensField,cupCell(behind)).xyz*(1-_Calm);
                        behind+=clamp(gradient*.082,-.0015,.0015)*_Clarity.x;
                    }
                    float3 beyond=atPoint(behind);
                    float3 front=atPoint(frontCell);
                    drink=lerp(drink,exp(-lerp(beyond,front,.46)),_Volume);
                    lightPath+=amber*sqrt(drink)*(.044*_Clarity.y);
                }
                float3 fill=lightPath*lerp(float3(.82,.96,1.07),(.53+.55*sqrt(drink)),amber);
                float3 spec=reflected(i.world,V,N,_Roughness);
                float edge=F_Dielectric_Exact(saturate(dot(N,V)),eta);
                float3 col=fill*.91+.019;
                if(_Cut>.5)col+=float3(.46,.72,.87)*noise*(_Cut>1.5?.73:.24);
                col+=_Cloud*float3(.65,.87,1)*(inclusions(p,q-p)+.143*length(q-p));
                col=lerp(col,col*(.52+.48*sqrt(drink))+.016,.48*wet);
                col=lerp(col,spec,saturate(edge+.03*(1-wet)));
                col=lerp(col,col*sqrt(max(.001,_Film.rgb))+.055*(wave+1),.83*cover);
                return float4(col/(1+col*.29),1);
            }
            ENDCG
        }
    }
}
