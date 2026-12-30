#ifndef NOCTURNE_BASIN_GRID
#define NOCTURNE_BASIN_GRID
// Consistent physical coordinates across quality tiers: 1 solver unit = 1.25 mm.
// Storage uses N x N XZ slices tiled 8 across and N/8 down. Integer storage
// coordinates are sample centres. Clamp inside each tile before filtering.
float _Cells;
static const float units=800.0;
float resolution(){return max(64.,_Cells);}
float spacing(){return 64./resolution();}
float3 toIndex(float3 p){return (p+.5)*(resolution()/64.)-.5;}
float3 toSolver(float3 p){return (p+.5)*spacing()-.5;}
float3 cupCell(float3 localP){
    return (localP-float3(0,.014,0))*units+float3(31.5,-.5,31.5);
}
float2 tileUV(float2 xz,float y){
    float n=resolution();
    float row=floor(y*.125);
    return (float2(y-row*8,row)+(clamp(xz,0,n-1)+.5)/n)*float2(.125,8./n);
}
float4 sampleGrid(sampler2D field,float3 p){
    float3 q=toIndex(p);
    float h=clamp(q.y,0,resolution()-1.0001);
    float layer=floor(h);
    float4 a=tex2Dlod(field,float4(tileUV(q.xz,layer),0,0));
    float4 b=tex2Dlod(field,float4(tileUV(q.xz,layer+1),0,0));
    return lerp(a,b,h-layer);
}
float4 weights4(float4 q,float4 fallback){
    q=max(q,0);
    float mass=dot(q,1.0.xxxx);
    return mass>.0001?q/max(.0001,mass):fallback;
}
#endif
