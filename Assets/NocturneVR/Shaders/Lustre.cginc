#ifndef NOCTURNE_LUSTRE
#define NOCTURNE_LUSTRE
// x = apparent optical density of moving liquid, y = capillary rise (mm),
// z = ray displacement scale, w = amount of glass/liquid coupling.
// Unbound legacy scenes keep a zero vector and their original optics.
float4 _Lustre;
float3 drinkThrough(float3 reference, float pathMM, float depthMM) {
    float3 coeff=ComputeTransmissionSigmaA(reference,max(1.,depthMM));
    return EvaluateBeerLambertTransmittance(coeff,max(0.,pathMM));
}
// Exponential approximation to capillary rise at a wet wall.
// Central correction compensates for the extra volume in the annulus to first order.
float loft(float gap,float height,float radius){
    float span=.00182;
    float lift=exp(-max(0.,gap)/span);
    float center=saturate(2*span/max(.014,radius));
    return height*(lift-center)/(1.-center);
}
float faceSlope(float gap,float height,float radius){
    float span=.00182;
    return height*exp(-max(0.,gap)/span)/(span*(1.-2*span/max(.014,radius)));
}
float wetRise(float fill,float space,float tilt){
    return min(_Lustre.y*.001,.76*max(0.,space))*smoothstep(.0,.0035,fill)*smoothstep(.32,.85,tilt);
}
// Compress exceptional highlights without whitening the rest of the reflection.
float3 compressLight(float3 rgb,float ceiling){
    float peak=max(rgb.r,max(rgb.g,rgb.b));
    return rgb/(1+max(0.,peak-ceiling)*.58);
}
#endif
