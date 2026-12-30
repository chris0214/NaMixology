using UnityEngine;
using VRC.SDKBase;

namespace NocturneVR {
    public partial class LocalBar {
        // Keep the 32 original BarGrip indices stable. The second pickup bank is
        // sparse: eight trays, up to six pieces per drink. No runtime instantiation.
        [Header("酒饰 | 备料盒")]
        [Range(.01f,.08f)] public float garnishAssist=.031f;
        [HideInInspector] public Mesh[] garnishMeshes;
        [HideInInspector] public Material[] garnishLooks;
        [HideInInspector] public string[] garnishNames;
        [HideInInspector] public int[] garnishModes;
        [HideInInspector] public float[] garnishSize;
        [HideInInspector] public Vector3[] garnishBounds,garnishCenter;
        [HideInInspector] public Transform[] garnishStock,garnishPans,rimDishes;
        [HideInInspector] public Renderer[] rimBands;
        [HideInInspector] public Renderer gardenSigns,gardenLights,gardenWells;
        [HideInInspector] public Vector4[] stockRest;
        [HideInInspector] public Vector3[] stemFit;
        [HideInInspector] public Quaternion[] stockRotation;
        [HideInInspector] public int drawer,carriedGarnish;
        [HideInInspector] public int[] onCup=new int[32],kindOf=new int[32],inPan=new int[8];
        [HideInInspector] public int[] rimStyle=new int[4];
        private Material signMat,ledMat,panMat;
        private bool gardenReady;
        private int[] seatIndex=new int[32],slotsUsed=new int[24];
        private float[] seatsYaw=new float[32];
        private int[] dipTray=new int[4];
        private float[] dipAngle=new float[4],dipTime=new float[4],zestAt=new float[4];
        private Vector3[] dipAxis=new Vector3[4];
        private int mountedCount,threaded,emptyPans;
        private bool[] seatChanged=new bool[4];
        private Vector3[] lastServing=new Vector3[4],lastNormal=new Vector3[4];
        private Quaternion[] lastDirection=new Quaternion[4];
        private float[] lastLevel=new float[4];
        [HideInInspector] public int[] onPick=new int[32];
        private float[] pegX=new float[32];
        private int GlassSlot(int n){return n==0?6:11+n;}
        private int CupKey(int s){return s==6?0:s-11;}
        private void PrepareGarden(){
            gardenReady=garnishStock!=null&&garnishStock.Length==32&&garnishMeshes!=null&&garnishMeshes.Length==64;
            if(!gardenReady)return;
            signMat=InstanceOf(gardenSigns);ledMat=InstanceOf(gardenLights);panMat=InstanceOf(gardenWells);
            for(int i=0;i<32;i++)if(manualGrip)
                garnishStock[i].GetComponent<VRC_Pickup>().AutoHold=VRC_Pickup.AutoHoldMode.No;
        }
        private void ResetGarden(){
            if(!gardenReady)return;
            carriedGarnish=mountedCount=threaded=drawer=0;
            for(int k=0;k<4;k++){
                rimStyle[k]=dipTray[k]=-1;dipTime[k]=0;zestAt[k]=-60;
                rimBands[k].enabled=false;
            }
            for(int j=0;j<24;j++)slotsUsed[j]=-1;
            for(int j=0;j<32;j++){
                onCup[j]=-4;onPick[j]=kindOf[j]=seatIndex[j]=-1;
                if(j>=8)garnishStock[j].gameObject.SetActive(false);
            }
            for(int bin=0;bin<8;bin++)inPan[bin]=-1;
            DisplayGarden();
        }
        public void TurnDrawer(int direction){
            Prepare();
            if(!gardenReady)return;
            drawer=(drawer+(direction>0?1:6))%7;
            DisplayGarden();
        }
        private void DisplayGarden(){
            signMat.SetFloat("_Page",drawer);
            ledMat.SetFloat("_Page",drawer);panMat.SetFloat("_Page",drawer);
            for(int bin=0;bin<8;bin++)FillPan(bin);
        }
        // onCup -4 reserve, -3 on a handheld pick, -2 display, -1 in hand, otherwise owning vessel.
        private void FillPan(int bin){
            int j=inPan[bin];
            if(j<0){
                for(int i=0;i<32;i++)if(onCup[i]==-4){j=i;break;}
                // All available portions can be on drinks or in players' hands.
                // Hide the baked contact shade until this well really refills.
                if(j<0){
                    emptyPans|=1<<bin;
                    panMat.SetFloat("_EmptyPans",emptyPans);
                    return;
                }
            }
            if((emptyPans&(1<<bin))!=0){
                emptyPans&=~(1<<bin);
                panMat.SetFloat("_EmptyPans",emptyPans);
            }
            int id=drawer*8+bin;
            Transform item=garnishStock[j];
            inPan[bin]=j;onCup[j]=-2;kindOf[j]=id;
            Transform model=item.GetChild(0);
            model.GetComponent<MeshFilter>().sharedMesh=garnishMeshes[id];
            model.GetComponent<Renderer>().sharedMaterial=garnishLooks[id];
            var grab=item.GetComponent<VRC_Pickup>();
            grab.InteractionText=garnishNames[id];
            var hit=item.GetComponent<BoxCollider>();
            Vector4 rest=stockRest[id];
            model.localRotation=stockRotation[id];
            model.localScale=Vector3.one*rest.w;
            model.localPosition=new Vector3(rest.x,rest.y-.016f,rest.z);
            var pan=garnishPans[bin];
            item.position=pan.position+pan.up*.016f;
            item.rotation=pan.rotation;
            hit.center=Vector3.zero;hit.size=new Vector3(.064f,.044f,.060f);
            if(!item.gameObject.activeSelf)item.gameObject.SetActive(true);
        }
        // A loaded pick can be moved as one. Each fruit still owns a seat,
        // so separating it or washing one drink never affects another.
        private void DetachSeat(int j){
            seatChanged[seatIndex[j]/6]=true;
            slotsUsed[seatIndex[j]]=-1;seatIndex[j]=-1;mountedCount--;
        }
        private bool SkewerFruit(int id){
            return (id>=18&&id<=23)||id==25||(id>=42&&id<=44);
        }
        private void TrySkewer(int j,int n,Vector3 point){
            float best=.035f;
            for(int k=n*6;k<n*6+6;k++){
                int pick=slotsUsed[k];
                if(pick<0||garnishModes[kindOf[pick]]!=4)continue;
                Vector3 p=garnishStock[pick].InverseTransformPoint(point);
                if(Mathf.Abs(p.x)>.056f||Mathf.Abs(p.z)>.026f||p.y<-.016f||p.y>.084f)continue;
                for(int peg=-1;peg<=1;peg++){
                    float x=peg*.0265f;
                    float d=Mathf.Abs(p.x-x)+Mathf.Abs(p.z)*.31f;
                    if(d>=best)continue;
                    bool free=true;
                    for(int l=n*6;l<n*6+6;l++){
                        int other=slotsUsed[l];
                        if(other>=0&&other!=j&&onPick[other]==pick&&Mathf.Abs(pegX[other]-x)<.001f)free=false;
                    }
                    if(free){best=d;onPick[j]=pick;pegX[j]=x;}
                }
            }
            if(onPick[j]>=0){
                threaded++;
                if(kindOf[j]==42)garnishStock[j].GetChild(0).localPosition=Vector3.up*.004f;
            }
        }
        private void FollowPeg(int j){
            var pin=garnishStock[onPick[j]];
            var fruit=garnishStock[j];
            fruit.position=pin.position+pin.right*pegX[j];
            fruit.rotation=pin.rotation*Quaternion.Euler(0,pegX[j]*810f,0);
        }
        private void TakeGarnish(int j){
            if(!gardenReady||j<0||j>=32||onCup[j]==-4||onCup[j]==-1)return;
            int bin=-1;
            if(onCup[j]==-2){
                for(int i=0;i<8;i++)if(inPan[i]==j){bin=i;inPan[i]=-1;break;}
            }else{
                if(onCup[j]>=0)DetachSeat(j);
                if(onPick[j]>=0){onPick[j]=-1;threaded--;}
                if(garnishModes[kindOf[j]]==4&&threaded>0){
                    for(int t=0;t<32;t++)if(onPick[t]==j){
                        DetachSeat(t);onCup[t]=-3;
                    }
                }
            }
            carriedGarnish++;onCup[j]=-1;dirty=1;
            int id=kindOf[j];
            Transform item=garnishStock[j],model=item.GetChild(0);
            model.localPosition=Vector3.zero;model.localScale=Vector3.one;model.localRotation=Quaternion.identity;
            BoxCollider box=item.GetComponent<BoxCollider>();
            box.size=Vector3.Max(Vector3.one*.022f,garnishBounds[id]);box.center=garnishCenter[id];
            if(bin>=0)FillPan(bin);
        }
        private void StoreGarnish(int j){
            if(onCup[j]>=0)DetachSeat(j);
            if(onPick[j]>=0){onPick[j]=-1;threaded--;}
            onCup[j]=-4;seatIndex[j]=kindOf[j]=-1;
            garnishStock[j].gameObject.SetActive(false);
            for(int bin=0;bin<8;bin++)if(inPan[bin]<0){FillPan(bin);break;}
        }
        private void ClearGardenCup(int s){
            if(!gardenReady||(s!=6&&!IsGlass(s)))return;
            int n=CupKey(s);
            for(int k=n*6;k<n*6+6;k++)if(slotsUsed[k]>=0)StoreGarnish(slotsUsed[k]);
            rimStyle[n]=dipTray[n]=-1;dipTime[n]=0;zestAt[n]=-60;
            rimBands[n].enabled=false;
        }
        private int GardenTarget(Vector3 point){
            float nearest=1;int best=-1;
            for(int n=0;n<4;n++){
                int s=GlassSlot(n);Transform cup=bodies[s];
                if(cup.up.y<.48f)continue;
                Vector3 q=cup.InverseTransformPoint(point);
                float h=q.y-Rim(s);
                if(h>.128f||h<-.145f||q.y<-.008f)continue;
                float r=Width(s)+garnishAssist;
                float d=q.x*q.x+q.z*q.z;
                if(d>r*r||d>=nearest)continue;
                nearest=d;best=s;
            }
            return best;
        }
        private void PlaceGarnish(int j){
            if(!gardenReady||j<0||j>=32||onCup[j]!=-1)return;
            carriedGarnish--;dirty=1;
            Vector3 pos=garnishStock[j].position;
            int s=GardenTarget(pos);
            int id=kindOf[j],mode=garnishModes[id];
            int n=s<0?0:CupKey(s);
            int cluster=0;
            if(mode==4&&threaded>0){
                for(int p=0;p<32;p++)if(onPick[p]==j)cluster++;
            }
            int open=0;
            if(s>=0)for(int p=n*6;p<n*6+6;p++)if(slotsUsed[p]<0)open++;
            if(open<=cluster){
                if(cluster>0)for(int p=0;p<32;p++)if(onPick[p]==j)StoreGarnish(p);
                StoreGarnish(j);return;
            }
            Vector3 loc=bodies[s].InverseTransformPoint(pos);
            float angle=loc.x*loc.x+loc.z*loc.z<.00004f?-.88f:Mathf.Atan2(loc.x,-loc.z);
            int best=-1;float score=-100;
            for(int k=0;k<6;k++){
                int slot=n*6+k;
                if(slotsUsed[slot]>=0)continue;
                float a=(k+.5f)*1.04719755f;
                float merit=Mathf.Cos(a-angle);
                // Prefer a free neighbour on each side of a bulky piece.
                for(int l=n*6;l<n*6+6;l++){
                    int other=slotsUsed[l];if(other<0||onPick[other]>=0)continue;
                    int type=kindOf[other];
                    float gap=(garnishSize[type]+garnishSize[id])/Width(s);
                    float alignment=Mathf.Cos(a-seatsYaw[other]);
                    if(alignment>.42f)merit-=Mathf.Clamp01(gap-.34f)*1.64f;
                    if(mode==4&&garnishModes[type]==4)merit-=Mathf.Abs(alignment);
                }
                if(merit>score){score=merit;best=slot;}
            }
            if(best<0){StoreGarnish(j);return;}
            seatChanged[n]=true;
            onCup[j]=s;seatIndex[j]=best;slotsUsed[best]=j;
            seatsYaw[j]=((best%6)+.5f)*1.04719755f;mountedCount++;
            if(SkewerFruit(id))TrySkewer(j,n,pos);
            if(onPick[j]>=0)FollowPeg(j);
            else FollowPiece(j,s);
            if(cluster>0){
                for(int t=0;t<32;t++)if(onPick[t]==j){
                    for(int k=n*6;k<n*6+6;k++)if(slotsUsed[k]<0){
                        slotsUsed[k]=t;onCup[t]=s;seatIndex[t]=k;mountedCount++;
                        seatsYaw[t]=seatsYaw[j];FollowPeg(t);break;
                    }
                }
            }
        }
        private void FollowPiece(int j,int s){
            int id=kindOf[j],mode=garnishModes[id];
            Transform cup=bodies[s];
            float a=seatsYaw[j],r=Width(s),h=Rim(s);
            float floor=s==6?.014f:wareSize[s-8].x;
            Vector3 radial=new Vector3(Mathf.Sin(a),0,-Mathf.Cos(a));
            Quaternion turnTo=Quaternion.LookRotation(-radial,Vector3.up);
            float radius=r+.001f,y=h,scale=1;
            Quaternion angle=Quaternion.identity;
            if(mode==0){
                if(id<12){
                    // The slit points down local Y. Aim it along the wall,
                    // measured over the length actually engaged in the fruit.
                    float depth=id<6?.013f:.008f;
                    float slope=Mathf.Atan2(r-InnerRadius(s,h-depth),depth)*Mathf.Rad2Deg;
                    if(s!=6)radius=(r+WareOuter(s-8,h))*.5f;
                    angle=Quaternion.AngleAxis(-slope,Vector3.right)*Quaternion.Euler(0,90,0);
                }
                else if(id==15)y+=.011f;
                else if(id==39||id==41){y+=.004f;angle=Quaternion.Euler(-37,0,0);}
                else if(id>=18){y+=.006f;angle=Quaternion.Euler(-11,45,0);}
            }else if(mode==1||mode==2){
                // Follow each vessel's actual liquid plane. A dry cone supports
                // the piece at the first section where its footprint fits.
                float size=garnishSize[id];
                float thickness=mode==1?Mathf.Min(.006f,size*.48f):size;
                Vector3 normal=s==6?faceNormal:glassUp[s-12];
                float level=s==6?faceD:glassPlane[s-12];
                if(Amount(s)<.001f){normal=Vector3.up;level=floor;}
                float reach=Mathf.Max(0,r-size-.001f);
                radius=Mathf.Min(reach,r*.55f);
                float surface=(level-Vector3.Dot(normal,radial)*radius)/Mathf.Max(.35f,normal.y);
                y=mode==1?Mathf.Clamp(surface-.001f,floor+thickness,h-.0005f):floor+thickness;
                if(s!=6){
                    for(int trial=0;trial<4;trial++){
                        float gap=size-WareRadius(s-8,y-.36f*thickness);
                        if(gap<0)break;
                        y=Mathf.Min(y+gap+.001f,h-.001f);
                    }
                    radius=Mathf.Clamp(WareRadius(s-8,y)-size-.001f,0,radius);
                }
                if(mode==1&&normal.y>.42f&&Amount(s)>1){
                    y=Mathf.Clamp((level-Vector3.Dot(normal,radial)*radius)/normal.y-.001f,y-.002f,h);
                    angle=Quaternion.FromToRotation(Vector3.up,normal)*turnTo;
                    turnTo=Quaternion.identity;
                }
                if(id==16)scale=Mathf.Min(1,r/.052f);
            }else if(mode==3){
                Vector3 fit=stemFit[CupKey(s)*56+id];
                radius=fit.x;y=fit.y;
                angle=Quaternion.Euler(-fit.z,0,0);
            }else{
                radius=0;y+=rimStyle[CupKey(s)]<0?.00115f:.003f;
                for(int k=(seatIndex[j]/6)*6;k<seatIndex[j];k++){
                    int other=slotsUsed[k];if(other>=0&&garnishModes[kindOf[other]]==4)y+=.003f;
                }
            }
            Transform item=garnishStock[j];
            item.position=cup.TransformPoint(radial*radius+Vector3.up*y);
            item.rotation=cup.rotation*turnTo*angle;
            if(id==16)item.GetChild(0).localScale=Vector3.one*scale;
        }
        private void FollowGarden(){
            if(!gardenReady||(mountedCount==0&&threaded==0))return;
            bool moved=false;
            for(int n=0;n<4;n++){
                int s=GlassSlot(n);
                Transform cup=bodies[s];
                Vector3 point=cup.position;
                Quaternion rotation=cup.rotation;
                Vector3 normal=n==0?faceNormal:glassUp[n-1];
                float level=Amount(s)<.001f?-1:n==0?faceD:glassPlane[n-1];
                bool changed=seatChanged[n]||(point-lastServing[n]).sqrMagnitude>1e-10f||
                    Mathf.Abs(Quaternion.Dot(rotation,lastDirection[n]))<.9999999f;
                // Static decorations only move with the vessel. Surface riders
                // may still move after the vessel stops or the ice melts.
                bool wave=Mathf.Abs(level-lastLevel[n])>.000025f||
                    (level>0&&(normal-lastNormal[n]).sqrMagnitude>1e-7f);
                if(!changed&&!wave)continue;
                if(changed){moved=true;lastServing[n]=point;lastDirection[n]=rotation;seatChanged[n]=false;}
                lastLevel[n]=level;lastNormal[n]=normal;
                for(int k=n*6;k<n*6+6;k++){
                    int j=slotsUsed[k];
                    if(j>=0&&onPick[j]<0&&(changed||garnishModes[kindOf[j]]==1))FollowPiece(j,s);
                }
            }
            if(threaded>0&&(moved||carriedGarnish>0))
                for(int t=0;t<32;t++)if(onPick[t]>=0)FollowPeg(t);
        }
        private int NearDish(Vector3 p,float low,float high){
            for(int m=0;m<4;m++){
                Vector3 d=p-rimDishes[m].position;
                if(d.y>=low&&d.y<=high&&d.x*d.x+d.z*d.z<.0036f)return m;
            }
            return -1;
        }
        private void CoatGlass(int s,int id,bool half){
            int n=CupKey(s);
            int pattern=56+id+(half?4:0);
            var band=rimBands[n];
            if(rimStyle[n]==pattern)return;
            rimStyle[n]=pattern;seatChanged[n]=true;
            band.GetComponent<MeshFilter>().sharedMesh=garnishMeshes[pattern];
            band.sharedMaterial=garnishLooks[56+id];
            band.transform.localPosition=Vector3.up*Rim(s);
            float k=(Width(s)+.00085f)/.0407f;
            band.transform.localScale=new Vector3(k,1,k);
            band.enabled=true;
        }
        private void DipGarden(float dt){
            // Brush the rim with fresh citrus for a quicker wet dip. A turn
            // through a quarter revolution rolls the rest of the rim in the dish.
            if(carriedGarnish>0){
                for(int j=0;j<32;j++){
                    if(onCup[j]!=-1||kindOf[j]>=12)continue;
                    Vector3 at=garnishStock[j].position;
                    int glass=GardenTarget(at);if(glass<0)continue;
                    Vector3 p=bodies[glass].InverseTransformPoint(at);
                    float r=Mathf.Sqrt(p.x*p.x+p.z*p.z);
                    if(Mathf.Abs(p.y-Rim(glass))<.023f&&Mathf.Abs(r-Width(glass))<.018f)
                        zestAt[CupKey(glass)]=time;
                }
            }
            for(int n=0;n<4;n++){
                int s=GlassSlot(n);
                if(!held[s]||Tilt(s)>-.65f||Amount(s)>.05f){
                    dipTray[n]=-1;continue;
                }
                Transform cup=bodies[s];
                int dish=NearDish(cup.position+cup.up*Rim(s),-.033f,.021f);
                if(dish!=dipTray[n]){
                    dipTime[n]=dipAngle[n]=0;dipTray[n]=dish;dipAxis[n]=cup.right;
                }
                if(dish<0)continue;
                dipTime[n]+=dt;dipAngle[n]=Mathf.Max(dipAngle[n],Vector3.Angle(dipAxis[n],cup.right));
                if(dipTime[n]>(time-zestAt[n]<12?.065f:.2f))
                    CoatGlass(s,dish,dipAngle[n]<85);
            }
        }
        private bool DropOnDish(int s){
            if(s!=6&&!IsGlass(s))return false;
            int n=CupKey(s);
            // Inverted release after a dip keeps the exact partial finish.
            if(dipTray[n]>=0&&Tilt(s)<-.65f){
                dipTray[n]=-1;Home(s);return true;
            }
            if(Tilt(s)<.6f||Amount(s)>.05f)return false;
            int dish=NearDish(items[s].position,-.035f,.146f);
            if(dish<0)return false;
            CoatGlass(s,dish,rimStyle[n]==56+dish);
            Home(s);return true;
        }
    }
}
