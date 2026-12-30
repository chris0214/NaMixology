Shader "NocturneVR/Crystal"
{
    Properties
    {
        _Tint ("Glass transmission at 1 cm", Color) = (.962,.986,.993,1)
        _IOR ("Glass IOR", Range(1,2)) = 1.51
        _Thickness ("Side thickness (mm)", Range(0.2,10)) = 3
        _Base ("Base thickness (mm)", Range(2,28)) = 14
        _RimHeight ("Glass rim height (mm, 0 for bottles)", Float) = 0
        _Roughness ("Roughness", Range(0, .65)) = .067
        _Reflection ("Probe reflection", Range(0,3)) = 1
        _Refraction ("Screen refraction", Range(0,3)) = 1
        _Cut ("Internal reflection", Range(0,2)) = .72
        _RearCut ("Far-side facets",Range(0,1.5)) = .68
        _Polish ("Polished bevels",Range(0,1)) = .98
        _Dispersion ("Dispersion",Range(0,.08)) = .009
        [NoScaleOffset] _Studio ("Optional studio HDR",Cube)=""{}
        _StudioMix ("Studio instead of local probes",Range(0,1))=0
        _BodyPower ("Cross-section exponent",Range(2,5))=2
        _Shoulder ("Shoulder (mm)",Float)=160
        _Highlight ("Highlight compression",Range(0,1))=1
        [HideInInspector] _ContactGrid ("Shared contact heights",2D)="black"{}
    }
    SubShader
    {
        Tags { "Queue"="Transparent+20" "RenderType"="Transparent" "DisableBatching"="True" "VRCFallback"="StandardFade" }
        // Only the far OUTER shell contributes grooves. Keep the contact surface smooth.
        Pass
        {
            Name "REAR_CRYSTAL"
            Tags { "LightMode"="Always" }
            Cull Front ZWrite Off ZTest LEqual Blend SrcAlpha OneMinusSrcAlpha
            CGPROGRAM
            #pragma target 5.0
            #pragma only_renderers d3d11
            #pragma vertex opticVert
            #pragma fragment exitFace
            #pragma multi_compile_instancing
            #include "CutGeometry.cginc"
            float4 exitFace(OpticVertex i):SV_Target {
                UNITY_SETUP_INSTANCE_ID(i);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float zone,ridge;
                float3 N=polishedNormal(i.local,normalize(i.normal),zone,ridge);
                clip(zone-.001);
                float3 V=normalize(UnityWorldSpaceViewDir(i.world));
                float3 inner=UnityObjectToWorldDir(float3(i.local.x,0,i.local.z));
                float3 ray=refract(-V,-inner,1/_IOR);
                float3 trans=refract(ray,-N,_IOR);
                float3 r=reflect(ray,N);
                float3 env=environment(r,.067+_Roughness);
                float3 transmission=environment(normalize(trans+.00001),.10+_Roughness);
                float3 c=.045+.38*min(env,1.6)+.23*min(transmission,1.85);
                c+=.125*ridge*float3(.94,.88,.75);
                return float4(c,saturate(_RearCut*(.48*zone+.18*ridge)));
            }
            ENDCG
        }
        // Each vessel needs its own far face in this grab, including the second one drawn.
        GrabPass { }
        Pass
        {
            Tags { "LightMode"="ForwardBase" }
            Cull Back ZWrite On ZTest LEqual
            CGPROGRAM
            #pragma target 5.0
            #pragma only_renderers d3d11
            #pragma vertex opticVert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma multi_compile_fwdbase nolightmap nodirlightmap nodynlightmap novertexlight
            #include "CutGeometry.cginc"
            #include "Lustre.cginc"
            UNITY_DECLARE_SCREENSPACE_TEXTURE(_GrabTexture);
            float4 _ContactPlane,_ContactInfo,_ContactTint;
            sampler2D _ContactGrid;
            float4 _Tint;
            float _Dispersion,_Highlight,_RimHeight;
            float4 _Wet,_Run,_Wash;
            float4 _Dew; // coverage, wet seconds, liquid level, glass temperature
            float3 dewSeed(float2 cell){
                float3 v=frac(cell.xyx*float3(.1031,.11369,.13787));
                v+=dot(v,v.yzx+19.19);
                return frac((v.xxy+v.yzz)*v.zyx);
            }
            // Periodic around the entire glass. Offsets are in mm on its surface.
            float4 dewField(float2 uv,float count,float amount,float size){
                float2 coord=uv*count;
                float aa=clamp(fwidth(uv.y)*count*.48+min(.04,fwidth(uv.x)*count*.2),.006,.16);
                float4 best=0;
                float2 base=floor(coord-.5);
                // Test the four surrounding centres. Neither the glass pattern nor
                // the cell boundaries can stretch the outline of a droplet.
                [unroll]for(int k=0;k<4;k++){
                    float2 tile=base+float2(k&1,k>>1);
                    float2 q=coord-tile;
                    tile.x-=floor(tile.x/count)*count;
                    float3 seed=dewSeed(tile+count);
                    q-=.206+.588*seed.xy;
                    float volume=saturate((amount-.045-.73*seed.z)*2.4);
                    float fill=frac(dot(seed,float3(12.1,45.3,18.6)));
                    float r=size*sqrt(volume)*(.29+.69*fill*fill+.08*seed.y);
                    float moving=smoothstep(.55,.89,seed.y*seed.x)*smoothstep(.32,.83,amount);
                    float fall=smoothstep(35+seed.z*277,94+seed.z*277,_Dew.y);
                    q.y+=moving*fall*.19;
                    q.y*=1-.26*moving;
                    q.x+=.018*sin(17*seed.z+q.y*7)*moving;
                    float cover=(1-smoothstep(r-aa,r+aa,length(q)))*saturate(r/aa);
                    if(cover>best.w)best=float4(q/max(.005,r),r,cover);
                }
                return best;
            }
            float3 screen(float2 uv) {return UNITY_SAMPLE_SCREENSPACE_TEXTURE(_GrabTexture,uv).rgb;}
            float4 frag(OpticVertex i):SV_Target {
                UNITY_SETUP_INSTANCE_ID(i);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float3 V=normalize(UnityWorldSpaceViewDir(i.world));
                float zone,ridge;
                float3 N=polishedNormal(i.local,normalize(i.normal),zone,ridge);
                float nv=saturate(dot(N,V));
                float f=F_Dielectric_Exact(nv,_IOR);
                float foot=1-smoothstep(_Base-2,_Base+3,i.local.y*1000);
                float thickness=lerp(_Thickness,_Base,foot)*.001;
                // Use the same tilted plane and wave grid as the drink. Evaluate at
                // the inner wall, not at the tips of the outer diamond cuts.
                float wet=0,contactLine=0,interior=0;
                float ni=max(1.,_ContactInfo.x);
                float3 coreAxis=UnityObjectToWorldDir(float3(i.local.x+.000001,0,i.local.z));
                if(_Lustre.w>0 && _ContactInfo.y>.001){
                    float2 inward=i.local.xz/max(.00001,length(i.local.xz));
                    float3 local=float3(inward.x*.0376,i.local.y,inward.y*.0376);
                    float2 tc=local.xz*12.5+.5;
                    float level=(_ContactPlane.w-dot(_ContactPlane.xz,local.xz))/max(.14,_ContactPlane.y);
                    float cap=wetRise(level-.014,.092-level,_ContactPlane.y);
                    float waves=_ContactInfo.z*tex2Dlod(_ContactGrid,float4(tc,0,0)).r*.001*saturate(_ContactPlane.y*1.9);
                    float gap=dot(local,_ContactPlane.xyz)-_ContactPlane.w-waves-cap;
                    float lineWidth=.00046+min(.00085,fwidth(i.local.y));
                    float sideMask=smoothstep(.012,.017,i.local.y)*(1-smoothstep(.09,.092,i.local.y))*_Lustre.w;
                    wet=(1-smoothstep(-lineWidth,lineWidth,gap))*sideMask;
                    contactLine=exp(-Sq(gap/(1.65*lineWidth)))*sideMask;
                    interior=smoothstep(.28,.88,-dot(N,coreAxis));
                    float match=F_Dielectric_Exact(max(.07,nv),max(1.,_IOR/ni));
                    f=lerp(f,match,wet*interior);
                }
                float3 D;
                float travel;
                ComputeSolidRefractionRay(V,N,_IOR,thickness,D,travel);
                float2 uv=projectUV(i.world);
                float2 ds=(projectUV(i.world+travel*D)-uv)*_Refraction;
                // The outside air/crystal face remains glossy. Suppress only the
                // redundant dry internal bend and soften the transition across the line.
                ds*=1-wet*(.22+.61*interior);
                ds*=1+contactLine*.21;
                float2 refuv=safeUV(uv,ds);
                float3 bg=screen(refuv);
                if(_Dispersion>0) {
                    bg.r=screen(safeUV(uv,ds*(1-_Dispersion))).r;
                    bg.b=screen(safeUV(uv,ds*(1+_Dispersion))).b;
                }
                float3 trans=EvaluateBeerLambertTransmittance(ComputeTransmissionSigmaA(_Tint.rgb,.01),travel*1.8);
                // Approximate the far wall as a cylinder around the smooth section,
                // preserving the normal difference from the crystal cut. At the foot
                // include the bottom bounce that is missing from the screen grab.
                float3 up=UnityObjectToWorldDir(float3(0,1,0));
                float2 offset=i.local.xz;
                float2 radial=offset/max(.0001,length(offset));
                float power=lerp(_BodyPower,2,smoothstep(_Shoulder-45,_Shoulder,i.local.y*1000));
                float2 grad=pow(max(abs(radial),.00001),power-1)*sign(radial);
                float3 axis=UnityObjectToWorldDir(float3(grad.x+.00001,0,grad.y));
                float3 hor=SafeNormalize(D-dot(D,up)*up);
                float3 back=normalize(lerp(axis,reflect(axis,hor),.97)+.28*(N-axis));
                float3 exitDir=refract(D,-back,_IOR/lerp(1.,ni,wet));
                float3 bounce=reflect(D,back);
                float tir=1-smoothstep(.01,.85,dot(exitDir,exitDir));
                float3 path=lerp(exitDir,bounce,tir);
                float3 rear=environment(path,.115+_Roughness);
                float3 band=environment(reflect(path,up),.12+_Roughness);
                float vh=abs(dot(N,up));
                float side=1-smoothstep(.32,.95,vh);
                float cut=saturate(2.6*min(length(N-axis),length(N+axis)));
                float3 structure=lerp(1.0.xxx,clamp(.46+rear*.84, .28, 3.6),saturate(_Cut*(.38+.62*cut))*side);
                float3 through=bg*structure;
                through+=_Cut*(.026+.073*cut+.045*(1-nv))*environment(reflect(D,N),_Roughness+.09);
                float y=i.local.y*1000/max(_Base,.1);
                float baseStrip=smoothstep(.06,.25,y)*(1-smoothstep(.37,.78,y));
                float3 internalBase=lerp(rear,band,.36+.4*baseStrip);
                float3 atBase=.46*bg+(.052+.19*baseStrip)*internalBase+.02*band;
                atBase+=.19*exp(-Sq((y-.77)*19))*environment(reflect(-V,N),.21);
                through=lerp(through,atBase,foot*side*saturate(_Cut*1.2));
                through*=trans;
                if(wet+contactLine>0){
                    // Index matching reduces inner facet contrast, not the outer engraving.
                    float coupled=wet*(.24+.51*interior);
                    through=lerp(through,bg*trans,coupled);
                    float3 filter=drinkThrough(_ContactTint.rgb,2.5*contactLine+.85*wet,46);
                    through*=filter;
                    through+=contactLine*.048*compressLight(environment(reflect(-V,N),.14),1.3)*filter;
                }
                float3 spec=reflected(i.world,V,N,_Roughness);
                float3 col=lerp(through,spec,f);
                col+=ridge*.041*min(1.8,environment(reflect(-V,N),.21)+.19);
                if(_RimHeight>0){
                    // Pick up the far wall on slender stems and grazing faces.
                    // Reuse the transmitted and reflected rays, including their
                    // per-eye directions. Keep the centre of the bowl clear.
                    float3 secondary=saturate(.57*rear+.43*band);
                    float stem=(1-smoothstep(.004,.007,length(offset)))*smoothstep(.003,.012,i.local.y);
                    float edge=1-smoothstep(.07,.39,nv);
                    float sideLight=max(edge,.62*stem)*side*(1-.77*zone)*(1-.7*wet);
                    col=lerp(col,.77*col+float3(.081,.106,.117)+.18*secondary,sideLight);

                    // A rolled lip has a narrow dark return below the bright bevel.
                    // Integrate in object space so each custom shape keeps its rim.
                    float depth=_RimHeight-i.local.y*1000;
                    float aa=clamp(.6*fwidth(depth),.26,2.4);
                    float width=clamp(.235*_Thickness,.41,.74);
                    float lip=(1-smoothstep(width-aa,width+aa,abs(depth+.12)))*saturate(1.7/aa);
                    float under=1-smoothstep(.28-aa,.65+aa,abs(depth-width-1));
                    float3 glint=float3(.32,.39,.42)+.47*min(spec,1.35)+.16*secondary;
                    float bevel=1-smoothstep(.55,.99,vh);
                    col*=1-.23*under*(1-lip);
                    col=lerp(col,glint,lip*(.24+.27*bevel));
                }
                if(_Wet.z+_Run.z>.001){
                    float climb=.092-i.local.y;
                    float run=length(offset-_Run.xy)-.0016*cos(climb*227+_Wet.w*8);
                    float stream=(1-smoothstep(.002,.011,run))*_Run.z*step(climb,.092*_Run.w);
                    float wet=(1-smoothstep(.002,.012,length(offset-_Wet.xy)))*_Wet.z;
                    float streak=saturate(stream+.58*wet)*side;
                    col=lerp(col,col*(.39+.49*_Wash.rgb)+.12*spec+.12*_Wash.rgb,streak);
                    col+=.16*streak*exp(-Sq((run-.005)*1050));
                }
                if(_Dew.x>.003 && i.local.y<.091 && i.local.y>.005){
                    float2 cylinder=float2(atan2(offset.y,offset.x)*.159154943+.5,i.local.y*3.94);
                    float height=i.local.y;
                    float contact=(1-smoothstep(_Dew.z-.008,_Dew.z+.022,height))*.64+.36;
                    float wetness=_Dew.x*contact*smoothstep(.006,.018,height)*(1-smoothstep(.076,.091,height));
                    float4 bead=dewField(cylinder,29,wetness,.158);
                    float4 tiny=dewField(cylinder+float2(.193,.43),79,wetness,.165);
                    float4 mist=dewField(cylinder+float2(.38,.27),151,wetness,.144);
                    float4 cap=bead.w>.01?bead:(tiny.w>.01?tiny:mist);
                    float coverage=max(bead.w,max(tiny.w,.62*mist.w))*side;
                    float3 along=normalize(cross(axis,up)+float3(.00001,0,0));
                    float3 normal=normalize(N+.87*(cap.x*along+cap.y*up));
                    float2 bend=projectUV(i.world-(normal-N)*(.0015+.003*bead.w))-uv;
                    float3 throughDrop=screen(safeUV(uv,ds*.78+bend));
                    float3 env=min(2.2,environment(reflect(-V,normal),.095));
                    float outer=smoothstep(.42,1.,dot(cap.xy,cap.xy));
                    float3 drop=lerp(throughDrop,col,.42)*(.94-.31*outer)+env*(.115+.245*outer);
                    float2 light=cap.xy-float2(-.28,.47);
                    drop+=.36*exp(-dot(light,light)*13);
                    col=lerp(col,float3(.48,.535,.54),.128*wetness*side);
                    col=lerp(col,drop,coverage);
                }
                // Set this to zero for an HDR pipeline with its own tone mapper.
                float3 high=max(col-.57,0);
                col=lerp(col,min(col,.57)+.43*high/(high+.43),_Highlight);
                return float4(col,1);
            }
            ENDCG
        }
    }
    Fallback Off
}
