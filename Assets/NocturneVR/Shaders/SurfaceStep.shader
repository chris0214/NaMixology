Shader "NocturneVR/Motion Surface" {
 Properties{_MainTex("Previous",2D)="black"{}}
 SubShader{Pass{
 ZWrite Off ZTest Always Cull Off
 CGPROGRAM
 #pragma target 4.5
 #pragma vertex vert_img
 #pragma fragment advance
 #include "UnityCG.cginc"
 sampler2D _MainTex;
 float4 _Clock,_Rock,_Forcing,_Hit;
 bool wet(float2 p){
     return dot(p,p)<.0384*.0384 && length(p-_Rock.xy)>=_Rock.z;
 }
 float neighbor(float2 p,float value){
     return wet(p)?tex2Dlod(_MainTex,float4(p*12.5+.5,0,0)).r:value;
 }
 float4 advance(v2f_img i):SV_Target{
     float2 p=(i.uv-.5)*.08;
     if(_Clock.x<.5||!wet(p))return 0;
     float2 v=tex2Dlod(_MainTex,float4(i.uv,0,0)).rg;
     float2 d=float2(.08/48,0);
     float lap=neighbor(p+d,v.r)+neighbor(p-d,v.r)+neighbor(p+d.yx,v.r)+neighbor(p-d.yx,v.r)-4*v.r;
     // Millimetres per fixed step. Mirror missing neighbours at the solid walls.
     float speed=(v.r-v.g)*(.972-.067*_Clock.y);
     float h=v.r+speed+lerp(.14,.32,_Clock.z)*lap;
     float2 delta=p-_Hit.xy;
     float q=dot(delta,delta)*54000;
     h+=_Hit.z*.52*(q-1)*exp(-q);
     float2 side=p-_Rock.xy;
     h+=smoothstep(.030,.038,length(p))*dot(_Forcing.xy,p)*.042;
     if(_Rock.z>.001)h+=dot(_Forcing.zw,side)*16*exp(-max(0,length(side)-_Rock.z)*485);
     return float4(clamp(h*.999,-3.1,3.1),v.r,0,0);
 }
 ENDCG
 }}
}
