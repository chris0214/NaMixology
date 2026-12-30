#ifndef NOCTURNE_CUT_GEOMETRY
#define NOCTURNE_CUT_GEOMETRY
#include "Optics.cginc"
float _Thickness,_Base,_Cut,_BodyPower,_Shoulder,_RearCut,_Polish;

// Same pair of intersecting V cuts as the BarStudio Houdini tool, in metres.
// The rounded slope transitions keep the four polished planes stable across
// triangle diagonals. Preserve the actual mesh at the foot, shoulder and lip.
float3 polishedNormal(float3 p,float3 meshN,out float zone,out float ridge) {
    float bottle=step(3,_BodyPower);
    float h=lerp(.07305,.17,bottle);
    float t=(p.y-lerp(.018,.020,bottle))/h;
    float fadeAt=lerp(.62,.64,bottle);
    float2 radial=p.xz/max(length(p.xz),.00001);
    float power=lerp(_BodyPower,2,smoothstep(.68,1,t));
    float2 slope=pow(max(abs(radial),.00001),power-1)*sign(radial);
    float3 basis=normalize(float3(slope.x+.000001,0,slope.y));
    float3 original=UnityWorldToObjectDir(meshN);
    float exterior=smoothstep(.48,.8,dot(basis,original));
    float rows=4+bottle;
    float a=atan2(radial.x,radial.y+.000001);
    float2 cycles=float2(a*1.909859317,t*rows);
    float2 tri=frac(cycles)*2-1;
    float diamond=abs(tri.x)+abs(tri.y)-1;
    float aa=clamp(fwidth(diamond)*1.15,.054,.185);
    float2 plane=smoothstep(-aa,aa,tri)*2-1;
    plane*=smoothstep(0,aa,1-abs(tri));
    float2 g=plane*(smoothstep(-aa,aa,diamond)*2-1);
    float fade=smoothstep(0,.09,t)*(1-smoothstep(fadeAt,fadeAt+.17,t));
    zone=fade*exterior*step(.0001,_Polish);
    ridge=(1-smoothstep(0,aa*1.32,abs(diamond)))*zone;
    float3 tangent=float3(radial.y,0,-radial.x);
    float relief=lerp(.00185,.0032,bottle)*fade;
    float3 grad=tangent*(g.x*3.81972/max(.01,length(p.xz)))+float3(0,g.y*(2*rows/h),0);
    float3 n=normalize(basis-relief*grad-float3(0,lerp(.033,.007,bottle),0));
    return normalize(lerp(meshN,UnityObjectToWorldNormal(n),_Polish*exterior*smoothstep(0,.27,fade)));
}
#endif
