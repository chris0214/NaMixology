Shader "NocturneVR/Volume transport" {
 Properties { _MainTex ("Input",2D)="black"{} }
 SubShader {
    Cull Off ZTest Always ZWrite Off
    CGINCLUDE
    #include "UnityCG.cginc"
    #include "BasinGrid.cginc"
    sampler2D _MainTex,_Liquid,_Velocity,_Head;
    float _CurlStrength;
    float4 _IceDrift;
    float4 _Velvet, _Settling, _HazeWeights, _BlendRates, _IndexShift;
    float4 _Viscosity; // per-ingredient artistic viscosity in [0,1]
    float4 _Clock; // dt, time, current and previous surface in grid coordinates
    float4 _Ball;  // centre, radius
    float4 _WallInput; // weighted direction at the rolling front and deposited fraction
    float4 _Nozzle; // local XZ, amount relative to 40 ml/s, instantaneous drive
    float4 _InputDye, _Recipe, _Buoyancy, _Drag;
    static const float3 X=float3(1,0,0),Y=float3(0,1,0),Z=float3(0,0,1);
    float3 cell(v2f_img i){
        float2 uv=floor(i.pos.xy);
        float n=resolution();
        float2 tile=floor(uv/n);
        return toSolver(float3(uv.x-tile.x*n,tile.x+tile.y*8,uv.y-tile.y*n));
    }
    float4 readVoxel(sampler2D tex,float3 p){
        float3 q=toIndex(p);
        return tex2Dlod(tex,float4(tileUV(q.xz,clamp(floor(q.y+.5),0,resolution()-1)),0,0));
    }
    float cupRadius(float h){return 29.55+.018*max(0,h);}
    float clearance(float3 p){
        float outer=cupRadius(p.y)-length(p.xz-31.5);
        return min(min(outer,length(p-_Ball.xyz)-_Ball.w),min(_Clock.z-p.y,p.y+.5));
    }
    float3 safePoint(float3 p,float level){
        p.y=clamp(p.y,0,max(0,level));
        float3 radius=p-_Ball.xyz;
        if(_Ball.w>0)p+=radius*max(0,(_Ball.w+.35)/max(.001,length(radius))-1);
        p.y=clamp(p.y,0,max(0,level));
        float2 r=p.xz-31.5;
        p.xz=31.5+r*min(1,(cupRadius(p.y)-.4)/max(.001,length(r)));
        return p;
    }
    float3 constrain(float3 p,float3 v){
        float2 off=p.xz-31.5;
        float2 n=off/max(.01,length(off));
        v.xz-=max(dot(v.xz,n),0)*n*saturate((length(off)-cupRadius(p.y)+2.7)*.5);
        v.y+=max(-v.y,0)*saturate(1-p.y*.55);
        v.y-=max(v.y,0)*saturate(1-(_Clock.z-p.y)*.52);
        if(_Ball.w>0){
            float3 b=p-_Ball.xyz;
            float3 bn=b/max(.01,length(b));
            v-=min(0,dot(v,bn))*bn*saturate(1.12- .26*(length(b)-_Ball.w));
        }
        return v*min(1,88/max(.01,length(v)));
    }
    // Transfer the jet to an arc around the wetted circle of the ice. The offset
    // of the impact selects the side. A direct hit wets the complete upper dome.
    float sourceWeight(float3 p,float depth){
        float2 radial=p.xz-_Ball.xz;
        float2 hit=_Nozzle.xy-_Ball.xz;
        float radius=sqrt(max(0,_Ball.w*_Ball.w-(_Clock.z-_Ball.y)*(_Clock.z-_Ball.y)));
        float patch=length(p.xz-_Nozzle.xy);
        float jitter=.42*sin(p.x*.75+_Clock.y*7)+.63*cos(p.z*.65-_Clock.y*4+depth*.21);
        float a=dot(radial,hit)/max(.02,length(radial)*length(hit));
        float direct=exp(-pow(max(.0,patch+jitter)/3.08,2));
        if(_WallInput.z>.001){
            // A sheet arrives as a line, not a round free jet. Follow the two
            // curled shoulders of that line into the first submerged layers.
            float2 along=normalize(_WallInput.xy+float2(.0001,0));
            float2 across=float2(-along.y,along.x);
            float2 s=p.xz-_Nozzle.xy;
            float x=dot(s,across);
            float a0=sin(.81*x+1.7*_Clock.y-.25*depth);
            float y=dot(s,along)+.28*depth+.064*x*x+.63*a0+.29*jitter;
            float blade=exp(-.59*y*y-.062*x*x)*(.78+.22*a0);
            float tail=exp(-.38*(y+1.55)*(y+1.55)-.15*(abs(x)-3)*(abs(x)-3));
            direct=lerp(direct,saturate(1.33*blade+.43*tail),_WallInput.z);
        }
        float side=exp(-max(0,1-a)*(19.0+.8*length(hit)));
        float delta=length(p-_Ball.xyz)-_Ball.w;
        float arc=exp(-pow(abs(delta-1.52+jitter)*.48,2));
        float flank=dot(radial,float2(-hit.y,hit.x))/max(.1,length(hit));
        float forks=cos(1.32*flank+.76*sin(_Clock.y*4.)+depth*.25);
        arc*=.62+.38*forks;
        float rim=arc*lerp(1,side,saturate(length(hit)/1.5));
        float clipped=saturate((radius+3-length(hit))*.23);
        return lerp(direct,rim,clipped*step(1,_Ball.w));
    }
    float4 initialize(v2f_img i):SV_Target {return _Recipe;}
    // Explicit momentum diffusion. Missing neighbours have zero normal flux.
    // Each face gets at most 0.155 of the velocity difference (6*0.155 < 1).
    float3 shearDelta(float3 q,float3 v){
        float4 vn=sampleGrid(_MainTex,q);
        return vn.xyz-v*saturate(vn.w);
    }
    // Semi-Lagrangian momentum prediction with dye-dependent buoyancy.
    float4 predict(v2f_img i):SV_Target {
        float3 p=cell(i);
        if(clearance(p)<0)return 0;
        float dt=_Clock.x,t=_Clock.y;
        float3 start=readVoxel(_MainTex,p).xyz;
        float3 back=safePoint(p-dt*start,_Clock.w);
        float3 v=sampleGrid(_MainTex,back).xyz;
        float4 dye=weights4(sampleGrid(_Liquid,back),_Recipe);
        float body=saturate(dot(dye,_Viscosity));
        float feedBody=saturate(dot(_InputDye,_Viscosity));
        float hCell=spacing();
        if(body>.001){
            float3 dv=shearDelta(back+hCell*X,v)+shearDelta(back-hCell*X,v)
                     +shearDelta(back+hCell*Y,v)+shearDelta(back-hCell*Y,v)
                     +shearDelta(back+hCell*Z,v)+shearDelta(back-hCell*Z,v);
            v+=min(.155,dt*body*1.16/(hCell*hCell))*dv;
        }
        v*=exp(-dt*(.56+.57*body));
        float cohesion=max(body,.68*feedBody);
        float depth=max(0,_Clock.z-p.y);
        float2 r=p.xz-31.5;
        float energy=_Nozzle.z;
        float core=sourceWeight(p,depth)*exp(-.067*depth);
        float speed=sqrt(energy)*(1-.22*feedBody);
        float3 n=p-_Ball.xyz;n/=max(.01,length(n));
        float3 jet=-Y;
        if(_Ball.w>0)jet=normalize(-Y+n*.42);
        v+=jet*(353*speed*core*dt);
        if(_WallInput.z>.001){
            // A pair of opposite rolls takes the ends of the wetted arc back
            // towards the centre. The existing projection still clips ice and wall flux.
            float2 normal=normalize(_WallInput.xy+float2(.0001,0));
            float2 across=float2(-normal.y,normal.x);
            float2 offset=p.xz-_Nozzle.xy;
            float x=dot(offset,across);
            float y=dot(offset,normal)+.38*depth;
            float a=x-3.55,b=x+3.55;
            float left=exp(-.066*(a*a+y*y));
            float right=exp(-.066*(b*b+y*y));
            float2 roll=normal*(a*left-b*right)-across*y*(left-right);
            float2 slip=roll*.23-normal*(.65*core+.32*exp(-.023*(x*x+y*y)));
            v.xz+=slip*(dt*202*speed*_WallInput.z*(1-.40*feedBody)*exp(-depth*.107));
        }
        // Carry incoming momentum farther than the dye source. A curved contact
        // path follows each depth's sphere radius, freeing the jet below the equator.
        float2 axis=_Nozzle.xy-_Ball.xz;
        float h=p.y-_Ball.y;
        float contour=sqrt(max(0,_Ball.w*_Ball.w-h*h));
        float2 bearing=normalize(axis+.001);
        float2 sideways=float2(-bearing.y,bearing.x);
        float pivot=max(length(axis),contour+2.85);
        float2 focus=_Ball.xz+bearing*pivot;
        if(_Ball.w<1)focus=_Nozzle.xy;
        float2 sway=sideways*(1-.60*cohesion)*(sin(.21*depth-3*t)*2.74+1.11*sin(.42*depth-1.87*t));
        float2 d=p.xz-focus-sway;
        float radius=3.35+.079*depth;
        float kernel=dot(d,d)/(radius*radius);
        float inflow=exp(-kernel);
        float recirc=exp(-kernel*.225);
        float reach=smoothstep(0.,6.,p.y)*exp(-.013*depth);
        float3 tangent=float3(sideways.x,0,sideways.y);
        float travel=saturate(depth*.13);
        float2 lateral=(p.xz-_Ball.xz)/max(1.,length(p.xz-_Ball.xz));
        float3 fan=float3(lateral.y,0,-lateral.x);
        float along=dot(d,sideways);
        float3 drive=-Y*(inflow-.25*recirc)*reach;
        drive+=fan*(1-.49*cohesion)*recirc*(.32*tanh(along*.7)+.18*sin(t*3+depth*.18))*travel;
        drive+=tangent*.18*inflow*sin(t*6);
        v+=dt*speed*drive*172;
        // Contrast with the surrounding liquid, avoiding a net force if optical
        // advection has drifted from the measured recipe.
        float4 nearby=readVoxel(_Liquid,p+X*6)+readVoxel(_Liquid,p-X*6)
                     +readVoxel(_Liquid,p+Z*6)+readVoxel(_Liquid,p-Z*6)
                     +readVoxel(_Liquid,p+Y*5)+readVoxel(_Liquid,p-Y*5);
        float4 ambient=weights4(nearby,dye);
        v.y-=clamp(dot(_Buoyancy,dye-ambient)*525,-48,48)*dt;
        // Curl-like small-scale forcing only near a flowing jet or a moving spoon.
        float3 waves=sin(p.yzx*.39+t*float3(3.7,4.4,-4.7))+cos(p.zxy*.31+t*float3(1.6,-2.4,3.3));
        v+=waves*dt*(1-.84*cohesion)*(1.74*length(v)+99*speed*core+7*abs(_Drag.x));
        // Low-density cream is entrained by the jet, then rolls up its sides.
        if(_Velvet.y>.5){
            float milk=saturate(dot(dye,_HazeWeights));
            float3 peel=float3(cos(.28*p.y-t*1.85),.36,sin(.24*p.y+t*1.52));
            v+=dt*(peel*milk*(1-milk)*40+Y*milk*(1-milk)*27);
            v+=dt*speed*core*(peel*45-Y*78)*saturate(dot(_InputDye,_HazeWeights));
        }
        float3 spin=float3(-r.y,.15*waves.y,r.x)*(_Drag.x*2.8);
        v=lerp(v,spin,saturate(abs(_Drag.x)*dt*5.5));
        v.xz-=_Drag.yz*dt*180;
        if(_Ball.w>0 && _IceDrift.w>.001){
            float3 shift=_IceDrift.xyz*800;
            float3 along=shift-n*dot(shift,n);
            v=lerp(v,along,saturate(dt*22)*exp(-max(0,length(p-_Ball.xyz)-_Ball.w)*.29));
        }
        return float4(constrain(p,v),1);
    }
    // Neumann pressure boundary on ice and walls. The alpha of velocity marks fluid.
    float4 rhs(v2f_img i):SV_Target {
        float3 p=cell(i);
        if(readVoxel(_MainTex,p).a<.5)return 0;
        float h=spacing();
        float3 du=readVoxel(_MainTex,p+h*X).xyz-readVoxel(_MainTex,p-h*X).xyz;
        float3 dv=readVoxel(_MainTex,p+h*Y).xyz-readVoxel(_MainTex,p-h*Y).xyz;
        float3 dw=readVoxel(_MainTex,p+h*Z).xyz-readVoxel(_MainTex,p-h*Z).xyz;
        float3 curl=.5*float3(dv.z-dw.y,dw.x-du.z,du.y-dv.x);
        // Pressure is in velocity units. The reciprocal cell widths cancel
        // between divergence and projection. Store h times curl in the blue channel.
        return float4(.86*readVoxel(_Head,p).x,(du.x+dv.y+dw.z)*.5,length(curl),1);
    }
    float2 neighbor(float3 p,float4 center){
        float4 q=readVoxel(_MainTex,p);
        return lerp(center.xz,q.xz,q.a);
    }
    float4 jacobi(v2f_img i):SV_Target {
        float3 p=cell(i);
        float4 b=readVoxel(_MainTex,p);
        if(b.w<.5)return 0;
        float h=spacing();
        float avg=neighbor(p+h*X,b).x+neighbor(p-h*X,b).x+neighbor(p+h*Y,b).x+neighbor(p-h*Y,b).x+neighbor(p+h*Z,b).x+neighbor(p-h*Z,b).x;
        return float4((avg-b.y)/6.,b.y,b.z,1);
    }
    float4 projectFlow(v2f_img i):SV_Target {
        float3 p=cell(i);
        float4 s=readVoxel(_MainTex,p);
        if(s.w<.5)return 0;
        float width=spacing();
        float2 gx=neighbor(p+width*X,s)-neighbor(p-width*X,s);
        float2 gy=neighbor(p+width*Y,s)-neighbor(p-width*Y,s);
        float2 gz=neighbor(p+width*Z,s)-neighbor(p-width*Z,s);
        float3 v=readVoxel(_Velocity,p).xyz-.5*float3(gx.x,gy.x,gz.x);
        // Restore rotation lost in the backtrace. Only curl gradients away from
        // solid boundaries get energy. Stop injecting as local motion dies out.
        if(_CurlStrength>.001 && s.b>.045){
            float3 du=readVoxel(_Velocity,p+width*X).xyz-readVoxel(_Velocity,p-width*X).xyz;
            float3 dv=readVoxel(_Velocity,p+width*Y).xyz-readVoxel(_Velocity,p-width*Y).xyz;
            float3 dw=readVoxel(_Velocity,p+width*Z).xyz-readVoxel(_Velocity,p-width*Z).xyz;
            float3 omega=.5*float3(dv.z-dw.y,dw.x-du.z,du.y-dv.x);
            float3 grad=float3(gx.y,gy.y,gz.y);
            float3 normal=grad/max(.45*width,length(grad));
            float limit=smoothstep(.8,2.8,clearance(p)/width);
            float thick=saturate(dot(readVoxel(_Liquid,p),_Viscosity));
            float3 force=(1-.8*thick)*cross(normal,omega)*(_Clock.x*8.6*_CurlStrength*limit);
            v+=force*min(1.,1.9/max(.001,length(force)));
        }
        // A submerged jet entrains liquid between its core and the return flow.
        // Keep the coherent impact along the sphere even at coarse grid widths.
        float depth=_Clock.z-p.y;
        float2 loc=_Nozzle.xy-_Ball.xz;
        float2 u=normalize(loc+.001),tangent=float2(-u.y,u.x);
        float h=p.y-_Ball.y;
        float shell=sqrt(max(0,_Ball.w*_Ball.w-h*h));
        float offset=max(length(loc),shell+3.4);
        float2 hit=_Ball.w>0?_Ball.xz+u*offset:_Nozzle.xy;
        float T=_Clock.y;
        float feed=saturate(dot(_InputDye,_Viscosity));
        hit+=tangent*(1-.68*feed)*(sin(depth*.198-T*2.6)*2.75+1.22*sin(depth*.36-1.48*T));
        float2 delta=p.xz-hit;
        float d=dot(delta,delta);
        float radius=3.65+.042*depth;
        float jet=exp(-d/(radius*radius));
        float surround=exp(-d/(radius*radius*5));
        float gain=saturate(_Nozzle.z*2)*exp(-depth*.012);
        float3 drift=float3(tangent.x,0,tangent.y);
        float along=dot(delta,tangent);
        float3 soft=drift*(.14*sin(T*4+depth*.25)+tanh(along)*.19);
        float3 aim=-Y*(jet-.19*surround)*(1-.23*feed)+soft*surround*(1-.6*feed);
        v+=gain*min(1,_Clock.x*5)*(29*aim-.84*surround*v);
        // Weak wake along the equator. Disturbances persist after the stream closes.
        float circum=length(p.xz-_Ball.xz);
        float3 azimuth=float3(p.z-_Ball.z,0,_Ball.x-p.x)/max(.01,circum);
        float sway=sin(.22*p.y+2.54*T+.17*p.x)+.66*cos(.38*p.z-2.23*T);
        v+=azimuth*(1-.69*feed)*surround*(3.85*sway+2.3)*gain;
        v+=azimuth*(.31*sin(.15*p.y+.63*T)+.28)*gain*exp(-.09*max(0.,circum-shell));
        if(_Velvet.y>.5){
            float dt=_Clock.x;
            float4 local=readVoxel(_Liquid,p);
            float base=saturate(1-p.y/7);
            float syrup=dot(local,_Settling);
            float settling=syrup*(1-saturate(dot(local,step(.001,_Settling)))*.64)*(1-saturate(abs(_Drag.x)));
            v.y-=settling*dt*91*(1-base);
            // Deflect the dense stream horizontally as it meets the base.
            v.xz+=base*dt*settling*66*delta/max(1.,length(delta));
            v*=exp(-dt*base*syrup*2.5);
        }
        v*=min(1,36/max(.01,length(v)));
        return float4(constrain(p,v),1);
    }
    float4 forwardDye(v2f_img i):SV_Target {
        float3 p=cell(i);
        if(clearance(p)<0)return 0;
        float3 v=readVoxel(_Velocity,p).xyz;
        float3 m=safePoint(p-v*.5*_Clock.x,_Clock.z);
        float3 q=safePoint(p-sampleGrid(_Velocity,m).xyz*_Clock.x,_Clock.w);
        return weights4(sampleGrid(_MainTex,q),_Recipe);
    }
    // Limited reverse correction preserves thin filaments against repeated filtering.
    float4 finishDye(v2f_img i):SV_Target {
        float3 p=cell(i);
        if(clearance(p)<0)return 0;
        float dt=_Clock.x;
        float3 v=readVoxel(_Velocity,p).xyz;
        float3 back=safePoint(p-v*dt,_Clock.w);
        float4 orig=readVoxel(_Liquid,p);
        float4 predicted=readVoxel(_MainTex,p);
        float4 rev=sampleGrid(_MainTex,safePoint(p+v*dt,_Clock.z));
        float body=saturate(dot(predicted,_Viscosity));
        float4 fix=predicted+(.445+.05*body)*(orig-rev);
        float3 c=floor(toIndex(back));
        float4 lo=1,hi=0;
        [unroll] for(int k=0;k<8;k++){
            float3 s=c+float3(k&1,(k>>1)&1,(k>>2)&1);
            float4 f=readVoxel(_Liquid,toSolver(s));
            lo=min(lo,f);hi=max(hi,f);
        }
        float4 w=weights4(clamp(fix,lo,hi),predicted);
        float blend=step(1.1,_Clock.w-p.y)*step(1.,clearance(p));
        w=lerp(predicted,w,blend);
        float depth=max(0,_Clock.z-p.y);
        float deposit=sourceWeight(p,depth)*exp(-.085*depth*depth)*_Nozzle.z;
        w=lerp(w,_InputDye,1-exp(-dt*86*deposit));
        if(_Velvet.y>.5 && _Velvet.x>.0001){
            // Two neighbouring voxels use the same vector flux. A falling
            // ingredient displaces its own volume of the mixture below.
            float h=spacing();
            float4 above=readVoxel(_Liquid,p+h*Y),below=readVoxel(_Liquid,p-h*Y);
            float4 rates=min(.34,dt*3.55*_Settling/h)*(1-saturate(abs(_Drag.x)));
            float4 incoming=above*rates,outgoing=orig*rates;
            float4 gain=(incoming-orig*dot(incoming,1.0.xxxx))*step(.5,dot(orig,1.0.xxxx));
            float4 loss=(outgoing-below*dot(outgoing,1.0.xxxx))*step(-.5,p.y-h)*step(.5,dot(below,1.0.xxxx));
            w=weights4(max(0,w+gain-loss),w);
            float4 mask=step(.0001,_Settling);
            float bed=(_Clock.z+.5)*dot(_Recipe,mask)*.84;
            float nearBed=1-smoothstep(.31*bed,bed+2.,p.y);
            float wet=dot(w,mask);
            float relax=(1-saturate(abs(_Drag.x)))*dot(w,_Settling)/max(.05263,wet)*nearBed;
            float4 neighbours=readVoxel(_Liquid,p+1.5*X)+readVoxel(_Liquid,p-1.5*X)
                           +readVoxel(_Liquid,p+1.5*Z)+readVoxel(_Liquid,p-1.5*Z);
            float localRatio=max(.25*dot(neighbours,mask),saturate(wet+relax*.36));
            float4 baseMix=weights4(w*(1-mask),_Recipe);
            float4 denseMix=weights4(w*mask,weights4(_Recipe*mask,_Recipe));
            w=lerp(w,lerp(baseMix,denseMix,localRatio),saturate(dt*relax*1.42));
        }
        // The measured recipe remains authoritative; relax the optical solution to it.
        float diffusion=(.006+_Drag.w*.32)*(1-.75*body);
        if(_Velvet.y>.5)diffusion*=.16;
        if(_Velvet.z>.5)diffusion*=dot(.65*w+.35*_Recipe,_BlendRates);
        w=lerp(w,_Recipe,1-exp(-dt*(diffusion+.83*abs(_Drag.x))));
        return weights4(w,_Recipe);
    }
    // Relative optical index from local composition. A uniform drink must
    // have zero internal deflection, even at the ice or free surface.
    float opticalIndex(float4 w){
        return dot(w,_IndexShift);
    }
    float indexTap(float3 p,float center){
        float4 w=readVoxel(_MainTex,p);
        float sum=dot(w,1.0.xxxx);
        return sum>.5?opticalIndex(w/max(sum,.001)):center;
    }
    float4 lensField(v2f_img i):SV_Target {
        float3 p=cell(i);
        float4 w=readVoxel(_MainTex,p);
        float total=dot(w,1.0.xxxx);
        if(total<.5)return 0;
        float center=opticalIndex(w/total);
        // A wider centred stencil softens the interface in one pass.
        float h=spacing()*floor(resolution()/48.+.5);
        float3 pos=float3(indexTap(p+h*X,center),indexTap(p+h*Y,center),indexTap(p+h*Z,center));
        float3 neg=float3(indexTap(p-h*X,center),indexTap(p-h*Y,center),indexTap(p-h*Z,center));
        float3 gradient=(pos-neg)*(.5/h);
        return float4(gradient,0);
    }
    ENDCG
    Pass {
        CGPROGRAM
        #pragma target 4.5
        #pragma only_renderers d3d11
        #pragma vertex vert_img
        #pragma fragment initialize
        ENDCG
    }
    Pass {
        CGPROGRAM
        #pragma target 4.5
        #pragma only_renderers d3d11
        #pragma vertex vert_img
        #pragma fragment predict
        ENDCG
    }
    Pass {
        CGPROGRAM
        #pragma target 4.5
        #pragma only_renderers d3d11
        #pragma vertex vert_img
        #pragma fragment rhs
        ENDCG
    }
    Pass {
        CGPROGRAM
        #pragma target 4.5
        #pragma only_renderers d3d11
        #pragma vertex vert_img
        #pragma fragment jacobi
        ENDCG
    }
    Pass {
        CGPROGRAM
        #pragma target 4.5
        #pragma only_renderers d3d11
        #pragma vertex vert_img
        #pragma fragment projectFlow
        ENDCG
    }
    Pass {
        CGPROGRAM
        #pragma target 4.5
        #pragma only_renderers d3d11
        #pragma vertex vert_img
        #pragma fragment forwardDye
        ENDCG
    }
    Pass {
        CGPROGRAM
        #pragma target 4.5
        #pragma only_renderers d3d11
        #pragma vertex vert_img
        #pragma fragment finishDye
        ENDCG
    }
    Pass {
        CGPROGRAM
        #pragma target 4.5
        #pragma only_renderers d3d11
        #pragma vertex vert_img
        #pragma fragment lensField
        ENDCG
    }

}
 Fallback Off
}
