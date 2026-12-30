using UnityEngine;

namespace NocturneVR {
    public partial class LocalBar {
        [Header("冰桶与冰夹")]
        [Tooltip("冰完全融化后，原取用位补冰的等待秒数。")]
        [Range(.5f,30)] public float iceDelay=2.5f;
        [HideInInspector] public Transform leftJaw,rightJaw;
        [HideInInspector] public int tongSlot=-1;
        [HideInInspector] public float freshIceMl;
        private bool iceReady,clamping;
        private int iceCount=5;
        private float[] restock=new float[13];
        private float bigRestock;
        // Water equivalent in mL. The chips are handled together as a single portion.
        private float PieceDose(int c){return c<5?SmallDose:c<9?15.2f:7.2f;}
        private float FootRatio(int c){return c<5?1:c<9?.01275f/.01554f:.90f;}
        private float ColdFoot(int c){return SmallRadius(c)*FootRatio(c);}
        private float ColdArea(int c){
            return (c<5?1:c<9?.9f:2.35f)*Mathf.Pow(cubeMl[c]/PieceDose(c),.666667f);
        }
        private void SpentIce(int c){
            int s=IceSlot(c);
            UndockWare(s);items[s].gameObject.SetActive(false);feet[s].enabled=false;
            if(iceReady){
                restock[c]=iceDelay;careTimer=Mathf.Max(careTimer,iceDelay+.1f);
            }
        }
        private void StockIce(int c){
            int s=IceSlot(c);
            if(held[s]||s==tongSlot)return;
            UndockWare(s);
            freshIceMl+=PieceDose(c)-cubeMl[c];cubeMl[c]=PieceDose(c);restock[c]=0;
            serviceIce[c].transform.localScale=cubeScale[c];
            items[s].gameObject.SetActive(true);Home(s);
        }
        private void StockGlacier(){
            if(held[8])return;
            dock[0]=false;freshIceMl+=IceDose-iceMl;iceMl=IceDose;
            drainedWater=-waterMl;iceRadius=.029f;bigRestock=0;
            iceRenderer.transform.localScale=fullIce;items[8].gameObject.SetActive(true);Home(8);
        }
        private bool SeatRocks(int s){
            if(!IsSmallIce(s)||!CanSeatIce(6,IceIndex(s)))return false;
            Vector3 p=bodies[6].InverseTransformPoint(items[s].position);
            if(p.y<.01f||p.y>.202f||p.x*p.x+p.z*p.z>.0025f)return false;
            SeatIce(6,IceIndex(s));
            return true;
        }
        // One heat budget per vessel. Remove spent pieces backwards so
        // compaction never skips another piece finishing in the same tick.
        private void MeltServing(int s,float dt,float capacity,float ml,float conduct){
            int n=CupKey(s),row=n*IceLimit;
            float area=0;
            for(int i=0;i<pieces[n];i++)area+=ColdArea(seated[row+i]);
            if(area<=0)return;
            float heat=Mathf.Max(0,s==6?heatJ:energy[s]);
            float flux=heat*(1-Mathf.Exp(-conduct*Mathf.Min(1,ml/40)*area*dt/capacity));
            float melt=0;
            for(int j=pieces[n]-1;j>=0;j--){
                int c=seated[row+j];
                float part=Mathf.Min(cubeMl[c],flux*ColdArea(c)/(334*area));
                // A near-invisible remnant must not occupy a seat. Account
                // for the final drop as water before scheduling a refill.
                if(cubeMl[c]-part<.004f)part=cubeMl[c];
                cubeMl[c]-=part;melt+=part;
                if(cubeMl[c]<=0)SpentIce(c);
            }
            heat=Mathf.Max(0,heat-334*melt);
            if(s==6){heatJ=heat;drainedWater-=melt;}
            else{energy[s]=heat;cargo[s]+=melt;}
        }
        private void ReturnCupIce(int s){
            if(s==6&&dock[0])StockGlacier();
            for(int c=0;c<iceCount;c++)if(iceOwner[c]==s)StockIce(c);
        }
        // Falling pickups only hit the environment. A portion explicitly
        // declined by a full or covered vessel would otherwise fall through
        // the glass, look attached and become hard to retrieve. Preserve its
        // remaining mass by returning it without a stock refill.
        private bool ReturnRejectedIce(int slot){
            if(slot!=8&&!IsSmallIce(slot))return false;
            for(int i=0;i<6;i++){
                int g=i<4?GlassSlot(i):i==4?5:18;
                Vector3 p=bodies[g].InverseTransformPoint(items[slot].position);
                float r=Width(g)+.012f;
                if(p.y<0||p.y>Rim(g)+.11f||p.x*p.x+p.z*p.z>r*r)continue;
                Home(slot);return true;
            }
            return false;
        }
        // Reach down through an open rim only when intentionally centred
        // over that vessel. A lateral pass alongside a cup must not steal ice.
        private int IceAtRim(Vector3 tipPoint){
            for(int i=0;i<6;i++){
                int g=i<4?GlassSlot(i):i==4?5:18;
                if((g==5&&sealedTin)||filterOn==g||Tilt(g)<.65f)continue;
                Vector3 p=bodies[g].InverseTransformPoint(tipPoint);
                float floor=g==6?.014f:wareSize[i<4?g-8:BenchProfile(g)].x;
                if(p.y<floor||p.y>Rim(g)+.054f)continue;
                float r=Mathf.Min(Width(g),InnerRadius(g,p.y))-.002f;
                if(r<=0||p.x*p.x+p.z*p.z>r*r)continue;
                if(g==6&&dock[0])return 8;
                int best=-1;
                float score=100;
                for(int c=0;c<iceCount;c++){
                    if(iceOwner[c]!=g||cubeMl[c]<=0)continue;
                    int slot=IceSlot(c);
                    Vector3 d=bodies[g].InverseTransformPoint(items[slot].position);
                    float cost=(d.x-p.x)*(d.x-p.x)+(d.z-p.z)*(d.z-p.z)-.05f*d.y;
                    if(cost<score){score=cost;best=slot;}
                }
                return best;
            }
            return -1;
        }
        private void JawPose(bool closed){
            float angle=closed?4.1f:0;
            leftJaw.localRotation=Quaternion.AngleAxis(angle,Vector3.forward);
            rightJaw.localRotation=Quaternion.AngleAxis(-angle,Vector3.forward);
        }
        private void ClampIce(bool desktop){
            if(!held[23]||clamping)return;
            clamping=true;JawPose(true);
            Vector3 tipPoint=items[23].TransformPoint(Vector3.up*.015f);
            tongSlot=IceAtRim(tipPoint);
            float nearest=desktop?.123f*.123f:.071f*.071f;
            if(tongSlot<0)for(int c=0;c<iceCount;c++){
                int s=IceSlot(c);
                if(iceOwner[c]>=0||held[s]||cubeMl[c]<=0||!items[s].gameObject.activeSelf)continue;
                Vector3 d=items[s].position-tipPoint;
                if(d.sqrMagnitude>=nearest)continue;
                nearest=d.sqrMagnitude;tongSlot=s;
            }
            if(tongSlot<0)return;
            if(tongSlot==8)dock[0]=false;else UndockWare(tongSlot);
            TakeFromStation(tongSlot);dirty=1;
            falling[tongSlot]=false;awayTime[tongSlot]=0;feet[tongSlot].enabled=false;
            items[tongSlot].GetComponent<Collider>().enabled=false;
            FollowTongs();
        }
        private void FollowTongs(){
            items[tongSlot].position=items[23].TransformPoint(Vector3.up*.015f);
            items[tongSlot].rotation=items[23].rotation;
        }
        private void DropLoad(){
            clamping=false;JawPose(false);
            if(tongSlot<0)return;
            FollowTongs();
            int s=tongSlot;tongSlot=-1;
            items[s].GetComponent<Collider>().enabled=true;
            dirty=1;
            if(ServiceDrop(s)||SeatTool(s)||DockWare(s)||SeatRocks(s)||BinReturn(s))return;
            if(s==8&&pieces[0]==0){
                Vector3 p=bodies[6].InverseTransformPoint(items[s].position);
                if(p.y>.01f&&p.y<.20f&&p.x*p.x+p.z*p.z<.0025f){
                    dock[0]=true;PlaceIce(p);Garnish();return;
                }
            }
            if(ReturnRejectedIce(s))return;
            if(placeOnDrop){falling[s]=true;fallSpeed[s]=0;}else Home(s);
        }
        private bool BinReturn(int s){
            if(!IsSmallIce(s)&&s!=8)return false;
            Vector3 p=transform.InverseTransformPoint(items[s].position);
            for(int bin=24;bin<=28;bin+=4){
                Vector3 d=p-(homes[bin]+homes[bin+3])*.5f;
                if(d.y<-.11f||d.y>.15f||d.x*d.x+d.z*d.z>.005625f)continue;
                if(s==8)StockGlacier();else StockIce(IceIndex(s));
                return true;
            }
            return false;
        }
        private void Replenish(float dt){
            if(bigRestock>0){
                bigRestock-=dt;
                if(bigRestock<=0)StockGlacier();
            }
            for(int c=0;c<iceCount;c++)if(restock[c]>0){
                restock[c]-=dt;
                if(restock[c]<=0)StockIce(c);
            }
        }
    }
}
