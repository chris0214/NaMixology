Shader "NocturneVR/Spray" {
    Properties { [NoScaleOffset] _Studio("Softboxes",Cube)=""{} }
    SubShader {
        Tags {"Queue"="Transparent+14" "RenderType"="Transparent" "DisableBatching"="True"}
        Pass {
            Tags {"LightMode"="ForwardBase"}
            Cull Off ZWrite Off Blend SrcAlpha OneMinusSrcAlpha
            CGPROGRAM
            #pragma target 4.5
            #pragma vertex splash
            #pragma fragment wet
            #pragma multi_compile_instancing
            #include "UnityCG.cginc"
            struct V {float4 p:POSITION; float2 uv:TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct F {float4 clip:SV_POSITION; float3 n:TEXCOORD0;float3 w:TEXCOORD1;float2 fade:TEXCOORD2; UNITY_VERTEX_OUTPUT_STEREO};
            float4 _Centre,_Pulse,_Deflect,_Cup,_BarTint;
            samplerCUBE _Studio;
            float rng(float t){return frac(4375.72*sin(t*17.29+2.78));}
            F splash(V v){
                F o;
                UNITY_SETUP_INSTANCE_ID(v);UNITY_INITIALIZE_OUTPUT(F,o);UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                float t=_Pulse.x, power=saturate(_Pulse.y*1.12), air=saturate(_Pulse.z*2.1);
                float3 w=_Centre.xyz;
                float ice=saturate(_Deflect.z*270);
                float2 outward=normalize(_Deflect.xy+.00001);
                float opacity=1, bubble=0;
                if(v.uv.x<.5){
                    float x=v.p.y;
                    float2 n=v.p.xz;
                    float a=atan2(n.x,n.y+.00001);
                    float plume=.5+.5*sin(7*a-18*t+1.35*cos(4*a+t*28));
                    float petal=plume*plume*(.5+.5*sin(5*a+14*t));
                    float h=power*(.004+.010*petal+.0018*cos(t*50+3*a))*(1-.49*ice);
                    w.xz+=(n+.52*ice*outward)*(.004+.006*power*x+.0014*plume);
                    w.y+=h*x-.0017-.0026*ice*x;
                    o.n=normalize(float3(n.x,.13+.91*(1-x)+.29*sin(6*a),n.y));
                    opacity=saturate(1.5*power)*(.8-.24*x)*(1-.43*ice);
                }else{
                    float k=v.uv.x;
                    bubble=v.uv.y;
                    float phase=t*lerp(4.1+rng(k)*2.6,1.2+rng(k),bubble)+rng(k+62);
                    float age=frac(phase);
                    float seed=k+floor(phase)*156;
                    float a=rng(seed)*6.283185;
                    float2 side=float2(cos(a),sin(a));
                    float m=rng(seed+5), s=rng(seed+3);
                    float radius=(.00047+.00107*m*m)*sin(3.14159*age);
                    if(bubble<.5){
                        float reach=power*(.007+.029*s);
                        float vy=(.32+.53*m+.13*_Pulse.w)*power;
                        float dt=age*2*vy/9.81;
                        w.y+=vy*dt-4.905*dt*dt;
                        w.xz+=(side+ice*.76*outward)*(.003+reach*age);
                        radius*=.45+.64*power;
                        opacity=power*saturate(4*power-3*s);
                    }else{
                        float pool=max(.0002,_Centre.w-_Deflect.w-.015);
                        w.y=_Centre.w-min(.028,pool)*(.23+.76*s)*(1-age)-.0003;
                        w.xz+=side*(.003+.021*m*age)+.001*sin(t*22+age*5);
                        opacity=saturate(3*air-2*m)*.77*(1-ice);
                        radius*=.76;
                    }
                    float elongate=1+(1-bubble)*power*abs(1-2*age)*.75;
                    w+=radius*v.p.xyz*float3(1,elongate,1);
                    o.n=v.p.xyz;
                }
                o.w=w;o.clip=UnityWorldToClipPos(w);o.fade=float2(opacity,bubble);
                return o;
            }
            float4 wet(F i):SV_Target{
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float3 V=normalize(UnityWorldSpaceViewDir(i.w));
                float3 N=normalize(i.n);
                float rim=pow(1-saturate(abs(dot(V,N))),2.6);
                float3 refl=texCUBElod(_Studio,float4(reflect(-V,N),.41)).rgb;
                float3 c=sqrt(max(.001,_BarTint.rgb))*(.23+rim*.22);
                c+=min(1.8,refl)*(.29+rim)+.23*rim;
                float fade=1-smoothstep(.036,.039,length(i.w.xz-_Cup.xz));
                return float4(c,fade*i.fade.x*(.57+rim*.38)*lerp(1,.63,i.fade.y));
            }
            ENDCG
        }
    }
}
