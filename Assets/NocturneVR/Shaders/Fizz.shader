Shader "NocturneVR/Carbonation" {
 SubShader {
    Tags { "Queue"="Transparent+6" "RenderType"="Transparent" "DisableBatching"="True" }
    Pass {
        Cull Off ZWrite Off Blend SrcAlpha OneMinusSrcAlpha
        CGPROGRAM
        #pragma target 4.5
        #pragma vertex upwell
        #pragma fragment foam
        #pragma multi_compile_instancing
        #include "UnityCG.cginc"
        struct V {float4 p:POSITION;float2 key:TEXCOORD0;UNITY_VERTEX_INPUT_INSTANCE_ID};
        struct F {float4 pos:SV_POSITION;float2 uv:TEXCOORD0;float a:TEXCOORD1;UNITY_VERTEX_OUTPUT_STEREO};
        float4 _Orb,_Fizz,_LevelPlane;
        float hash(float k){return frac(52.982*frac(.06711056*k+.0194781*k*k*.001));}
        F upwell(V v){
            F o;
            UNITY_SETUP_INSTANCE_ID(v);UNITY_INITIALIZE_OUTPUT(F,o);UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
            float t=_Fizz.x,source=v.key.x,id=v.key.y;
            float phi=source*2.39996;
            float phase=frac(id*.141+.035*hash(id+61)+hash(source*31.2+37.1)+t*(.41+.54*hash(source+10)));
            float a=hash(id*13+61);
            float r=.00023+.00052*a*a;
            float radius=(.009+.026*sqrt(hash(source+11)));
            float angle=phi+phase*_Fizz.z*.05;
            float2 pos=radius*float2(cos(angle),sin(angle));
            float2 drift=float2(cos(phase*7+phi+t*2.7),sin(t*3.4+phase*5+id*.043));
            pos+=drift*(.00048+.0017*phase)+.0015*phase*float2(hash(id+3),hash(id+7));
            float surface=(_LevelPlane.w-dot(_LevelPlane.xz,pos))/max(.7,_LevelPlane.y);
            float span=max(.0001,surface-.0148);
            float y=.01445+phase*(.57+.43*phase)*span;
            float h=y-_Orb.y;
            float ice=sqrt(max(0,_Orb.w*_Orb.w-h*h));
            float2 off=pos-_Orb.xz;
            if(ice>.0001)pos=_Orb.xz+off*max(1.,(ice+r+.00048)/max(.00001,length(off)));
            float fade=smoothstep(0,.09,phase)*(1-smoothstep(.958,1.,phase));
            fade*=smoothstep(.0,.006,surface-.0148)*(1-smoothstep(.036,.0374,length(pos)));
            float gap=_LevelPlane.w-dot(float3(pos.x,y,pos.y),_LevelPlane.xyz);
            fade*=smoothstep(.00008,.00086,gap);
            float live=saturate((_Fizz.y*.86-hash(id*7.5+23))*8);
            fade*=live;
            float3 p=float3(pos.x,y,pos.y);
            float4 clipPos=UnityObjectToClipPos(p);
            float size=r*(.52+.91*phase)*min(1.3,.91+.14*_Fizz.y);
            clipPos.xy+=v.p.xy*size*float2(UNITY_MATRIX_P._m00,UNITY_MATRIX_P._m11);
            o.pos=clipPos;o.uv=v.p.xy;o.a=fade;
            return o;
        }
        float4 foam(F i):SV_Target{
            UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
            float r2=dot(i.uv,i.uv);
            float feather=clamp(fwidth(r2)*.66,.025,.45);
            float rim=smoothstep(.39,.78,r2);
            float mask=1-smoothstep(1-feather,1+feather,r2);
            float2 hi=i.uv-float2(-.37,.38);
            float2 low=i.uv-float2(.27,-.52);
            float glint=exp(-dot(hi,hi)*11.)+.68*exp(-dot(low,low)*13.);
            float3 col=lerp(float3(.012,.019,.025),float3(.55,.70,.73),rim)+float3(2.06,2.04,1.96)*glint;
            return float4(col,i.a*mask*(.76+.17*rim+.06*glint));
        }
        ENDCG
    }
 }
 Fallback Off
}
