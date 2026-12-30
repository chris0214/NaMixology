Shader "NocturneVR/Wall flow" {
    Properties {
        _IOR ("Film index",Float)=1.358
        _Reflection ("Softbox strength",Float)=.66
        _Roughness ("Smooth film",Float)=.092
        _StudioMix ("Studio",Range(0,1))=1
        [NoScaleOffset] _Studio ("Reflection",Cube)=""{}
    }
    SubShader {
        Tags {"Queue"="Transparent+2" "RenderType"="Transparent" "DisableBatching"="True" "VRCFallback"="Hidden"}
        GrabPass { "_VRBarSolids" }
        Pass {
            Tags {"LightMode"="ForwardBase"}
            ZWrite Off ZTest LEqual Cull Off Blend SrcAlpha OneMinusSrcAlpha
            CGPROGRAM
            #pragma target 5.0
            #pragma only_renderers d3d11
            #pragma vertex opticVert
            #pragma fragment film
            #pragma multi_compile_instancing
            #pragma multi_compile_fwdbase nolightmap nodirlightmap nodynlightmap novertexlight
            #include "Optics.cginc"
            #include "Lustre.cginc"
            UNITY_DECLARE_SCREENSPACE_TEXTURE(_VRBarSolids);
            // Coordinates are intrinsic to the receiver, so the sheet stays on the inner shell.
            float4 _RunTrail[72]; // 12 advected bearings per strip
            float4 _RunAxis[6],_RunBand[6],_RunTint[6],_RunFx[6],_Runs,_Pool;
            float4 film(OpticVertex i):SV_Target{
                UNITY_SETUP_INSTANCE_ID(i);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float3 p=i.local;
                float above=dot(p,_Pool.xyz)-_Pool.w;
                float r=length(p.xz);
                float2 polar=p.xz/max(.00001,r);
                float mm=p.y*1000;
                float aa=clamp(length(fwidth(p))*430,.32,1.15);
                float depth=0,coverage=0,body=0;
                float3 color=0;
                float glint=0,shadow=0,shine=0;
                [loop]for(int j=0;j<(int)_Runs.x;j++){
                    float4 a=_RunAxis[j];
                    float4 b=_RunBand[j];
                    float4 ink=_RunTint[j];
                    float4 fx=_RunFx[j];
                    float down=a.z*1000-mm;
                    float head=mm-b.y*1000;
                    float neck=b.x*1000-mm;
                    if(neck< -10 || head< -1.5)continue;
                    float samplePos=clamp(down/11.5,0.,10.999);
                    int seg=(int)samplePos;
                    int idx=j*12+seg;
                    float4 history=lerp(_RunTrail[idx],_RunTrail[idx+1],samplePos-seg);
                    float2 axis=dot(history.xy,history.xy)>.001?normalize(history.xy):a.xy;
                    float facing=dot(polar,axis);
                    if(facing<-.12)continue;
                    float m=fx.x,feed=fx.y,load=fx.z,seed=fx.w*6.28319;
                    float bend=clamp(history.w*max(down,0)/max(10.,r*1000),-.8,.8);
                    float x=(atan2(polar.y*axis.x-polar.x*axis.y,facing)-atan(bend))*r*1000;
                    float radius=max(1.,1000*history.z);
                    if(abs(x)>radius*2.5+3)continue;
                    float u=max(0.,down)/radius;
                    float traveling=down-b.w*1000;
                    float ph=.22*traveling+seed;
                    float sub=.47*ph+.34*sin(.16*traveling-seed);
                    float age=ink.w;
                    float trailing=saturate((1-feed)*max(0.,down-neck)*.12);
                    // A shallow fan feeds the central rivulet and an off-centre return.
                    float fan=(.48+1.07*(1-exp(-u*1.3)))*exp(-(.21+.043*m)*u);
                    float rise=saturate(age*(16-6*m));
                    float pressure=.87+.13*sqrt(load);
                    float contact=1-smoothstep(.0,.006,above-head*.001*_Pool.y);
                    float lobe=(1-contact)*exp(-Sq((head-1.7)/max(1.,.42*radius)));
                    float width=radius*(fan+.125+.087*m)*(.41+.59*rise)*pressure;
                    float recoil=trailing*(1-smoothstep(0.,17.+7.*m,neck));
                    float collar=exp(-Sq((neck-3.9)*.54));
                    width*=1-recoil*(.36+.33*m*collar)+.07*sin(.156*down+.85*sub);
                    width*=1-.27*trailing+.11*lobe+.046*sin(ph)+.027*sin(1.5*sub+.6);
                    float bias=sin(seed+.7)+.38*cos(seed*2);
                    float sideShift=smoothstep(.1,3.8,u)*(.18*radius*bias+.66*sin(.128*down+seed)+.26*sin(sub));
                    x-=sideShift;
                    float q=x/max(.65,width);
                    float margin=abs(q)-1-.031*sin(ph+1.3*q)-.046*sin(3.55*q+seed+.11*down);
                    float lip=sqrt(saturate(1-.87*q*q));
                    float pinch=q+.15*bias;
                    float roundTip=width*(1-sqrt(saturate(1-pinch*pinch)))+1.15*pinch*pinch;
                    float nose=head-(1-.97*contact)*(roundTip+.72*(1-cos(4.1*pinch+.66*seed))+.42+q*.53*bias);
                    float cap=neck+radius*(.23+.31*feed)*lip-abs(q)*1.35;
                    cap=lerp(cap,neck+.43*width-(.49*width+1.28)*q*q,trailing);
                    float edge=min(-margin*width,min(nose+.73,cap+.34));
                    // Once the supply stops the pinched end rounds up under tension.
                    float bulb=length(float2(x,(neck-.66)*.84));
                    if(trailing>.01)edge=max(edge,min(nose+.42,radius*.241*trailing-bulb));
                    // The outer edge slows against the dry wall. Let one side peel off
                    // into a narrower filament, ending in a rounded, thicker bead.
                    float flank=sin(seed)>.0?1.:-1.;
                    float fpos=width*(1.005+.168*sin(1.28*u+.64*seed))+.17*sin(ph);
                    float ahead=head-2.7-.162*max(down,0.)-1.37*sin(seed+.28*sub);
                    float bead=exp(-Sq(ahead/1.65));
                    float fingerWidth=radius*(.133+.035*sin(.22*down+seed)+.071*bead)*smoothstep(.12,.89,u)*(1-.7*trailing);
                    float finger=min(fingerWidth-length(float2(flank*x-fpos,min(ahead,0.))),neck-1.);
                    edge=max(edge,finger);
                    float softness=aa*1.15;
                    float alpha=smoothstep(-softness,softness,edge);
                    alpha*=lerp(1.,smoothstep(.02,1.82,neck+head),trailing);
                    float core=exp(-2.27*Sq(q-.09*sin(sub)));
                    float rim=exp(-Sq((edge-.67)*1.41));
                    float curl=q+.14*sin(.49*ph+.28)+.055*sin(1.31*ph+seed)+.068*bias;
                    float streak=exp(-Sq((curl+.62)*19.))*(.46+.45*sin(.52*ph-1.1));
                    float reverse=exp(-Sq((curl-.46)*13.))*(.53+.44*cos(.58*ph));
                    float crown=exp(-Sq((length(float2(q*1.18,(down/radius-.33)*1.05))-.71)*10.))*feed;
                    crown*=saturate(.17-.54*q+.27*cos(ph));
                    float beadGlint=exp(-Sq((nose-.59)*2.))*exp(-Sq((q+.28)*3.2));
                    float edgeLight=exp(-Sq((edge-.55)*3.4))*saturate(.13+.37*q+.23*sin(ph*.66));
                    glint=max(glint,alpha*(.44*streak+.29*reverse+.65*edgeLight+.19*crown+.29*beadGlint+.23*recoil*exp(-Sq((bulb-.81)*3.1))));
                    shine=max(shine,alpha*(.87*rim+.36*reverse+.64*core));
                    shadow=max(shadow,alpha*(exp(-Sq((curl+.41)*5.))*.45+.24*rim));
                    float fold=.11*sin(ph+.88*q)+.074*sin(1.53*ph+3.8*q)+.039*cos(8.3*q+.18*down+seed);
                    float thick=alpha*max(.054,.086+.53*core+.31*rim+fold+.28*exp(-Sq((nose-.83)*.8)));
                    thick*=(.35+.65*load)*(.79+.57*m);
                    color+=ink.rgb*thick;
                    body+=m*thick;
                    depth+=thick;
                    coverage=max(coverage,alpha);
                }
                float3 N=normalize(i.normal),V=normalize(UnityWorldSpaceViewDir(i.world));
                // Differentiate in world space so the slope is independent of camera distance.
                float3 dx=ddx(i.world),dy=ddy(i.world);
                float3 a1=cross(dy,N),a2=cross(N,dx);
                float det=dot(dx,a1);
                float3 grad=(ddx(depth)*a1+ddy(depth)*a2)*(.001*sign(det)/max(1e-11,abs(det)));
                clip(min(above+.00038,coverage-.006));
                float3 dye=color/max(.0001,depth);body=saturate(body/max(.0001,depth));
                grad=grad*rsqrt(1+2.35*dot(grad,grad));
                float3 micro=normalize(N-grad*.93);
                if(dot(micro,V)<0)micro=-micro;
                float fresnel=F_Dielectric_Exact(saturate(dot(micro,V)),_IOR);
                float2 uv=projectUV(i.world);
                if(_Lustre.x>0){
                    // Apparent thickness from the advected thickness profile. A metal
                    // liner sends light back through the film. Glass transmits once.
                    float metal=1-step(5.5,_Runs.w);
                    float mm=clamp(depth*(2.95+2.15*body),0,6.8);
                    float3 dir=refract(-V,micro,rcp(_IOR));
                    float pathMM=mm/clamp(abs(dot(dir,N)),.44,1.);
                    float3 tr=drinkThrough(dye,pathMM*lerp(1.52,2.12,metal)*_Lustre.x,46.);
                    float2 delta=projectUV(i.world+dir*(.001*pathMM))-uv;
                    float2 dist=delta*_Lustre.z;
                    float3 base=UNITY_SAMPLE_SCREENSPACE_TEXTURE(_VRBarSolids,safeUV(uv,dist)).rgb;
                    float3 sheen=compressLight(environment(reflect(-V,micro),_Roughness),2.25);
                    float3 refracted=environment(dir,.19);
                    float saturation=smoothstep(.025,2.4,mm);
                    float3 incident=lerp(base,compressLight(refracted,1.5),(.18-.098*metal)*saturation);
                    float3 returnRay=compressLight(environment(reflect(dir,N),.28),1.38);
                    float3 transmission=(incident+.21*metal*returnRay*tr*saturation)*tr;
                    float specWeight=saturate(fresnel*(.95+.28*shine)+.022*shine);
                    float3 outRGB=lerp(transmission,sheen*_Reflection*_Runs.z,specWeight);
                    outRGB*=1-.54*shadow;
                    outRGB+=glint*_Runs.z*(.145+.64*sqrt(tr))*saturate(.39+.6*saturation);
                    float opacity=coverage*(.28+.72*smoothstep(.01,1.4,mm));
                    return float4(compressLight(outRGB,1.75),opacity);
                }
                float2 offset=projectUV(i.world+grad*.011*min(1.,depth+.21))-uv;
                float3 bg=UNITY_SAMPLE_SCREENSPACE_TEXTURE(_VRBarSolids,safeUV(uv,offset)).rgb;
                float wet=saturate(depth);
                float3 attenuation=pow(max(.002,dye),.15+.69*wet+.11*body);
                float3 env=environment(reflect(-V,micro),.1);
                float3 reflectedLight=min(2.4,env)*_Reflection*_Runs.z;
                float3 through=(.86*bg+.146*min(1.6,environment(reflect(-V,N),.28))+.017)*attenuation;
                through+=.133*wet*attenuation*min(1.9,environment(refract(-V,micro,1/_IOR),.14));
                float rim=saturate(length(grad)*2.);
                float3 light=lerp(through,reflectedLight,saturate(.014+.61*fresnel+.046*rim));
                light=light*(1-shadow)+attenuation*(.069*wet+.032*shine+.014*rim);
                light+=glint*_Runs.z*(.37+.64*sqrt(attenuation));
                float opacity=coverage*(.34+.65*saturate(depth*1.61));
                return float4(light/(1+.14*light),opacity);
            }
            ENDCG
        }
    }
}
