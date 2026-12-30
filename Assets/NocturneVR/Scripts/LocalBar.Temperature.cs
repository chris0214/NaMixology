using UnityEngine;

namespace NocturneVR {
    public partial class LocalBar {
        [Header("Frost | glass and ice")]
        public bool chilling;
        public Renderer outerGlass;
        [Range(5,38)] public float roomC=23;
        [Range(10,95)] public float humidity=65;
        [Range(1,90)] public float thermalSpeed=1;
        // Water has its own ledger. The four colour channels stay available for ingredients.
        public float glassC,wallC,waterMl,iceMl,condensation,iceRadius;
        private Vector3 fullIce;
        private Material shell;
        private float drainedWater,heatJ,moistureTime,oldSize,lastStrength,dewC;
        private const float IceDose=61; // Water equivalent of the station's 61 mL of reserved capacity
        private void ResetCold(){
            waterMl=drainedWater=heatJ=moistureTime=condensation=0;
            oldSize=0;lastStrength=-1;iceMl=IceDose;iceRadius=.029f;
            glassC=wallC=roomC;
            float gamma=Mathf.Log(Mathf.Clamp(humidity,.01f,100f)*.01f)+17.62f*roomC/(243.12f+roomC);
            dewC=243.12f*gamma/(17.62f-gamma);
            if(outerGlass!=null)shell=InstanceOf(outerGlass);
            if(shell!=null)shell.SetVector("_Dew",Vector4.zero);
            iceRenderer.transform.localScale=fullIce;
            if(!items[8].gameObject.activeSelf)items[8].gameObject.SetActive(true);
        }
        private float Strength(){
            return glassMl<.001f?1:Mathf.Clamp01(1-waterMl/glassMl);
        }
        private Vector4 CupTint(){
            if(waterMl<=0)return Transmission(content[6]);
            Vector4 a=Dye(content[6])*Strength();
            return new Vector4(Mathf.Exp(-a.x),Mathf.Exp(-a.y),Mathf.Exp(-a.z),1);
        }
        private void DiluteOptics(){
            float s=Strength();
            if(Mathf.Abs(s-lastStrength)<.0001f)return;
            for(int i=0;i<4;i++){
                string key=i==0?"_AbsA":i==1?"_AbsB":i==2?"_AbsC":"_AbsD";
                mats[6].SetVector(key,dyes[i]*s);ice.SetVector(key,dyes[i]*s);
            }
            if(hasGrid){
                mats[6].SetVector("_HazeWeights",milkMask*s);
                transport.SetVector("_IndexShift",(indexIOR-Vector4.one*1.333f)*s);
            }
            lastStrength=s;
        }
        // Two lumped heat stores. The ice starts at its melting point.
        // Heat transfer is bounded for small doses and accelerated previews.
        private void Climate(float delta){
            float remaining=delta*Mathf.Clamp(thermalSpeed,1,90);
            float stock=Vol(content[6]);
            for(int j=0;j<24 && remaining>.000001f;j++){
                float dt=Mathf.Min(.25f,remaining);remaining-=dt;
                float capacity=3.85f*glassMl;
                wallC+=(roomC-wallC)*(1-Mathf.Exp(-.0028f*dt));
                if(capacity>.0001f){
                    float contact=Mathf.Clamp01(glassMl/115);
                    float inv=1/108f+1/capacity;
                    float flux=(wallC-heatJ/capacity)*(1-Mathf.Exp(-dt*(.85f+3.2f*contact)*inv))/inv;
                    heatJ+=flux;wallC-=flux/108f;
                    if(dock[0]&&iceMl>0){
                        float conduct=(4.15f+4.7f*spin+2*load)*Mathf.Min(1,glassMl/73)*Mathf.Pow(iceMl/IceDose,.666667f);
                        float loss=Mathf.Min(334*iceMl,Mathf.Max(0,heatJ)*(1-Mathf.Exp(-conduct*dt/capacity)));
                        if(iceMl-loss/334<.0005f)loss=iceMl*334;
                        heatJ=Mathf.Max(0,heatJ-loss);
                        iceMl=Mathf.Max(0,iceMl-loss/334);
                        if(iceMl<.00001f)iceMl=0;
                    }
                    if(pieces[0]>0)MeltServing(6,dt,capacity,glassMl,2.1f+2*spin+load);
                    waterMl=Mathf.Max(0,IceDose-iceMl-drainedWater);glassMl=stock+waterMl;
                    glassC=heatJ/(3.85f*glassMl);
                }
                float wet=Mathf.Clamp01((dewC-wallC)*.19f);
                condensation+=(wet-condensation)*(1-Mathf.Exp(-dt*(wet>condensation?.042f:.012f)));
                moistureTime+=dt*(.24f+.76f*condensation);
            }
            iceRadius=.029f*Mathf.Pow(iceMl/IceDose,1f/3);
            if(iceMl<=0&&dock[0]){
                dock[0]=false;items[8].gameObject.SetActive(false);feet[8].enabled=false;
                if(iceReady){bigRestock=iceDelay;careTimer=Mathf.Max(careTimer,iceDelay+.1f);}
            }
            if(iceMl>0&&dock[0])iceRenderer.transform.localScale=fullIce*(iceRadius/.029f);
            if(shell!=null)shell.SetVector("_Dew",new Vector4(condensation,moistureTime,H(6),wallC));
            DiluteOptics();
        }
    }
}
