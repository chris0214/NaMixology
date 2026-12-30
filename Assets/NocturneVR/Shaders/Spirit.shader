Shader "NocturneVR/Spirit"
{
    Properties
    {
        [HideInInspector] _BarTint ("Spirit transmission",Vector)=(.91,.44,.08,1)
        [HideInInspector] _Profiled ("Independent vessel",Float)=0
        _Amount ("Pour (ml)",Float) = 100
        [HideInInspector] _Plane ("Local liquid plane",Vector)=(0,0,0,0)
        [HideInInspector] [NoScaleOffset] _SurfaceGrid ("Wave heights",2D)="black"{}
        [HideInInspector] _SurfaceOn ("Use heightfield",Float)=0
        [HideInInspector] _Ripples ("Impact centre strength time",Vector)=(0,0,0,0)
        [HideInInspector] _PourFront ("Pour position, strength and age",Vector)=(0,0,0,0)
        [HideInInspector] _IceA ("Ice A",Vector)=(0,0,0,0)
        [HideInInspector] _IceB ("Ice B",Vector)=(0,0,0,0)
        [HideInInspector] _IceC ("Ice C",Vector)=(0,0,0,0)
        _Whisky ("Transmission at reference depth",Color) = (.92,.575,.17,1)
        _Depth ("Reference depth (mm)",Range(4,160)) = 46
        _IOR ("Liquid IOR",Range(1.0,1.6)) = 1.358
        _Reflection ("Surface reflection",Range(0,3)) = 1
        _Refraction ("Screen refraction",Range(0,1.4)) = .40
        _Roughness ("Roughness",Range(0,.45)) = .054
        _Edge ("Meniscus (mm)",Range(0,2)) = .78
        _Lift ("Internal light", Range(0,1)) = .16
        _Wave ("Ripple (mm)", Range(0,2)) = 0
        [NoScaleOffset] _Studio ("Optional studio HDR",Cube)=""{}
        _StudioMix ("Studio instead of local probes",Range(0,1))=0
        [NoScaleOffset] _Cavity ("Inner profile and fill lookup",2D)="black"{}
        _Measures ("Capacity (ml), height and floor (m), diameter (m)",Vector)=(343.82,.092,.014,.08)
    }
    SubShader
    {
        Tags { "Queue"="Transparent+10" "RenderType"="Transparent" "DisableBatching"="True" "VRCFallback"="StandardFade" }
        GrabPass { "_VRBarBehindSpirit" }
        Pass
        {
            Tags { "LightMode"="ForwardBase" }
            ZWrite On Cull Back
            CGPROGRAM
            #pragma target 5.0
            #pragma only_renderers d3d11
            #pragma vertex opticVert
            #pragma fragment liquid
            #pragma multi_compile_instancing
            #pragma multi_compile_fwdbase nolightmap nodirlightmap nodynlightmap novertexlight
            #include "Optics.cginc"
            #include "Lustre.cginc"
            UNITY_DECLARE_SCREENSPACE_TEXTURE(_VRBarBehindSpirit);
            sampler2D _Cavity,_SurfaceGrid;
            float _SurfaceOn;
            float4 _Measures,_Whisky,_Plane,_Ripples,_IceA,_IceB,_IceC;
            float4 _PourFront;
            float4 _Conflux,_JoinTint;
            float _JoinTime,_Profiled;
            float4 _Strata;
            #include "Layering.cginc"
            #include "BasinOptics.cginc"
            float4 _BarTint;
            // Compact support, so the disturbance never adds a sheet beyond the rim.
            float waveHeight(float2 xz) {
                float displacement=_Eddy.z>0?vortex(xz):0;
                if(_SurfaceOn>.5){
                    float h=tex2Dlod(_SurfaceGrid,float4(xz*12.5+.5,0,0)).r;
                    displacement=(.001*h+displacement)*saturate(_Plane.y*1.9);
                }else{
                    float r=length(xz-_Ripples.xy);
                    float t=_Ripples.w;
                    displacement+=_Ripples.z*(.0017*sin(467*r-31*t)*exp(-37*r)
                           -.0038*exp(-r*r*22500)+.00052*sin(xz.x*210+xz.y*132-15*t));
                }
                return displacement;
            }
            float iceLength(float3 w,float3 dir,float len,float4 ice) {
                float3 v=ice.xyz-w;
                float t=dot(v,dir);
                float dt=sqrt(max(0,ice.w*ice.w-dot(v,v)+t*t));
                return max(0,min(len,t+dt)-max(0,t-dt));
            }
            float _Depth,_Amount,_Edge,_Lift,_Wave,_CreamFraction;
            float3 lookup(float u) {
                return tex2Dlod(_Cavity,float4((saturate(u)*511+.5)/512,.5,0,0)).rgb;
            }
            // Distance to the fitted inner wall. Profile data comes from the actual FBX.
            float wall(float3 p) {
                float2 re=lookup(p.y/_Measures.y).rg;
                float2 xz=abs(p.xz)/max(re.x,.00001);
                float q=pow(pow(xz.x,re.y)+pow(xz.y,re.y),1/re.y);
                return (1-q)*re.x;
            }
            float lengthInWhisky(float3 start,float3 dir,float3 up,float height) {
                float t=length(float2(_Measures.w*1.45,_Measures.y));
                float speed=dot(dir,up);
                if(speed>1e-5)t=min(t,max(0,height-dot(start,up))/speed);
                if(dir.y<-.00001)t=min(t,max(0,start.y-_Measures.z)/(-dir.y));
                if(dir.y>.00001)t=min(t,max(0,_Measures.y-start.y)/dir.y);
                float a=0,b=t;
                // Approximate the exit of a ray through one connected interval.
                [unroll] for(int k=0;k<7;k++) {
                    float mid=(a+b)*.5;
                    if(wall(start+dir*mid)>0)a=mid;else b=mid;
                }
                return a;
            }
            // The convex hull supplies the ray origin. Solve the raised edge in local
            // metres so its silhouette, depth test, surface normal and refraction agree.
            float profileGap(float3 p){
                return lookup(p.y/_Measures.y).r-length(p.xz);
            }
            float4 liquid(OpticVertex i, out float depth:SV_Depth):SV_Target {
                UNITY_SETUP_INSTANCE_ID(i);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                clip(_Amount-.0001);
                float3 V=normalize(UnityWorldSpaceViewDir(i.world));
                float3 dir=normalize(mul((float3x3)unity_WorldToObject,-V));
                float3 up=normalize(mul(float3(0,1,0),(float3x3)unity_ObjectToWorld));
                float h=lookup(_Amount/_Measures.x).b*up.y;
                if(dot(_Plane.xyz,_Plane.xyz)>.5){up=_Plane.xyz;h=_Plane.w;}
                float3 p=i.local;
                float dy=dot(up,dir);
                float delta=dot(p,up)-h;
                if(_Ripples.z>0||_SurfaceOn>.5)delta-=waveHeight(p.xz);
                bool lustre=_Lustre.x>0;
                bool tumbler=lustre && _Profiled<.5 && _Measures.y<.12;
                float hLocal=(h-dot(p.xz,up.xz))/max(.14,up.y);
                float rise=tumbler?wetRise(hLocal-_Measures.z,_Measures.y-hLocal,up.y):0;
                float vesselR=.0375;
                if(rise>0)delta-=loft(profileGap(p),rise,vesselR);
                bool top=delta>.000001;
                float edge=0;
                float rippleLight=0;
                float3 N=normalize(i.normal);
                if(top) {
                    clip(-dy-.00001);
                    float hit=-delta/dy;
                    if(_Ripples.z>0||_SurfaceOn>.5) {
                        [unroll] for(int it=0;it<3;it++){
                            float3 q=p+dir*hit;
                            hit=max(0,(h+waveHeight(q.xz)-dot(p,up))/dy);
                        }
                    }
                    float slope=0;
                    if(rise>0){
                        float3 baseHit=p+dir*hit;
                        float level=(h-dot(baseHit.xz,up.xz))/max(.14,up.y);
                        rise=wetRise(level-_Measures.z,_Measures.y-level,up.y);
                        float invY=rcp(max(.025,-dy));
                        float a=max(0.,hit-(rise+.00028)*invY);
                        float b=hit+(.18*rise+.00032)*invY;
                        // A bounded root search prevents edge flicker when the camera
                        // grazes the surface. The middle requires only a small offset.
                        if(min(profileGap(baseHit),profileGap(p+dir*a))<.009){
                            [unroll]for(int it=0;it<7;it++){
                                float mid=.5*(a+b);
                                float3 q=p+dir*mid;
                                float d=dot(q,up)-h-loft(profileGap(q),rise,vesselR);
                                if(_Ripples.z>0||_SurfaceOn>.5)d-=waveHeight(q.xz);
                                if(d>0)a=mid;else b=mid;
                            }
                            hit=.5*(a+b);
                        }else hit=max(0.,hit-loft(profileGap(baseHit),rise,vesselR)*invY);
                        slope=faceSlope(profileGap(p+dir*hit),rise,vesselR);
                    }
                    p+=dir*hit;
                    float clearance=wall(p);
                    clip(min(clearance,min(p.y-_Measures.z,_Measures.y+.00001-p.y)));
                    edge=1-smoothstep(0,max(.00001,_Edge*.001),clearance);
                    float2 wave=p.xz*95+float2(1.8,-2.1)*_Time.y;
                    float2 tilt=_Wave*.037*cos(wave);
                    float3 side=normalize(UnityObjectToWorldDir(float3(p.x+.00001,0,p.z)));
                    float3 n=up;
                    if(_Ripples.z>0||_SurfaceOn>.5) {
                        const float2 dx=float2(.00035,0);
                        n.x-=(waveHeight(p.xz+dx)-waveHeight(p.xz-dx))/.0007;
                        n.z-=(waveHeight(p.xz+dx.yx)-waveHeight(p.xz-dx.yx))/.0007;
                    }
                    // Keep the height solver authoritative. Small travelling slopes
                    // and focused light make a thin wave readable from above.
                    if((_SurfaceOn>.5 || _Profiled>.5) && _PourFront.z>.001){
                        float2 radial=p.xz-_PourFront.xy;
                        float r=length(radial);
                        float age=_PourFront.w;
                        float energy=saturate(_PourFront.z*1.85)*saturate(up.y*1.8)
                           *smoothstep(.0015,.005,r)*(1-smoothstep(.012,.036,r))
                           *smoothstep(0,.008,age*.14-r)*smoothstep(.001,.006,clearance);
                        float phase=r*534-age*27+.37*sin(age*8.8-r*121);
                        float sn,cs;
                        sincos(phase,sn,cs);
                        n.xz-=radial*(cs*.095*energy/max(.001,r));
                        rippleLight=energy*(sn*.15+.045*(2*sn*sn-1));
                    }
                    if(_Conflux.z>.001 && _Conflux.w<.86){
                        // A shallow V-shaped meniscus is local to the two edges of
                        // the arriving sheet. The underlying simulation carries its wave.
                        float2 axis=_Conflux.xy,lateral=float2(-axis.y,axis.x);
                        float2 d=p.xz*1000-axis*34.9;
                        float x=dot(lateral,d),y=-dot(axis,d);
                        float reach=exp(-.006*dot(d,d)-6*_Conflux.w)*sqrt(_Conflux.z);
                        float r=length(float2(x*.84,y));
                        float v=sin(.85*r-_JoinTime*17.2+.44*sin(.88*x));
                        float2 slope=(.13*v-.25*exp(-Sq((y-2)*.33)))*axis;
                        slope+=lateral*(.13*cos(r*.79-_JoinTime*17.2)*sign(x)+.09*sin(.93*x));
                        n.xz+=slope*reach;
                    }
                    if(tumbler)edge=saturate(slope*1.34);
                    N=normalize(UnityObjectToWorldNormal(n)+float3(tilt.x,0,tilt.y)-side*(tumbler?slope:edge*.64));
                }
                float3 pos=mul(unity_ObjectToWorld,float4(p,1)).xyz;
                float4 clipP=UnityWorldToClipPos(pos);
                depth=clipP.z/clipP.w;
                float ndv=saturate(dot(N,V));
                // On a submerged wall the air/glass specular already belongs to Crystal.
                float f=F_Dielectric_Exact(ndv,top?_IOR:1.055);
                if(tumbler&&!top){
                    float ni=_IOR/1.51;
                    float glassCos=sqrt(saturate(1-(1-ndv*ndv)/(1.51*1.51)));
                    f=lerp(f,F_Dielectric_Exact(glassCos,ni),_Lustre.w);
                }
                float3 D=refract(-V,N,1/_IOR);
                // Keep a grazing ray inside the vessel on the steepest part of the lip.
                if(dot(D,D)<.001)D=-V;
                float3 inside=normalize(mul((float3x3)unity_WorldToObject,D));
                float l=lengthInWhisky(p,inside,up,h);
                float3 exitLocal=p+inside*l;
                // Shorten the absorption path where whisky is displaced by an ice block.
                float frozen=iceLength(pos,D,l,_IceA)+iceLength(pos,D,l,_IceB)+iceLength(pos,D,l,_IceC);
                float inIce=saturate(frozen*100);
                float3 tint=_BarTint.rgb;
                if(_Profiled>.5){
                    float depth=max(.006,h-_Measures.z);
                    float vertical=2*saturate((p.y+inside.y*l*.31-_Measures.z)/depth)-1;
                    tint=saturate(tint*exp(-clamp(_Strata.rgb,-3,3)*vertical*smoothstep(.54,.92,up.y)));
                }
                BasinRay path=(BasinRay)0;
                float3 iceLocal=mul(unity_WorldToObject,float4(_IceA.xyz,1)).xyz;
                if(_Profiled<.5 && _Measures.y<.12){
                    // The full 3D path has no six-layer contribution. Retain
                    // the analytic path for legacy scenes and fractional blends.
                    float3 sigma=0;
                    [branch] if(_Volume<1){
                        sigma=concentration(p,h)*.42+concentration(p+inside*l*.23,h)*.33+
                            concentration(p+inside*l*.61,h)*.25;
                    }
                    if(_Volume>.001){
                        path=integrateDye(p,inside,l,cupCell(iceLocal),_IceA.w*units,sigma);
                        sigma=path.sigma;
                    }
                    tint=exp(-sigma);
                }
                float3 tr=EvaluateBeerLambertTransmittance(ComputeTransmissionSigmaA(tint,_Depth*.001),max(.0001,l-frozen));
                float2 uv=projectUV(pos);
                float2 shift=projectUV(pos+D*l*.83)-uv;
                float3 lensDelta=mul((float3x3)unity_ObjectToWorld,path.offset);
                float2 bend=projectUV(pos+D*l+lensDelta)-projectUV(pos+D*l);
                if(lustre){
                    // Displacement follows both the chord in liquid and the remaining
                    // wall/base in glass. Limit leak-through at the screen boundary.
                    float3 sideN=normalize(float3(exitLocal.x+.00001,0,exitLocal.z));
                    float floorW=1-smoothstep(0,.003,exitLocal.y-_Measures.z);
                    float3 exitN=UnityObjectToWorldDir(normalize(lerp(sideN,float3(0,-1,0),floorW)));
                    float3 wallRay=refract(D,-exitN,_IOR/1.51);
                    float shellDist=lerp(.0025,_Measures.z,floorW)*smoothstep(.0,.009,l);
                    float3 samplePoint=pos+D*l+wallRay*shellDist;
                    shift=projectUV(samplePoint)-uv;
                    shift*=.93+1.02*smoothstep(.001,.057,l);
                    shift*=rsqrt(1+28*dot(shift,shift));
                    shift*=_Lustre.z;
                }
                float2 st=safeUV(uv,shift*_Refraction*lerp(1,.18,inIce)+bend*(1-.35*inIce));
                float3 bg=UNITY_SAMPLE_SCREENSPACE_TEXTURE(_VRBarBehindSpirit,st).rgb;
                float3 exitpoint=p+inside*l+path.offset;
                float3 outward=normalize(UnityObjectToWorldDir(float3(exitpoint.x+.00001,0,exitpoint.z)));
                float3 redirected=normalize(D+lensDelta/max(.012,l*.58));
                float3 bent=refract(redirected,-outward,_IOR);
                float3 outgoing=dot(bent,bent)<.1 ? reflect(D,outward):bent;
                float hitsFloor=1-smoothstep(0,.007,exitpoint.y-_Measures.z);
                float3 ray=environment(lerp(outgoing,reflect(D,float3(0,1,0)),hitsFloor),.245);
                float3 bounce=environment(normalize(float3(-D.x,.35,-D.z)),.48);
                float3 transmitted=lerp(bg,min(ray,2.8),.16+hitsFloor*.05)+_Lift*bounce;
                if(lustre){
                    // Back-light is transmitted through the liquid; avoid a constant
                    // white pedestal when the optical path shrinks to zero.
                    float weight=smoothstep(.001,.046,l);
                    float3 env=compressLight(ray,1.3);
                    if(tumbler){
                        // Follow the ray through the rear glass relief. Match CutGeometry's
                        // twelve facets and four rows, softened by the thickness of glass.
                        float2 radial=exitpoint.xz/max(.0001,length(exitpoint.xz));
                        float t=(exitpoint.y-.018)/.07305;
                        float2 cell=float2(atan2(radial.x,radial.y+.000001)*1.909859317,t*4);
                        float2 tri=2*frac(cell)-1;
                        float2 facet=(2*smoothstep(-.14,.14,tri)-1)*smoothstep(0,.14,1-abs(tri));
                        facet*=2*smoothstep(.85,1.15,abs(tri.x)+abs(tri.y))-1;
                        float3 slope=float3(.17*facet.x*radial.y,.20*facet.y,-.17*facet.x*radial.x);
                        float3 cut=normalize(outward-mul((float3x3)unity_ObjectToWorld,slope));
                        float3 glassRay=refract(redirected,-outward,_IOR/1.51);
                        float3 toRoom=refract(glassRay,-cut,1.51);
                        float3 focus=dot(toRoom,toRoom)<.001?reflect(glassRay,cut):toRoom;
                        float3 detail=compressLight(environment(focus,.119),1.3);
                        float zone=smoothstep(0,.09,t)*(1-smoothstep(.62,.79,t));
                        env=lerp(env,detail,.74*(1-hitsFloor)*zone*_Lustre.z/1.65);
                    }
                    float3 rear=lerp(bg,env,weight*(.34+.095*hitsFloor));
                    float3 secondary=min(bounce,1.9)*_Lift*(.2+.9*weight);
                    transmitted=rear+secondary;
                }
                float3 liquor=lerp(transmitted,bg+.018,inIce*.88)*tr;
                if(_Volume>.001){
                    float3 sigma=-log(max(tint,.0001));
                    float3 rich=exp(-sigma*(lustre?max(0.,(l-frozen)*26):max(.45,(l-frozen)*29)));
                    liquor*=lerp(1.0.xxx,rich,.32*_Volume);
                }
                if(top){
                    float amberGlow=(hitsFloor*.12+.035)*(1-.64*_Volume);
                    liquor+=tint*amberGlow*tr*(1-inIce)*(lustre?smoothstep(.001,.027,l)*.37:1);
                }
                if(_Profiled<.5 && _Measures.y<.12){
                    float wet=saturate((l-frozen)*90);
                    if(!lustre)liquor+=lerp(.33,.124-.081*saturate(_Clarity.y),_Volume)*pow(abs(tint),1.26)*wet;
                    else liquor+=.063*tr*tint*wet*(1-inIce);
                    if(_Volume>.001 && _Clarity.y>.001){
                        float3 toLamp=UnityWorldSpaceLightDir(pos);
                        float3 key=normalize(toLamp+float3(.24,.82,-.16));
                        float3 beam=.14*min(2.,max(0.,_LightColor0.rgb))+.43*min(1.65,environment(key,.33))+.155;
                        // Only smooth light transmitted through the drink.
                        liquor+=beam*tr*(.09*_Clarity.y*wet);
                        liquor/=1+.21*liquor*saturate(_Clarity.y)*wet;
                    }
                    liquor+=.024*(_Activity.y+_Activity.x)*(1-inIce);
                }
                if(_Milk>.001){
                    if(_Profiled>.5 || _Measures.y>.12)
                        liquor=lerp(liquor,lerp(float3(.91,.755,.51),tint,_CustomDrink)*(.8+.16*ndv),saturate(_Milk*l*264));
                    else if(_Volume>.001)
                        liquor=liquor*(1-path.coverage)+path.scatter;
                    else liquor=lerp(liquor,lerp(float3(.72,.52,.29),tint,_CustomDrink),saturate(_Milk*_CreamFraction*2));
                }
                if(top && _Conflux.z>.001 && _Conflux.w<.9){
                    // Beer attenuation in the very thin unresolved surface layer.
                    // The material below the surface is entirely the 3D mixture.
                    float2 axis=_Conflux.xy,lateral=float2(-axis.y,axis.x);
                    float2 d=p.xz*1000-axis*35.8;
                    float x=dot(lateral,d),y=-dot(axis,d);
                    float f=x+.69*sin(.55*y-5.7*_JoinTime);
                    float arc=y+.076*f*f-1.15*sin(.58*f+_JoinTime*5.1);
                    float sheet=exp(-.039*f*f-.028*arc*arc);
                    float curl=exp(-Sq((abs(f)-4.35+.65*cos(.82*y))*.64)-.058*Sq(arc-4));
                    float fade=exp(-6.8*_Conflux.w)*sqrt(_Conflux.z)*(1-inIce);
                    liquor*=pow(max(.009,_JoinTint.rgb),(.71*sheet+.38*curl)*fade);
                }
                liquor+=_StudioGlow.rgb*saturate((l-frozen)*80);
                float3 spec=reflected(pos,V,N,_Roughness);
                if(_Volume>.001)spec=spec/(1+.21*spec);
                if(top && (_SurfaceOn>.5 || _Profiled>.5)){
                    liquor*=1+rippleLight*(1-inIce);
                    // Compress the softbox at grazing angles while retaining narrow rim glints.
                    float peak=max(spec.x,max(spec.y,spec.z));
                    float shoulder=lerp(.94,.22,edge);
                    spec/=1+shoulder*max(0,peak-.36);
                    float throughWall=(1-smoothstep(.18,.49,ndv))*(1-edge);
                    spec*=lerp(1.0.xxx,sqrt(max(.01,tint)),.43*throughWall);
                }
                if(lustre){
                    if(tumbler&&top){
                        float3 r=reflect(-V,N);
                        float3 grazing=compressLight(environment(r,_Roughness+.016),1.85);
                        float rim=smoothstep(.012,.71,edge);
                        spec=lerp(spec,grazing,rim*.8);
                        // Resolve the two paths of the concave surface without an emissive ring.
                        liquor*=1-.28*rim*(1-ndv);
                        spec*=1-.38*(1-edge)*(1-ndv);
                        spec*=lerp(1.0.xxx,.37+.63*sqrt(tr),rim);
                        f=f*(.72+.08*rim)+rim*.079;
                    }
                    return float4(lerp(liquor,spec,saturate(f)),1);
                }
                return float4(lerp(liquor,spec,saturate(f*(top?.75:1.)+edge*.15)),1);
            }
            ENDCG
        }
        // The liquid shell follows the fitted inner wall. Only shade the part of
        // that wall the moving free surface has actually touched.
        Pass {
            Name "WET_GLASS"
            Tags { "LightMode"="Always" }
            Blend SrcAlpha OneMinusSrcAlpha
            Cull Off ZWrite Off ZTest LEqual
            CGPROGRAM
            #pragma target 5.0
            #pragma only_renderers d3d11
            #pragma multi_compile_instancing
            #pragma vertex wallVertex
            #pragma fragment rivulets
            #include "Optics.cginc"
            UNITY_DECLARE_SCREENSPACE_TEXTURE(_VRBarBehindSpirit);
            float4 _Plane,_BarTint,_Coat,_EdgeA,_EdgeB,_EdgeC,_EdgeD,_AgeA,_AgeB,_AgeC,_AgeD;
            OpticVertex wallVertex(VertexIn v){
                OpticVertex o=opticVert(v);
                if(_Coat.x<.001)o.pos=float4(0,0,0,1);
                return o;
            }
            float2 traceAt(int k){
                k=k&15;
                int id=k&3;
                float2 ab=k<4?float2(_EdgeA[id],_AgeA[id]):float2(_EdgeB[id],_AgeB[id]);
                float2 cd=k<12?float2(_EdgeC[id],_AgeC[id]):float2(_EdgeD[id],_AgeD[id]);
                return k<8?ab:cd;
            }
            float randomLeg(float p){return frac(52.982*frac(p*.06711056+.195));}
            float4 rivulets(OpticVertex i,float facing:VFACE):SV_Target{
                UNITY_SETUP_INSTANCE_ID(i);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float3 p=i.local;
                float h=dot(p,_Plane.xyz)-_Plane.w;
                clip(min(h-.0002,min(.091-p.y,p.y-.014)));
                float a=frac(atan2(p.z,p.x)/6.283185307+1);
                float pos=a*16;
                int k=(int)floor(pos);
                float2 history=lerp(traceAt(k),traceAt(k+1),frac(pos));
                float down=(history.x-p.y)*1000;
                float wave=.72*sin(a*43.982)+.24*sin(a*125.66+.38);
                down+=wave;
                clip(down+.3);
                float tack=_Coat.x,visc=_Coat.y,proof=_Coat.z;
                float fade=1-smoothstep(.95+1.7*tack+visc,3.7+3.6*tack+3.8*visc,history.y);
                float wet=fade*smoothstep(-.26,.37,down)*smoothstep(.0002,.00135,h);
                // Stagger nucleation, descent and width around the rim. Lengths in mm.
                // Slow drainage with a pinned shoulder. The advancing lobes belong to
                // the thin film, without detached round highlights painted on the glass.
                float u=a*19;
                float id=floor(u),seed=randomLeg(id*7+11),size=randomLeg(id*13+3);
                float drive=saturate(.16+.34*visc+.64*proof);
                float chance=smoothstep(.22,.54,randomLeg(id*3+17)+drive*.29);
                float age=max(0,history.y-.27-2.1*seed);
                float speed=(3.4+8.3*size*size)/(1+1.7*visc+.42*tack);
                float distance=age*speed*smoothstep(0,1.65,age);
                float y=down-distance;
                float x=(frac(u)-.22-.56*seed)*12.3+.28*sin(.33*down+11*seed)+.12*sin(.77*down+17*size);
                float flood=smoothstep(0,.85,age)*chance*(.51+.49*drive);
                float width=(.57+.62*size+.19*visc)*(.82+.18*tack);
                float taper=lerp(.42,1.,smoothstep(-8.,-.85,y));
                float q=x/width/max(.1,taper);
                float nose=exp(-max(y,0)*max(y,0)*1.34);
                float run=exp(-q*q*1.22)*nose*smoothstep(-24.,-6.,y);
                float shoulder=exp(-Sq((down-.31)*1.68))*(.32+.22*wave);
                float fill=flood*run*(.69+.31*taper);
                float3 v=normalize(UnityWorldSpaceViewDir(i.world));
                float3 n=normalize(i.normal)*sign(facing);
                float3 up=UnityObjectToWorldDir(float3(0,1,0));
                float3 tangent=normalize(cross(n,up)+float3(.00001,0,0));
                float3 tilt=(tangent*q*sign(facing)-up*max(0,y))*fill;
                float3 micro=normalize(n+1.8*tilt+up*.16*shoulder);
                float2 uv=projectUV(i.world);
                float2 offset=projectUV(i.world-.0062*(micro-n))-uv;
                float3 bg=UNITY_SAMPLE_SCREENSPACE_TEXTURE(_VRBarBehindSpirit,safeUV(uv,offset)).rgb;
                float3 tint=pow(max(.003,_BarTint.rgb),.09+.22*fill);
                float3 c=bg*tint*(.98-.16*fill);
                c+=min(1.25,environment(reflect(-v,micro),.095))*(.06+.19*fill+.06*shoulder);
                float lens=exp(-Sq((q-.44)*3.3))*fill;
                c+=.48*lens+.065*fill*saturate(-q);
                c*=1-.23*fill*saturate(-q*2);
                float coverage=wet*(.078+.112*visc+.23*shoulder+1.06*fill)*tack;
                return float4(c,saturate(coverage)*(facing>0?1:.54));
            }
            ENDCG
        }
    }
    Fallback Off
}
