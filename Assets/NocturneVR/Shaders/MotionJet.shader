Shader "NocturneVR/Motion Stream" {
 Properties {
     _IOR ("IOR",Float)=1.358
     _Roughness ("Roughness",Float)=.09
     _Reflection ("Reflection",Float)=.72
     _StudioMix ("Studio",Range(0,1))=1
     [NoScaleOffset] _Studio ("Softboxes",Cube)=""{}
 }
 SubShader {
    Tags {"Queue"="Transparent+3" "RenderType"="Transparent" "DisableBatching"="True"}
    GrabPass { "_VRBarSolids" }
    Pass {
      Tags {"LightMode"="ForwardBase"}
      Cull Off ZWrite On Blend SrcAlpha OneMinusSrcAlpha
      CGPROGRAM
      #pragma target 5.0
      #pragma vertex strand
      #pragma fragment shade
      #pragma multi_compile_instancing
      #pragma multi_compile_fwdbase nolightmap nodirlightmap nodynlightmap novertexlight
      #include "Optics.cginc"
      #include "Lustre.cginc"
      UNITY_DECLARE_SCREENSPACE_TEXTURE(_VRBarSolids);
      float4 _From[100],_To[100],_ColorJet[100],_Spots[14],_DyeSpots[14];
      float4 _Flight, _SpotPlanes[14];
      float _WetStream;
      OpticVertex strand(VertexIn v,out float wallBlend:TEXCOORD3,out float4 cylinder:TEXCOORD4){
          cylinder=0;
          wallBlend=0;
          OpticVertex o=opticVert(v);
          int k=(int)round(v.vertex.x);
          o.pos=float4(0,0,0,1);
          float3 n=v.normal;
          if(k<100){
              if(k>=_Flight.x)return o;
              float4 a=_From[k],b=_To[k];
              float t=v.vertex.y;
              if(b.w<0){
                  float3 stretch=float3(.96,-b.w/max(.00001,a.w),.96);
                  cylinder.w=a.w;
                  if(_ColorJet[k].a<-.5)wallBlend=(-_ColorJet[k].a-1)/max(1.,a.w*1000)+n.y-3.65;
                  float3 q=n;
                  q.xz*=1-.28*q.y;
                  o.world=a.xyz+q*a.w*stretch;
                  o.normal=normalize(n/stretch+float3(0,.15*(1-n.y*n.y),0));
              }else{
                  float3 d=normalize(b.xyz-a.xyz+float3(0,-1e-6,0));
                  // Adjacent capsules used to overlap, drawing a bright transverse
                  // seam at each simulation step. Use the same tangent and circular
                  // cross-section at both sides of a true shared endpoint.
                  if(_WetStream>.5){
                      int other=k+(t>.5?1:-1);
                      int j=clamp(other,0,99);
                      float4 c0=_From[j],c1=_To[j];
                      float3 delta=t>.5?c0.xyz-b.xyz:c1.xyz-a.xyz;
                      float3 axis=c1.xyz-c0.xyz+float3(0,-1e-6,0);
                      if(other>=0&&other<_Flight.x&&c1.w>0&&dot(delta,delta)<1e-12&&dot(d,axis)>0){
                          d=normalize(d+normalize(axis));
                          n.y=0;
                          n.xz=dot(n.xz,n.xz)>.01?normalize(n.xz):float2(1,0);
                      }
                  }
                  float3 right=normalize(cross(d,abs(d.z)>.96?float3(1,0,0):float3(0,0,1)));
                  float3 side=right*n.x+cross(d,right)*n.z;
                  float r=lerp(a.w,b.w,t);
                  cylinder=float4(d,r);
                  if(_ColorJet[k].a<-.5){
                      // Signed distance up the last segment, in multiples of the jet radius.
                      wallBlend=(t*length(a.xyz-b.xyz)+(-_ColorJet[k].a-1)*.001)/max(.0001,r)+n.y-3.65;
                  }
                  o.world=lerp(a.xyz,b.xyz,t)+r*(side+n.y*d);
                  o.normal=normalize(side+n.y*d);
              }
              o.local=_ColorJet[k].rgb;
          }else{
              k-=100;
              float4 spot=_Spots[k];
              float age=_Flight.y-spot.y;
              if(spot.w<=0||age>9.8)return o;
              float4 plane=_SpotPlanes[k];
              float3 up=plane.xyz;
              float3 tangent=normalize(cross(up,abs(up.z)<.95?float3(0,0,1):float3(1,0,0)));
              float3 across=cross(tangent,up);
              float3 basePoint=float3(spot.x,plane.w,spot.z)+up*.00042;
              float r=min(.057,.008*sqrt(spot.w))*(1-smoothstep(6,9.8,age));
              float index=v.vertex.z;
              float since=_Flight.y-_DyeSpots[k].w;
              float duration=spot.y-_DyeSpots[k].w;
              if(index<.5){
                  float a=atan2(n.z,n.x)+k;
                  float radius=r*(.98+.036*sin(7*a)+.077*sin(3*a+.44));
                  float s=1-exp(-25*since);
                  o.world=basePoint+(tangent*n.x*radius*1.16+up*n.y*.0013+across*n.z*radius*.83)*(.73+.27*s);
                  float wave=.093*sin(length(n.xz)*17-since*34)*exp(-age*12);
                  o.normal=normalize((tangent*n.x+across*n.z)*(1+wave*7)+up*(n.y*9));
              }else{
                  float seed=frac(sin(index*14.7+k*21.35)*3141.);
                  float theta=index*2.399963+k;
                  float delay=seed*.099;
                  float period=.191+seed*.079;
                  float t=since-delay-floor(max(0,duration-delay)/period)*period;
                  if(t<0||t>.62||_Flight.w<.001||up.y<.98)return o;
                  float2 offset=float2(cos(theta),sin(theta));
                  float jump=(.45+seed*.40)*min(1.3,sqrt(_Flight.w))*min(1,sqrt(spot.w)*1.4);
                  float y=t*(jump-4.905*t);
                  float3 centre=basePoint;
                  centre.xz+=offset*(.003+(.21+.32*seed)*min(t,jump/4.905));
                  centre.y+=max(0,y);
                  float radius=.00167*(1-.46*seed)*min(1,sqrt(spot.w)*1.7);
                  o.world=centre+n*float3(1,y>0?1.36:.25,1)*radius*(1-smoothstep(.36,.62,t));
                  o.normal=n;
              }
              o.local=_DyeSpots[k].rgb;
              if(index<.5)o.local.x=-max(.001,o.local.x);
          }
          o.pos=UnityWorldToClipPos(o.world);
          return o;
      }
      float4 shade(OpticVertex i,float wallBlend:TEXCOORD3,float4 cylinder:TEXCOORD4):SV_Target{
          UNITY_SETUP_INSTANCE_ID(i);
          UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
          float3 V=normalize(UnityWorldSpaceViewDir(i.world));
          float3 N=normalize(i.normal);if(dot(N,V)<0)N=-N;
          float f=F_Dielectric_Exact(saturate(dot(N,V)),_IOR);
          float3 ray=refract(-V,N,1/_IOR);
          float2 uv=projectUV(i.world);
          if(_Lustre.x>0 && cylinder.w>0){
              // Ray exit on a circular jet, or a sphere on the detached end.
              float3 axis=cylinder.xyz;
              float axial=dot(ray,axis);
              float transit=2*cylinder.w*saturate(-dot(N,ray))/max(.24,1-axial*axial);
              float3 chord=ray*transit;
              float3 tr=drinkThrough(i.local,transit*1000*_Lustre.x,46.);
              float3 exitN=normalize(N+(ray-axis*axial)*(transit/max(.00001,cylinder.w)));
              float3 outgoing=refract(ray,-exitN,_IOR);
              if(dot(outgoing,outgoing)<.01)outgoing=reflect(ray,exitN);
              float2 displacement=projectUV(i.world+chord+outgoing*transit*.58)-uv;
              float3 scene=UNITY_SAMPLE_SCREENSPACE_TEXTURE(_VRBarSolids,safeUV(uv,displacement*_Lustre.z)).rgb;
              // A narrow, highly curved stream sees a wide angular footprint.
              float3 probe=compressLight(environment(outgoing,.16),1.52);
              float3 transmitted=lerp(compressLight(scene,.65),probe,.62);
              float3 fill=compressLight(environment(reflect(-V,N),.36),1.2);
              transmitted=lerp(transmitted,fill,.18);
              // Grazing rear light has crossed the core twice.
              float3 soft=compressLight(environment(reflect(ray,exitN),.40),1.45);
              transmitted+=(.24*soft+.11*fill)*tr*(1-f);
              float3 spec=compressLight(reflected(i.world,V,N,_Roughness),1.9);
              float3 c=lerp(transmitted*tr,spec,saturate(f+.016));
              float3 side=normalize(cross(V,axis)+float3(.00001,0,0));
              float q=dot(N,side)+.036*sin(i.world.y*196+_Flight.y*31);
              float lobe=exp(-Sq((q+.58)*19))+.45*exp(-Sq((q-.78)*17));
              c+=lobe*(.069+.173*tr)*saturate(20*dot(axis,axis));
              float alpha=lerp(.008,1,smoothstep(-3.8,-.51,wallBlend));
              return float4(compressLight(c,1.6),alpha);
          }
          float2 bend=projectUV(i.world+ray*.012)-uv;
          float3 bg=UNITY_SAMPLE_SCREENSPACE_TEXTURE(_VRBarSolids,safeUV(uv,bend)).rgb;
          if(i.local.x<0){
              float edge=pow(1-saturate(abs(N.y)),.66);
              float3 tint=pow(max(.001,abs(i.local)),.51);
              float3 sky=min(1.4,environment(reflect(-V,N),.15));
              float3 wood=UNITY_SAMPLE_SCREENSPACE_TEXTURE(_VRBarSolids,safeUV(uv,bend*.08)).rgb;
              return float4((wood*.91+.014)*tint+sky*(.034+edge*.21),1);
          }
          float3 tint=pow(max(.001,i.local),i.world.y<_Flight.z+.002?.66:.30);
          float3 c=(bg*.92+.12*min(2,environment(reflect(ray,N),.11))+.042)*tint;
          float3 spec=reflected(i.world,V,N,_Roughness);
          c=lerp(c,min(3.3,spec),saturate(.043+f*1.11));
          if(_WetStream>.5 && i.world.y>_Flight.z+.01){
              float3 across=normalize(cross(V,float3(0,1,0))+.00001);
              float ripple=.054*sin(i.world.y*288+_Flight.y*57)+.031*sin(i.world.y*410+_Flight.y*84);
              float q=dot(N,across)+ripple;
              float lobe=exp(-Sq((q+.56)*18.))+.64*exp(-Sq((q-.79)*15.));
              float core=exp(-Sq((q+.18)*2.8));
              float3 sky=environment(reflect(-V,normalize(N+across*(ripple*1.2))),.09);
              // Only a fraction of the refracted footprint sees a bright metal lip.
              // Limit its energy, without smearing the same rim into repeated bands.
              float3 baseColor=bg/(1+4.2*bg);
              float3 transmitted=pow(max(.0005,i.local),.11+.44*core);
              float bevel=exp(-Sq((q+.84)*12.))+.72*exp(-Sq((q-.36)*25.));
              float3 fill=.52*baseColor+.54*min(1.7,environment(ray,.17))+.067;
              fill*=.79+.3*saturate(.5-.5*q)+.17*sin(6.3*q+.25*sin(i.world.y*203+_Flight.y*38));
              c=fill*transmitted+min(sky,2.2)*(.022+.49*f);
              c+=bevel*(.053+.051*cos(i.world.y*177.+_Flight.y*17.))*sqrt(tint);
              c=c*(1-.31*exp(-Sq((q+.29)*4.2)))+.079*tint*tint*tint;
              c+=(.14+.35*saturate(.55+.45*sin(i.world.y*153+_Flight.y*25)))*lobe*(.33+.67*sqrt(tint));
          }
          float alpha=lerp(.008,1,smoothstep(-3.8,-.51,wallBlend));
          return float4(c/(1+c*.23),alpha);
      }
      ENDCG
    }
 }
}
