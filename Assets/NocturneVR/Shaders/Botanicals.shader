Shader "NocturneVR/Botanicals" {
 Properties {
    [NoScaleOffset] _Studio ("Studio",Cube)=""{}
    [NoScaleOffset] _Face ("Pulp",2D)="white"{}
    [NoScaleOffset] _Peel ("Peel",2D)="white"{}
    [NoScaleOffset][Normal] _Relief ("Surface detail",2D)="bump"{}
    [NoScaleOffset][Normal] _Oil ("Zest detail",2D)="bump"{}
    _Index ("Botanical",Float)=0
 }
 SubShader {
    Tags { "Queue"="Geometry+10" "RenderType"="Opaque" "DisableBatching"="True" "VRCFallback"="Standard" }
    Pass {
        Cull Off
        CGPROGRAM
        #pragma target 4.5
        #pragma vertex vert
        #pragma fragment frag
        #pragma multi_compile_instancing
        #include "UnityCG.cginc"
        #include "BarFinish.cginc"
        struct InV {
            float4 vertex:POSITION;
            float3 normal:NORMAL;
            float4 tangent:TANGENT;
            float4 pigment:COLOR;
            float2 uv:TEXCOORD0;
            UNITY_VERTEX_INPUT_INSTANCE_ID
        };
        struct OutV {
            float4 vertex:SV_POSITION;
            float3 world:TEXCOORD0;
            float3 local:TEXCOORD1;
            float3 normal:TEXCOORD2;
            float4 tangent:TEXCOORD3;
            float2 uv:TEXCOORD4;
            float4 pigment:COLOR;
            UNITY_VERTEX_OUTPUT_STEREO
        };
        OutV vert(InV i){
            OutV o;
            UNITY_SETUP_INSTANCE_ID(i);
            UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
            o.vertex=UnityObjectToClipPos(i.vertex);
            o.world=mul(unity_ObjectToWorld,i.vertex).xyz;
            o.local=i.vertex.xyz*1000;
            o.normal=UnityObjectToWorldNormal(i.normal);
            o.tangent=float4(UnityObjectToWorldDir(i.tangent.xyz),i.tangent.w*unity_WorldTransformParams.w);
            o.uv=i.uv;o.pigment=i.pigment;
            return o;
        }
        samplerCUBE _Studio;
        sampler2D _Face,_Relief,_Peel,_Oil;
        float _Index;
        float grit(float3 p){
            p=frac(p*.1031); p+=dot(p,p.yzx+33.33);
            return frac((p.x+p.y)*p.z);
        }
        float seam(float x,float width){
            float aa=max(fwidth(x)*.6,.0004);
            return 1-smoothstep(width-aa,width+aa,abs(x));
        }
        float4 frag(OutV i,float facing:VFACE):SV_Target{
            UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
            float3 N=normalize(i.normal),V=normalize(UnityWorldSpaceViewDir(i.world));
            float3 L=normalize(float3(-.46,.79,-.38));
            float3 p=i.local;float2 u=i.uv;
            int tag=(int)floor(i.pigment.w*255+.5);
            float3 c=GammaToLinearSpace(i.pigment.rgb);
            float rough=.34,scatter=.12,metal=0;
            float mac=sin(.53*p.x+sin(p.z*1.7))*cos(p.y*.34+p.z*.086);
            float tiny=grit(floor(p*2.4));
            float speck=(tiny-.5)/(1+dot(fwidth(p),float3(1,1,1)));
            if(tag==1||tag==2||tag==16){
                float3 T=i.tangent.xyz;float3 B=cross(N,T)*i.tangent.w;
                float3 detail=tag==2?UnpackNormal(tex2D(_Oil,u)):UnpackNormal(tex2D(_Relief,u));
                N=normalize(N+(T*detail.x+B*detail.y)*(tag==1?.66:.46));
                if(tag==2){
                    float3 skin=tex2D(_Peel,u).rgb;
                    c*=.61+.66*dot(skin,float3(.63,.35,.02));
                    rough=.31;scatter=.2;
                }else{
                    c=tex2D(_Face,u).rgb;
                    rough=tag==16?.34:.238;scatter=tag==16?.14:.245;
                    if(tag==16)c*=.94+.13*mac+.16*speck;
                    if(tag==1){
                        int id=(int)fmod(_Index,6);
                        float grey=dot(c,float3(.32,.59,.09));
                        float sat=max(c.r,max(c.g,c.b))-min(c.r,min(c.g,c.b));
                        float pulp=smoothstep(.025,.42,sat);
                        float3 hue=id==1?float3(.45,.81,.073):id==3?float3(.87,.026,.012):
                            id==4?float3(1.14,.22,.13):id==5?float3(.97,.71,.23):1;
                        if(id==1||id>=3)c=lerp(c,hue*(.042+grey*1.16),pulp);
                        if(id==1||id==4)c=lerp(c,id==1?float3(.22,.55,.013):float3(.96,.52,.045),smoothstep(.944,.985,length(u-.5)*2));
                        c+=.011;
                    }
                }
            }else if(tag==5){
                float x=abs(u.x*2-1);
                float vein=seam(x,.027)+.54*seam(frac((u.y-.26*x+.07*x*x)*7)-.5,.037);
                c*=.68+.36*u.y+.17*mac+.31*speck;
                c+=vein*float3(.046,.069,.005);
                scatter=.42;rough=.47;
            }else if(tag==6){
                float w=(u.x-.5)*2;
                c*=.5+.48*u.y+.109*cos(21*w+3*u.y)+.082*sin(37*w-4*u.y);
                c+=pow(abs(w),6)*float3(.087,.023,.039);
                if(_Index==38)c=lerp(float3(.06,.006,.04),c,smoothstep(.14,.45,u.y+.24*abs(w)));
                scatter=.53;rough=.42;
            }else if(tag==7){metal=.94;rough=.31;}
            else if(tag==8){
                float mark=seam(frac(u.x*2+u.y*13)-.5,.232);
                c=lerp(c,float3(.98,.92,.8),mark);rough=.29;
            }else if(tag==9||tag==10){
                float2 d=u-.5;float a=atan2(d.y,d.x+.00001),r=2*length(d);
                if(tag==9){
                    float stripe=sin(42*a+.17*sin(3*a));
                    c*=.88+.17*stripe+.18*speck+.1*mac;
                    c=lerp(float3(.91,.81,.42),c,smoothstep(.17,.27,r));
                    float seed=length(float2((r-.39-.049*cos(17*a))*11,2*sin(11*a)));
                    c=lerp(c,float3(.018,.009,.004),1-smoothstep(.48,.73,seed));
                }else{
                    c*=.86+.09*sin(5*a)+.31*speck+.086*mac;
                    float pit=length(float2((r-.24+.04*cos(5*a))*15,4*sin(2.5*a+.24)));
                    c=lerp(c,float3(.44,.21,.04),1-smoothstep(.32,.82,pit));
                    c=lerp(c,float3(.81,.39,.05),.55*seam(cos(2.5*a+.79),.048));
                }
                rough=.2;scatter=.34;
            }else if(tag==11){
                c*=.86+.225*sin(52*u.x+2*cos(u.y*5))+.28*speck;
                rough=.58;
            }else if(tag==12){
                float edge=seam(u.y-.77,.042)+seam(u.y-.88,.018);
                c=lerp(c,float3(.97,.68,.28),saturate(edge));scatter=.35;
            }else if(tag==14){rough=.135;metal=.46;}
            else if(tag==15){
                c*=.87+.86*speck+.11*mac;
                rough=_Index==59?.67:.23;
            }else{
                c*=.94+.21*speck+.06*mac;
                if(_Index==20||_Index==24)c+=float3(.008,.013,.036)*(.68+mac*.45);
                if(tag==13){scatter=.5;rough=.19;}
            }
            if(dot(V,N)<0)N=-N;
            float lv=dot(N,L);
            float3 R=reflect(-V,N);
            float3 env=texCUBElod(_Studio,float4(R,rough*6)).rgb;
            float fres=pow(1-saturate(dot(N,V)),4.3);
            float soft=.4+.62*saturate(lv*.71+.29)+.21*saturate(N.y);
            float3 lit=c*soft+c*scatter*(.38+.76*saturate(-lv));
            float3 spec=env*(.041+.48*fres)+pow(saturate(dot(reflect(-V,N),L)),28/(rough+.06))*(1-rough)*.47;
            if(tag==16)spec*=.39;
            if(tag==5||tag==6)spec*=.19;
            if(tag==7||tag==11)spec*=.42;
            if(_Index==34){spec*=.26;lit*=.79+.14*mac+.18*speck;}
            if(_Index==20||_Index==22)spec*=.48;
            float3 result=lerp(lit+spec,c*barReflection(env+.20+fres*.18),metal);
            return float4(result/(1+.24*result),1);
        }
        ENDCG
    }
 }
}
