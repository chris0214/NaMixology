Shader "NocturneVR/Reserve Label" {
    Properties {
        _Color ("Enamel",Color)=(.22,.16,.1,1)
        _Slot ("Bottling",Float)=1
        _Range ("Label extents",Vector)=(.04,.11,0,0)
    }
    SubShader {
        Tags { "RenderType"="Opaque" "DisableBatching"="True" }
        Pass {
            Tags { "LightMode"="ForwardBase" }
            Cull Off
            CGPROGRAM
            #pragma target 4.0
            #pragma vertex opticVert
            #pragma fragment foil
            #pragma multi_compile_instancing
            #pragma multi_compile_fwdbase nolightmap nodirlightmap nodynlightmap novertexlight
            #include "Optics.cginc"
            #include "BarFinish.cginc"
            float4 _Color,_Range;
            float _Slot;
            float edge(float x,float width){
                float aa=max(.0005,.65*fwidth(x));
                return 1-smoothstep(width-aa,width+aa,abs(x));
            }
            float4 foil(OpticVertex i):SV_Target {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float x=atan2(i.local.x,-i.local.z)/3.14159265;
                float y=(i.local.y-_Range.x)/(_Range.y-_Range.x)-.5;
                float3 N=normalize(i.normal),V=normalize(UnityWorldSpaceViewDir(i.world));
                float3 gold=barBrass(barReflection(.48+environment(reflect(-V,N),.36)*.97));
                float3 ink=lerp(float3(.013,.021,.034),_Color.rgb,.29);
                float3 base=ink*(.62+.42*saturate(dot(N,normalize(float3(-.4,.7,-.3)))));
                float2 p=float2((frac(x+.5)-.5)*3.45,y);
                float mask=edge(abs(y)-.466,.013)+edge(abs(y)-.411,.004);
                mask+=edge(length(p)-.259,.005)+edge(length(p)-.236,.003);
                float count=_Slot;
                float bars=0;
                [unroll] for(int j=0;j<4;j++){
                    if(j<count)bars+=edge(p.x-(j-.5*(count-1))*.065,.015)*edge(y,.117);
                }
                mask+=bars+edge(abs(y)-.31,.011)*edge(p.x,.24);
                mask+=edge(abs(y)-.001,.009)*edge(abs(p.x)-.64,.296);
                return float4(i.local.y>_Range.y+.001?gold:lerp(base,gold,saturate(mask)),1);
            }
            ENDCG
        }
    }
}
