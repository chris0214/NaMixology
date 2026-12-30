#ifndef NOCTURNE_OPTICS
#define NOCTURNE_OPTICS
#include "UnityCG.cginc"
#include "UnityLightingCommon.cginc"
#include "BSDF/BSDF_Transmission.hlsl"
#include "BSDF/BSDF_Fresnel.hlsl"

struct VertexIn {
    float4 vertex:POSITION;
    float3 normal:NORMAL;
    UNITY_VERTEX_INPUT_INSTANCE_ID
};
struct OpticVertex {
    float4 pos:SV_POSITION;
    float3 world:TEXCOORD0;
    float3 normal:TEXCOORD1;
    float3 local:TEXCOORD2;
    UNITY_VERTEX_INPUT_INSTANCE_ID
    UNITY_VERTEX_OUTPUT_STEREO
};
OpticVertex opticVert(VertexIn v) {
    OpticVertex o;
    UNITY_SETUP_INSTANCE_ID(v);
    UNITY_INITIALIZE_OUTPUT(OpticVertex,o);
    UNITY_TRANSFER_INSTANCE_ID(v,o);
    UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
    o.pos=UnityObjectToClipPos(v.vertex);
    o.world=mul(unity_ObjectToWorld,v.vertex).xyz;
    o.normal=UnityObjectToWorldNormal(v.normal);
    o.local=v.vertex.xyz;
    return o;
}
float _IOR, _Roughness, _Reflection, _Refraction;
samplerCUBE _Studio;
float _StudioMix;
float2 projectUV(float3 w) {
    float4 q=ComputeGrabScreenPos(UnityWorldToClipPos(w));
    return q.xy/max(1e-5,q.w);
}
float2 safeUV(float2 uv,float2 shift) {
    float2 margin=min(uv,1-uv);
    return saturate(uv+shift*saturate(min(margin.x,margin.y)*20));
}
float3 environment(float3 d,float blur) {
    half4 raw=UNITY_SAMPLE_TEXCUBE_LOD(unity_SpecCube0,d,blur*6);
    return lerp(DecodeHDR(raw,unity_SpecCube0_HDR),texCUBElod(_Studio,float4(d,blur*6)).rgb,_StudioMix);
}
float3 highlight(float3 P,float3 V,float3 N,float rough) {
    float3 L=normalize(UnityWorldSpaceLightDir(P));
    float3 H=normalize(V+L);
    float a=max(.025,rough*rough);
    float denom=1+(a*a-1)*Sq(saturate(dot(H,N)));
    float D=Sq(a)/(NA_PI*Sq(denom));
    return _LightColor0.rgb*D*saturate(dot(N,L))*.25;
}
float3 reflected(float3 P,float3 V,float3 N,float rough) {
    return _Reflection*(environment(reflect(-V,N),rough)+highlight(P,V,N,rough));
}
#endif
