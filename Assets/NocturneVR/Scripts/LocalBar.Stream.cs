using UnityEngine;

namespace NocturneVR {
    public partial class LocalBar {
        private Vector3 Mouth(int i){
            if(IsBench(i))return BenchMouth(i);
            if(i==6)return bodies[6].TransformPoint(lowPoint);
            if(i>=12)return bodies[i].TransformPoint(glassLip[i-12]);
            Vector3 axis=bodies[i].up;
            return spouts[i].position+Vector3.ProjectOnPlane(Vector3.down,axis).normalized*(i==4?.0227f:i==5?.016f:Nozzle(i));
        }
        private float Amount(int i){return Vol(content[i])+(i==6?waterMl:cargo[i]);}
        private void Drain(float fraction){
            float k=1-fraction;
            for(int j=0;j<6;j++)bands[j]*=k;
            heatJ*=k;drainedWater+=waterMl*fraction;waterMl*=k;
            gasMl*=k;syrupLeft*=k;freeSyrup*=k;
        }
        private void Launch(int i,float flow,float dt){
            if(i!=sipSlot&&packetCount>=94)return;
            float volume=Amount(i);
            float ratio=Mathf.Min(1,flow*dt/Mathf.Max(volume,.00001f));
            Vector4 dose=content[i]*ratio;
            float water=(i==6?waterMl:cargo[i])*ratio;
            float q=i==6?heatJ*ratio:(i>=4?energy[i]*ratio:3.85f*(hasFinish?Vector4.Dot(degrees,dose):Vol(dose)*20));
            content[i]-=dose;
            if(i==6)Drain(ratio);
            else if(i>=4){cargo[i]-=water;energy[i]-=q;}
            // The assisted rim is already touching the mouth. No free jet or
            // dangling bead should follow the glass back to the pickup root.
            if(i==sipSlot){RecordDrink(i,dose,water);dirty=1;return;}
            Vector3 p=Mouth(i);
            // The low radial vector flips backwards beyond 90 degrees. The
            // mouth axis keeps the stream travelling away from the glass.
            Vector3 dir=bodies[i].up;
            dir.y=0;dir=dir.normalized;
            bool start=source!=i || (p-oldLip).sqrMagnitude>.0625f;
            if(start){
                groupJet++;firstFlow=time;upset=1;pourSeed=Random.Range(0f,200f);
                oldLip=p;mouthSpeed=Vector3.zero;
            }
            Vector3 measured=Vector3.ClampMagnitude((p-oldLip)/dt,3.5f);
            // Reject tracking jitter, but do not ease in from a stationary bottle on the first sweep.
            bool firstMotion=!start&&time-firstFlow<=dt*1.01f;
            float blend=firstMotion?1:1-Mathf.Exp(-dt*19);
            Vector3 previousSpeed=mouthSpeed;
            mouthSpeed=Vector3.Lerp(mouthSpeed,measured,blend);
            if(firstMotion){
                // The first frame has no velocity history. Seed its still-attached
                // samples from the first measured sweep, without changing their mass.
                for(int n=packetCount-1;n>=0&&seriesJet[n]==groupJet;n--)
                    if(insideJet[n]<0&&weightJet[n]>0)velJet[n]+=mouthSpeed;
                previousSpeed=mouthSpeed;
            }
            oldLip=p;lip=p;source=lastSource=i;stopFlow=-1;
            float total=Vol(dose)+water;
            jetMix=dose/Mathf.Max(.000001f,total);
            jetViscosity=Mathf.Clamp01(Vector4.Dot(jetMix,effective));
            float draw=studioMode&&hasFinish?Vector4.Dot(jetMix,drawLength):.8f;
            thread=Mathf.Clamp01(draw*jetViscosity*(.68f+.35f*Mathf.Min(2,Vector4.Dot(jetMix,dragCost))));
            float hold=Mathf.Min(.42f,Mathf.Max(0,.009f+.023f*jetViscosity-Vol(bead)-beadWater)/Mathf.Max(.000001f,total));
            bead+=dose*hold;beadWater+=water*hold;beadHeat+=q*hold;
            Vector3 side=Vector3.Cross(Vector3.up,dir);
            float tremor=.009f*Mathf.Sin(time*21+pourSeed)+.008f*Mathf.Sin(time*9.7f-pourSeed);
            float pulse=1+.043f*Mathf.Sin(16.8f*time+pourSeed)+.031f*Mathf.Sin(29*time);
            exitSpeed=dir*((i>=6?.14f+.00115f*flow:.075f+.0015f*flow)*pulse)+Vector3.down*.18f+side*tremor;
            // Each dose belongs to an interval ending NOW. Start it at that interval's
            // midpoint, not at the current lip followed by another whole frame of travel.
            int samples=Mathf.Min(94-packetCount,Mathf.CeilToInt(dt*55));
            float share=(1-hold)/samples;
            firstNewJet=packetCount;
            for(int s=samples;s>0;s--){
                int k=packetCount++;
                float age=dt*(s-.5f)/samples;
                emitter[k]=i;seriesJet[k]=groupJet;insideJet[k]=-1;lagJet[k]=0;
                dyeJet[k]=dose*share;heatJet[k]=q*share;waterJet[k]=water*share;
                Vector3 carry=Vector3.Lerp(mouthSpeed,previousSpeed,age/dt);
                posJet[k]=p-carry*age;weightJet[k]=flow;ageJet[k]=age;
                velJet[k]=carry+exitSpeed;
            }
            lastFlow=flow;dirty=1;
        }
        private void Detach(){
            float vol=Vol(bead)+beadWater;
            if(vol>.000001f&&packetCount<96){
                int k=packetCount++;
                emitter[k]=source;seriesJet[k]=groupJet;insideJet[k]=-1;
                posJet[k]=lip;velJet[k]=mouthSpeed;ageJet[k]=0;
                dyeJet[k]=bead;heatJet[k]=beadHeat;waterJet[k]=beadWater;
                // Negative weights denote a finite hanging bead, detached by strain or gravity.
                weightJet[k]=-.001f*Mathf.Pow(vol*238.73f,1f/3);
                lagJet[k]=.013f+.12f*thread+.011f*jetViscosity;
            }
            bead=Vector4.zero;beadHeat=beadWater=0;lastFlow=0;source=destination=-1;
        }
        private void Spatter(Vector3 p,float ml,Vector4 tint){
            // Overflow originates above the support, not necessarily above the bar.
            RaycastHit hit;
            if(Physics.Raycast(p,Vector3.down,out hit,6,surfaceLayers,QueryTriggerInteraction.Ignore))
                SurfaceSpot(hit.point,hit.normal,ml,tint);
            else spilled+=ml;
        }
        private void SurfaceSpot(Vector3 p,Vector3 normal,float ml,Vector4 tint){
            if(ml<=.000001f)return;
            spilled+=ml;wetClock=10;spotsChanged=true;
            int prev=(spotNext+13)%14;
            Vector4 old=spots[prev];
            Vector4 plane=spotPlanes[prev];
            Vector3 offset=new Vector3(old.x,plane.w,old.z)-p;
            Vector3 oldNormal=new Vector3(plane.x,plane.y,plane.z);
            if(old.w>0&&time-old.y<.18f&&offset.sqrMagnitude<.00032f&&Mathf.Abs(Vector3.Dot(normal,offset))<.001f&&Vector3.Dot(oldNormal,normal)>.995f){
                float share=ml/(ml+old.w);
                spots[prev]=new Vector4(Mathf.Lerp(old.x,p.x,share),time,Mathf.Lerp(old.z,p.z,share),old.w+ml);
                plane.w=Mathf.Lerp(plane.w,p.y,share);spotPlanes[prev]=plane;
                tint.w=spotInk[prev].w;
                spotInk[prev]=Vector4.Lerp(spotInk[prev],tint,share);
            }else{
                spots[spotNext]=new Vector4(p.x,time,p.z,ml);
                spotPlanes[spotNext]=new Vector4(normal.x,normal.y,normal.z,p.y);
                tint.w=time;
                spotInk[spotNext]=tint;spotNext=(spotNext+1)%14;
            }
        }
        private void Absorb(int j,Vector3 p,Vector3 speed,bool onIce,Vector4 dose,float melt,float thermal){
            float amount=Vol(dose)+melt;
            float accepted=Mathf.Clamp(Capacity(j)-Amount(j),0,amount);
            float part=accepted/Mathf.Max(.0000001f,amount);
            if(amount>accepted){
                Vector3 radial=Vector3.ProjectOnPlane(p-bodies[j].position,bodies[j].up);
                if(radial.sqrMagnitude<.000004f)radial=bodies[j].right;
                Vector3 edge=rimNow[j]+radial.normalized*(Width(j)+.009f);
                Spatter(edge,amount-accepted,Transmission(dose));
            }
            if(accepted<=0)return;
            Vector4 v=dose*part;
            float water=melt*part;
            if(j==6){
                Vector3 loc=bodies[6].InverseTransformPoint(p);loc.y=0;
                float drive=Mathf.Clamp01(speed.magnitude*(.16f+.74f*Mathf.Min(1,accepted*1.4f)));
                float start=heatJ;
                if(Vol(v)>.0000001f)Deposit(v,loc,drive);
                heatJ=start+thermal*part;
                drainedWater-=water;waterMl+=water;
                impactWave=Mathf.Max(impactWave,drive*pourRipple);
                if(!onIce&&pourRipple>0){
                    if(time-rippleLast>.13f||(loc-ripplePoint).sqrMagnitude>.0004f){
                        rippleBorn=time;ripplePoint=loc;rippleDrive=0;
                    }
                    ripplePoint=Vector3.Lerp(ripplePoint,loc,.32f);
                    rippleDrive=Mathf.Lerp(rippleDrive,drive,.35f);rippleLast=time;
                }
                if(onIce&&dock[0]){
                    Vector3 push=bodies[6].InverseTransformDirection(speed);
                    iceKick+=Vector3.ClampMagnitude(push*(accepted/Mathf.Max(4,iceMl)*.76f),.19f);
                    rotationSpeed+=Vector3.Cross(loc-orb,push)*(accepted*7);
                    orbLife=2;
                }
            }else{
                content[j]+=v;cargo[j]+=water;energy[j]+=thermal*part;
                if(IsBench(j))BenchImpact(j,v,accepted);
                else if(j>=12)GlassImpact(j,p,accepted,speed.magnitude,v);
            }
            dirty=1;
        }
        private void Segment(Vector3 a,Vector3 b,float r0,float r1,Vector4 color){
            if(displayCount>=100)return;
            lineA[displayCount]=new Vector4(a.x,a.y,a.z,r0);lineB[displayCount]=new Vector4(b.x,b.y,b.z,r1);
            ink[displayCount]=color;displayCount++;
        }
        // Only trim corners shared by two free spans. Keep the nozzle, the impact
        // and collision-tested elbows fixed, and reserve space for every remaining dose.
        private void FreeSpan(Vector3 a,Vector3 b,float r0,float r1,Vector4 color,int remaining){
            int j=displayCount-1;
            if(j>=0&&displayCount+remaining<97&&lineB[j].w>0&&ink[j].w==0){
                Vector4 from=lineA[j],joint=lineB[j];
                Vector3 prev=new Vector3(from.x,from.y,from.z);
                Vector3 shared=new Vector3(joint.x,joint.y,joint.z);
                Vector3 u=a-prev,v=b-a;
                float lu=u.magnitude,lv=v.magnitude;
                float alignment=Vector3.Dot(u,v);
                if((shared-a).sqrMagnitude<1e-11f&&lu>.0005f&&lv>.0005f&&alignment<.997f*lu*lv){
                    float cut=Mathf.Min(.018f,.32f*Mathf.Min(lu,lv));
                    Vector4 lo=Vector4.Lerp(joint,from,cut/lu);
                    lineB[j]=lo;
                    a+=v*(cut/lv);
                    float radius=Mathf.Lerp(r0,r1,cut/lv);
                    // On a sudden change of direction, round the corner with a
                    // local quadratic. Keep it inside the two trimmed spans.
                    Vector3 start=new Vector3(lo.x,lo.y,lo.z);
                    if(alignment<.866f*lu*lv&&displayCount+remaining<94){
                        Vector3 last=start;
                        float lastWidth=lo.w;
                        for(int h=1;h<=3;h++){
                            float t=.25f*h,s=1-t;
                            Vector3 point=s*s*start+2*s*t*shared+t*t*a;
                            float width=s*s*lo.w+2*s*t*r0+t*t*radius;
                            Segment(last,point,lastWidth,width,color);
                            last=point;lastWidth=width;
                        }
                        Segment(last,a,lastWidth,radius,color);
                    }else Segment(start,a,lo.w,radius,color);
                    r0=radius;
                }
            }
            Segment(a,b,r0,r1,color);
        }
        private void ShowFlight(){
            bool visible=displayCount>0||wetClock>0;
            if(motionRenderer.enabled!=visible)motionRenderer.enabled=visible;
            if(!visible)return;
            flightMat.SetVector("_Flight",new Vector4(displayCount,time,transform.position.y,splashes));
            if(displayCount>0){
                flightMat.SetVectorArray("_From",lineA);
                flightMat.SetVectorArray("_To",lineB);
                flightMat.SetVectorArray("_ColorJet",ink);
            }
            // Existing puddles animate from _Flight.y alone.
            if(spotsChanged){
                flightMat.SetVectorArray("_Spots",spots);
                flightMat.SetVectorArray("_SpotPlanes",spotPlanes);
                flightMat.SetVectorArray("_DyeSpots",spotInk);
                spotsChanged=false;
            }
        }
    }
}
