Shader "NocturneVR/Studio"
{
  Properties {
    _Counter ("Counter",Float)=0
    _Power ("Exposure",Range(.1,3))=1
    _Tone ("Daylight",Range(0,1))=0
  }
  SubShader {
    Pass {
      Cull Off
      CGPROGRAM
      #pragma vertex vert
      #pragma fragment frag
      #pragma target 4.0
      #pragma multi_compile_instancing
      #include "UnityCG.cginc"
      struct v2f { float4 vertex:SV_POSITION; float3 world:TEXCOORD0; UNITY_VERTEX_OUTPUT_STEREO };
      v2f vert(appdata_base v) {
          v2f o;
          UNITY_SETUP_INSTANCE_ID(v);
          UNITY_INITIALIZE_OUTPUT(v2f,o);
          UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
          o.vertex=UnityObjectToClipPos(v.vertex);
          o.world=mul(unity_ObjectToWorld,v.vertex).xyz;
          return o;
      }
      float _Counter,_Power,_Tone;
      float4 _Pool,_PoolHit,_Wash,_Glimmer;
      float4 _WetA,_WetB,_WetC,_WetD;
      float patchDist(float2 p,float4 wet){
          if(wet.z<.00001)return 2;
          return length((p-wet.xy)*float2(.81,1.17))-min(.126,.0105*sqrt(wet.z));
      }
      float hash(float2 p) {float3 q=frac(p.xyx*.1031);q+=dot(q,q.yzx+33.33);return frac((q.x+q.y)*q.z);}
      float noise(float2 p) {
          float2 i=floor(p),a=frac(p); a=a*a*(3-2*a);
          return lerp(lerp(hash(i),hash(i+float2(1,0)),a.x),lerp(hash(i+float2(0,1)),hash(i+1),a.x),a.y);
      }
      float pool(float2 a,float2 stretch){float2 t=a/stretch;return exp(-dot(t,t));}
      float3 wall(float2 uv) {
          float3 c=float3(.005,.012,.019);
          c+=float3(.09,.27,.27)*pool(uv-float2(-.215,.08),float2(.25,.38));
          c+=float3(.8,.38,.11)*pool(uv-float2(.18,.06),float2(.29,.31));
          float2 p=uv*float2(8,3.4)+float2(.32,.78);
          float2 box=floor(p);
          float2 st=frac(p);
          float r=hash(box+2);
          float bottle=smoothstep(.01,.31,st.x)*(1-smoothstep(.60,.99,st.x))*(1-smoothstep(.26+.28*r,.8+.18*r,st.y));
          c*=1-.8*bottle*smoothstep(.0,.18,st.y);
          float y=abs(st.y-.075);
          c*=.31+.69*smoothstep(0,.22,min(st.y,1-st.y));
          c+=float3(.24,.14,.051)*exp(-pow(abs(y*14),2))*smoothstep(0,.09,st.y);
          float2 q=(st-float2(.26+.48*r,.24+.55*hash(box-5)))*float2(1,2.31);
          float d=length(q);
          c+=float3(1,.61,.23)*smoothstep(.41,.85,r)*(.73*(1-smoothstep(.065,.19,d))+.24*exp(-9*d));
          float vignette=1-.64*smoothstep(.21,.51,length(uv-float2(0,.06)));
          return lerp(c*.38*vignette,float3(.41,.51,.57)+.22*uv.y+float3(.22,.19,.13)*uv.x,_Tone);
      }
      float4 frag(v2f i):SV_Target {
          UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
          if(_Counter<.5)return float4(wall(i.world.xy-float2(0,.95))*_Power,1);
          float2 uv=i.world.xz;
          float3 v=normalize(UnityWorldSpaceViewDir(i.world));
          float3 R=reflect(-v,float3(0,1,0));
          float3 env=DecodeHDR(UNITY_SAMPLE_TEXCUBE_LOD(unity_SpecCube0,R,3.7),unity_SpecCube0_HDR);
          float2 t=mul(float2x2(.963,-.27,.27,.963),uv)*float2(21,335);
          float warp=.8*noise(t*.15)+.15*noise(t*.61);
          float grain=noise(t+warp)+noise(t*3.1+warp)*.4+noise(t*10)*.25;
          float3 c=float3(.039,.016,.009)*(.28+grain*.82+noise(t*float2(8,3))*.27);
          c+=env*(.041+.14*pow(1-saturate(v.y),5))*(.82+grain*.21);
          c+=float3(.18,.072,.018)*pool(uv-float2(.12,.13),float2(.091,.29))*(.65+grain*.27);
          c+=float3(.015,.048,.061)*pool(uv-float2(-.16,.06),float2(.13,.29));
          if(_Pool.z>.001){
              float2 dp=uv-_Pool.xy;
              float size=min(.094,.011*sqrt(_Pool.z));
              float d=min(min(patchDist(dp,_WetA),patchDist(dp,_WetB)),min(patchDist(dp,_WetC),patchDist(dp,_WetD)));
              d+=(noise(uv*84)-.5)*min(.012,.57*size)+.015*(noise(uv*29)-.47)*saturate(size*39);
              float2 cell=floor(uv*95);
              float2 bead=frac(uv*95)-.22-.56*float2(hash(cell+4),hash(cell-3));
              float drops=length(bead)-.18*pow(hash(cell),3);
              float dist=length(uv-_PoolHit.xy);
              float swell=sin(dist*486-27*_Pool.w+2*noise(uv*133+_Pool.w))*exp(-75*dist)*_PoolHit.z;
              float poolMask=1-smoothstep(-.0006,.0005,d);
              float fleck=(1-smoothstep(-.035,.08,drops))*(1-smoothstep(.001,.023,d))*saturate(size*50);
              float3 sharpEnv=DecodeHDR(UNITY_SAMPLE_TEXCUBE_LOD(unity_SpecCube0,R+float3(.12*swell,.25*swell,0),.55),unity_SpecCube0_HDR);
              float3 wet=c*(.31+.72*_Wash.rgb)+_Wash.rgb*.049+_Glimmer.rgb*.26;
              float3 sparkle=sharpEnv*(.065+.16*pow(1-saturate(v.y),3));
              wet+=sparkle/(1+sparkle*3.4)*(.66+.34*_Wash.rgb);
              wet+=.22*exp(-abs(d+.0007)*1590)*(.06+1.23*pow(noise(uv*88),2));
              wet+=max(0,swell)*.19+pow(saturate(swell),4)*.14;
              wet+=float3(.17,.082,.026)*smoothstep(.50,.83,noise(uv*14));
              c=lerp(c,wet,max(fleck,poolMask))+.53*fleck*max(0,bead.y)*saturate(d*1400);
          }
          return float4(_Power*lerp(c,c*.4+.21,_Tone),1);
      }
      ENDCG
    }
  }
}
