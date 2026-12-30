#ifndef NOCTURNE_TRANSPORT
#define NOCTURNE_TRANSPORT
float4 _CellA,_CellB,_CellC,_CellD,_CellE,_CellF,_Activity,_Eddy,_Feed;
float vortex(float2 xz){
    float r=saturate(length(xz)/.038);
    float a=atan2(xz.y,xz.x+.000001);
    return _Eddy.z*(.0022*r*r-.005*exp(-6*r*r)+.0011*sin(2*a+6.2*r-2*_Eddy.y)*saturate(4*r));
}
float3 column(float z){
    float h=clamp(z*6-.5,0,5);
    float3 d=lerp(_CellA.rgb,_CellB.rgb,smoothstep(0,1,h));
    d=lerp(d,_CellC.rgb,smoothstep(1,2,h));
    d=lerp(d,_CellD.rgb,smoothstep(2,3,h));
    d=lerp(d,_CellE.rgb,smoothstep(3,4,h));
    return lerp(d,_CellF.rgb,smoothstep(4,5,h));
}
// Backtrace a small optical detail field into the conservative depth profile.
// The plunging stream descends in the centre and spreads away from its axis.
float3 concentration(float3 p,float h){
    float z=saturate((p.y-_Measures.z)/max(.001,h-_Measures.z));
    float t=_Eddy.w,s=_Eddy.z;
    float2 q=p.xz*26;
    float r=length(q),a=atan2(q.y,q.x+.00001);
    float2 center=_Ripples.xy*26;
    float fall=1-z;
    float advect=2.6*t+8*fall;
    float2 b=q-center-.18*fall*float2(sin(advect),cos(1.31*advect));
    float u=length(b);
    float core=exp(-u*u/(.021+.19*fall));
    float eddy=sin(11*q.x-2*t+5*z+sin(8*q.y+3*t));
    float vein=cos(16*q.y+3*z-3*t+eddy*1.8);
    float twist=a+7.6*r-5*z-_Eddy.y;
    float spiral=sin(2*twist+1.16*sin(twist+z*7.2))+.43*sin(5*twist+2.7*r);
    float lift=_Eddy.x*(.43*core-.062+.09*vein+.075*eddy);
    float level=z+lift+s*(.33*spiral-.44*pow(z,4))+.013*sin(a*3+z*4+t);
    float3 d=column(level);
    float plume=saturate(_Eddy.x*(.88*core+.49*exp(-2.7*u)*vein)*(.9+.24*eddy));
    return lerp(d,_Feed.rgb,plume);
}
#endif
