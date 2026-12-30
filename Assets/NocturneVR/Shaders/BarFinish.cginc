#ifndef NOCTURNE_BAR_FINISH
#define NOCTURNE_BAR_FINISH

// Compress the reflection before tinting it. Clipping the channels separately
// turned the softboxes in the studio cubemap into white patches on the brass.
float3 barReflection(float3 light)
{
    float peak=max(light.r,max(light.g,light.b));
    float high=max(0,peak-.32);
    return light*((min(peak,.32)+.78*high/(.78+high))/max(peak,.0001));
}

static const float3 barSteel=float3(.735,.794,.84);

float3 barBrass(float3 reflection)
{
    float sheen=smoothstep(.65,1.05,max(reflection.r,max(reflection.g,reflection.b)));
    return reflection*lerp(float3(.94,.604,.26),float3(.97,.86,.65),sheen);
}

// Brushing follows the part, in millimetres. Average away finer grooves as
// their spacing approaches a pixel, including when viewed at a grazing angle.
float barBrush(float distanceMM)
{
    float3 frequency=float3(.46,2.21,7.73);
    float3 phase=distanceMM*frequency;
    float3 cover=1-smoothstep(.24,1.05,fwidth(distanceMM)*frequency);
    float3 k=floor(phase);
    float3 a=frac(k*.1031);
    float3 b=frac((k+1)*.1031);
    a*=a+33.33;
    b*=b+33.33;
    float3 grain=lerp(frac(a*(a+a)),frac(b*(b+b)),smoothstep(0,1,frac(phase)))-.5;
    return dot(cover*grain,float3(.15,.24,.31));
}

#endif
