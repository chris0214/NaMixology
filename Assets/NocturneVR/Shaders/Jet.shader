Shader "NocturneVR/Whisky Jet" {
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
            #pragma vertex bowlVertex
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma multi_compile_fwdbase nolightmap nodirlightmap nodynlightmap novertexlight
            #include "Optics.cginc"
            #include "Lustre.cginc"
            UNITY_DECLARE_SCREENSPACE_TEXTURE(_VRBarSolids);
            float4 _Bowl; // fluid radius, depth, wall taper and remaining headroom in metres
            OpticVertex bowlVertex(VertexIn v){
                OpticVertex o=opticVert(v);
                if(_Bowl.x>.001 && abs(v.vertex.y)<.0001 && v.normal.y>.99){
                    float r=_Bowl.x;
                    float edgeDist=r*max(0,1-2*length(v.vertex.xz));
                    float lift=wetRise(_Bowl.y,_Bowl.w,1);
                    float height=loft(edgeDist,lift,r);
                    float2 outward=v.vertex.xz/max(length(v.vertex.xz),.0001);
                    float3 normal=UnityObjectToWorldDir(float3(0,1,0));
                    float3 axis=UnityObjectToWorldDir(float3(outward.x+.000001,0,outward.y));
                    float slope=faceSlope(edgeDist,lift,r)*saturate(length(v.vertex.xz)*16);
                    o.normal=normalize(normal-axis*(slope/(1+_Bowl.z*slope)));
                    o.world+=normal*height+axis*(_Bowl.z*max(height,0.));
                    o.pos=UnityWorldToClipPos(o.world);
                }
                return o;
            }
            float4 _BarTint,_Potion,_Radiance,_Conflux;
            float _JoinTime;
            float4 _JoinTint;
            float4 frag(OpticVertex i):SV_Target{
                UNITY_SETUP_INSTANCE_ID(i);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float3 V=normalize(UnityWorldSpaceViewDir(i.world));
                float3 N=normalize(i.normal);
                if(dot(V,N)<0) N=-N;
                if(_Conflux.z>.001 && _Conflux.w<.85 && abs(i.normal.y)>.55){
                    // Damped waves produced by the incoming wall sheet at the perimeter.
                    float2 off=2*i.local.xz-_Conflux.xy*.94;
                    float dist=length(off);
                    float phase=dist*19-_JoinTime*27+3*_Conflux.w;
                    float slope=.205*sqrt(_Conflux.z)*exp(-4.8*_Conflux.w-1.62*dist)*(sin(phase)+.43*cos(1.6*phase+off.y*3));
                    float2 tangent=float2(-_Conflux.y,_Conflux.x);
                    float bank=dot(tangent,off);
                    float along=-dot(_Conflux.xy,off);
                    float ridge=abs(bank)-.108-.31*along-.019*cos(26*along+_JoinTime*7.1);
                    float transverse=.33*exp(-Sq(ridge*15)-2.51*dist-5*_Conflux.w)*sign(bank);
                    N=normalize(N+UnityObjectToWorldDir(float3(tangent.x,0,tangent.y))*transverse*sqrt(_Conflux.z));
                    float3 tilt=UnityObjectToWorldDir(float3(off.x,.00001,off.y));
                    N=normalize(N+tilt*slope);
                }
                float F=F_Dielectric_Exact(saturate(dot(V,N)),_IOR);
                float3 D=refract(-V,N,1/_IOR);
                float2 uv=projectUV(i.world);
                float opticalPath=.052;
                float blocked=0;
                if(_Bowl.x>.001){
                    // Intersect the refracted ray with the actual tapered bore or floor.
                    float3 localDir=normalize(mul((float3x3)unity_WorldToObject,D)*float3(_Bowl.x*2,.001,_Bowl.x*2));
                    float r=_Bowl.x;
                    float2 localPoint=2*i.local.xz*r;
                    float lo=0,hi=min(.152,_Bowl.y/max(.02,-localDir.y));
                    [unroll] for(int stepId=0;stepId<7;stepId++){
                        float t=(lo+hi)*.5;
                        float limit=r+_Bowl.z*localDir.y*t;
                        if(length(localPoint+t*localDir.xz)<limit)lo=t;else hi=t;
                    }
                    opticalPath=.5*(lo+hi);
                    // A solid rim can hide the transmitted sample in the screen grab.
                    // Project the hit back to the aperture. Replace obstructed samples
                    // with filtered light returned by the metal lining.
                    float3 eye=normalize(mul((float3x3)unity_WorldToObject,V)*float3(r*2,.001,r*2));
                    float3 hit=float3(localPoint.x,0,localPoint.y)+localDir*opticalPath;
                    float2 aperture=hit.xz+eye.xz*max(0.,_Bowl.w-hit.y)/max(.01,eye.y);
                    float clear=r+_Bowl.z*_Bowl.w-length(aperture);
                    blocked=(1-smoothstep(.0008,.0055,clear))*saturate(_Lustre.z);
                }
                float2 shift=projectUV(i.world+D*opticalPath)-uv;
                if(_Bowl.x>.001)shift*=_Lustre.z;
                float3 bg=UNITY_SAMPLE_SCREENSPACE_TEXTURE(_VRBarSolids,safeUV(uv,shift)).rgb;
                float3 side=environment(reflect(D,N),.095);
                float3 spec=reflected(i.world,V,N,_Roughness);
                float edge=1-saturate(dot(N,V));
                float3 tint=_BarTint.a>.5?pow(max(.001,_BarTint.rgb),.49):float3(1,.52,.15);
                float3 c=(bg*.87+.32*min(3.5,side)+.075)*tint;
                c+=tint*tint*.096*(1-edge);
                if(_Bowl.x>.001){
                    float3 tr=drinkThrough(_BarTint.rgb,opticalPath*1000*1.46,46.);
                    float3 metalColor=lerp(float3(1.,.94,.86),float3(1.,.58,.24),smoothstep(.12,.21,_Bowl.z));
                    float3 diffuse=compressLight(environment(reflect(D,N),.41),1.20)*metalColor;
                    float3 filtered=lerp(compressLight(bg,1.24),diffuse,blocked);
                    float3 baseLight=lerp(filtered,compressLight(side,1.38),.37);
                    c=(baseLight+.059*min(1.8,environment(D,.23)))*tr;
                    c+=tr*.078*smoothstep(0,.022,opticalPath);
                    tint=tr;
                }
                if(_Conflux.z>.001 && _Conflux.w<.9){
                    float2 q=i.local.xz*2-_Conflux.xy*.91;
                    float d=length(q);
                    float energy=sqrt(_Conflux.z)*exp(-4.7*_Conflux.w);
                    float bank=dot(float2(-_Conflux.y,_Conflux.x),q);
                    float arc=-dot(_Conflux.xy,q);
                    float swirl=sin(d*17-_JoinTime*12+.34*sin(bank*23));
                    float strand=exp(-Sq((abs(bank)-.125-.09*swirl-.14*arc)*17));
                    float spill=saturate(.54+.20*swirl+.23*cos(q.x*13+q.y*9+_JoinTime*6)+.31*strand);
                    float3 plume=pow(max(.001,_JoinTint.rgb),.49);
                    c*=lerp(1.0.xxx,plume/max(.08,tint),saturate(energy*exp(-d*3)*spill));
                    c+=.063*energy*plume*spill*exp(-d*1.9);
                    c*=1-energy*exp(-d*2.95)*(.36+.36*swirl);
                    c+=.137*energy*strand*exp(-d*2.2)*sqrt(plume);
                }
                if(_JoinTime>0 && _Bowl.x<=.001){
                    float rr=length(2*i.local.xz);
                    float meniscus=smoothstep(.92,1,rr);
                    float inner=exp(-Sq((rr-.955)*42));
                    c*=.85+.19*rr-.3*meniscus;
                    c+=.105*inner*sqrt(tint);
                    spec=spec/(1+.27*max(0,spec-.85));
                }
                float vein=sin(422*i.world.y+_Potion.x*57+5*N.z);
                c+=_Radiance.rgb*_Potion.w*(.36+.29*vein*vein);
                if(_Bowl.x>.001){
                    float3 shine=compressLight(spec,1.4);
                    float edgeMM=1000*_Bowl.x*(1-length(i.local.xz)*2);
                    float rim=exp(-max(0.,edgeMM)/1.82)*saturate(_Lustre.y);
                    c*=1-.245*rim;
                    shine*=lerp(1.0.xxx,.24+.66*sqrt(tint),rim*.91);
                    c=lerp(c,shine,saturate(.79*F+rim*.069+.014));
                    return float4(compressLight(c,1.35),1);
                }
                float band=exp(-Sq((edge-.22)*8));
                c*=1-.34*band;
                c=lerp(c,spec,saturate(.10+F*1.4+band*.09));
                return float4(c/(1+c*.26),1);
            }
            ENDCG
        }
    }
}
