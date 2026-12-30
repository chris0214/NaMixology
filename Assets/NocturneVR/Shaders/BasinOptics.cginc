#ifndef NOCTURNE_BASIN_OPTICS
#define NOCTURNE_BASIN_OPTICS
#include "BasinGrid.cginc"
sampler2D _Chromatic, _LensField;
float4 _AbsA,_AbsB,_AbsC,_AbsD,_Average;
float4 _HazeWeights,_StudioGlow;
float _CustomDrink;
float _Volume,_Saturation,_Calm,_Milk;
float4 _Clarity; // refraction, light transmission, reserved, reserved
float3 spectrum(float4 f){
    return _AbsA.rgb*f.x+_AbsB.rgb*f.y+_AbsC.rgb*f.z+_AbsD.rgb*f.w;
}
float3 atPoint(float3 p){
    return spectrum(lerp(weights4(sampleGrid(_Chromatic,cupCell(p)),_Average),_Average,_Calm));
}
struct BasinRay {
    float3 sigma;
    float3 scatter;
    float coverage;
    float3 offset; // local displacement at the exit in metres
};
// Refract through local index changes. The index field only steers rays;
// colour comes from the drink along the displaced path.
BasinRay integrateDye(float3 p,float3 dir,float rayLength,float3 iceCentre,float radius,float3 fallback){
    BasinRay o=(BasinRay)0;
    int count=(int)(resolution()*.375);
    float ds=rayLength*units/count;
    float3 delta=dir*ds;
    float3 q=cupCell(p)+delta*.5;
    float4 integral=0;
    float3 slope=0,offset=0;
    float3 travel=1;
    float remaining=1;
    bool dairy=_Milk>.001 && dot(_Average,_HazeWeights)>.00001;
    float bendStep=ds*.55*_Clarity.x*(1-_Calm);
    [loop] for(int j=0;j<count;j++){
        float3 spot=q+offset;
        float3 b=spot-iceCentre;
        float fluid=step(radius*radius,dot(b,b));
        float4 sampleDye=sampleGrid(_Chromatic,spot);
        integral+=sampleDye*(fluid*(1.52-1.08*j/count));
        [branch] if(dairy){
            // Front-to-back scattering; the coffee in front of a plume
            // progressively filters its ivory colour into caramel.
            float3 attenuation=exp(-spectrum(sampleDye)*fluid*ds*.023);
            float milk=max(0,dot(sampleDye,_HazeWeights));
            float extinction=exp(-milk*fluid*ds*.54*_Milk);
            float3 cream=lerp(float3(.65,.385,.174),float3(1,.856,.62),sqrt(saturate(milk*2.1)));
            if(_CustomDrink>.5)cream=exp(-spectrum(weights4(sampleDye*_HazeWeights,_Average))*.88)*(.64+.38*sqrt(saturate(milk*2.1)));
            o.scatter+=travel*(1-extinction)*cream*(.63+.37*saturate(spot.y/45));
            travel*=attenuation*extinction;
            remaining*=extinction;
        }
        [branch] if(_Clarity.x>.001 && _Calm<1){
            float3 lens=sampleGrid(_LensField,spot).xyz;
            float3 gradient=lens-dir*dot(lens,dir);
            slope+=gradient*(bendStep*fluid);
            slope*=min(1.,.072/max(length(slope),.0001));
            offset+=slope*ds*fluid;
            offset*=min(1.,2.5/max(length(offset),.0001));
        }
        q+=delta;
    }
    float4 color=weights4(integral,_Average);
    float3 sigma=spectrum(color);
    float variance=length(color-_Average);
    sigma*=1+.38*smoothstep(.07,.63,variance);
    float3 mean=spectrum(_Average);
    sigma=max(0,mean+(sigma-mean)*_Saturation);
    o.sigma=lerp(fallback,lerp(sigma,mean,_Calm),_Volume);
    o.coverage=1-remaining;
    o.offset=offset/units;
    return o;
}
#endif
