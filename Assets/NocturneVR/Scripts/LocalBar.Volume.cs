using UnityEngine;

namespace NocturneVR {
    public partial class LocalBar {
        public RenderTexture[] basin;
        public Material transport;
        private bool hasGrid,gridReady;
        private float gridTime,stepSum,oldSurface,quiet;
        private Vector4 injected;
        private void MoveGrid(int src,int dst,int pass){
#if !COMPILER_UDONSHARP
            if(!Application.isPlaying){
                Graphics.Blit(basin[src],basin[dst],transport,pass);
                return;
            }
#endif
            VRC.SDKBase.VRCGraphics.Blit(basin[src],basin[dst],transport,pass);
        }
        private void BindDye(){
            mats[6].SetTexture("_Chromatic",basin[0]);
            ice.SetTexture("_Chromatic",basin[0]);
        }
        private void GridReset(){
            hasGrid=transport!=null && basin!=null && basin.Length==6;
            if(hasGrid)for(int i=0;i<6;i++)if(basin[i]==null)hasGrid=false;
            gridReady=false;stepSum=quiet=gridTime=0;injected=Vector4.zero;
            mats[6].SetFloat("_Volume",0);
            ice.SetFloat("_Volume",0);
            if(!hasGrid)return;
            int cells=basin[0].width/8;
            if(cells!=64 && cells!=96 && cells!=128){hasGrid=false;return;}
            for(int j=0;j<6;j++)if(basin[j].width!=cells*8 || basin[j].height!=cells*cells/8){hasGrid=false;return;}
            mats[6].SetFloat("_Cells",cells);
            ice.SetFloat("_Cells",cells);
            transport.SetFloat("_Cells",cells);
            BindDye();
            mats[6].SetTexture("_LensField",basin[5]);
            ice.SetTexture("_LensField",basin[5]);
            mats[6].SetVector("_HazeWeights",milkMask);
            mats[6].SetFloat("_CustomDrink",studioMode?1:0);
            transport.SetVector("_HazeWeights",milkMask);
            transport.SetVector("_BlendRates",studioMode?spread:Vector4.one);
            transport.SetVector("_IndexShift",studioMode?indexIOR-Vector4.one*1.333f:(density-Vector4.one)*.29f);
            for(int i=0;i<4;i++){
                string key=i==0?"_AbsA":i==1?"_AbsB":i==2?"_AbsC":"_AbsD";
                mats[6].SetVector(key,dyes[i]);ice.SetVector(key,dyes[i]);
            }
        }
        // Integrate the actual doses received since the last solver tick, including
        // the tail of the stream. Quantities in content[] remain independent of the GPU.
        private void GridStep(float dt){
            if(!useVolume || !hasGrid || glassMl<.005f){
                if(gridReady){mats[6].SetFloat("_Volume",0);ice.SetFloat("_Volume",0);}
                gridReady=false;injected=Vector4.zero;stepSum=quiet=0;sheetInput=0;sheetMoment=Vector3.zero;return;
            }
            stepSum+=dt;
            if(stepSum<.0329f && gridReady)return;
            dt=Mathf.Min(.053f,stepSum);stepSum=0;gridTime+=dt;
            float added=Vol(injected);
            if(cascade){
                Vector3 fromWall=sheetMoment/Mathf.Max(.000001f,sheetInput);
                float weight=Mathf.Clamp01(sheetInput/Mathf.Max(.000001f,added));
                transport.SetVector("_WallInput",new Vector4(fromWall.x,fromWall.z,weight,time));
                sheetInput=0;sheetMoment=Vector3.zero;
            }
            bool disturbed=added>.00001f || spin>.012f || slosh.sqrMagnitude>.0001f || agitation>.13f;
            if(!velvetMenu && quiet>19 && disturbed)gridReady=false;
            quiet=disturbed?0:quiet+dt;
            Vector4 recipe=content[6]/Mathf.Max(.00001f,Vol(content[6]));
            float surface=Mathf.Max(.03f,(H(6)-.014f)*800-.5f);
            Vector3 b=bodies[6].InverseTransformPoint(items[8].position);
            Vector4 obstacle=dock[0]?new Vector4(31.5f+b.x*800,(b.y-.014f)*800-.5f,31.5f+b.z*800,iceRadius*800):new Vector4(0,-100,0,0);
            ice.SetVector("_BallCell",new Vector4(b.x,b.y,b.z,2*iceRadius));
            if(quiet>19&&chilling&&Mathf.Abs(oldSize-obstacle.w)<.18f&&Mathf.Abs(oldSurface-surface)<.18f)return;
            if(quiet>19&&chilling)quiet=18.95f;
            oldSize=obstacle.w;
            if(!gridReady){
                transport.SetVector("_Recipe",Vector4.zero);
                MoveGrid(0,2,0);MoveGrid(0,4,0);MoveGrid(0,5,0);
                transport.SetVector("_Recipe",recipe);MoveGrid(2,0,0);
                oldSurface=surface;gridReady=true;
                mats[6].SetFloat("_Volume",1);ice.SetFloat("_Volume",1);
            }
            mats[6].SetFloat("_Saturation",volumeContrast);
            float calm=velvetMenu?0:Mathf.Clamp01((quiet-12)/6.7f);
            mats[6].SetFloat("_Calm",calm);ice.SetFloat("_Calm",calm);
            mats[6].SetVector("_Average",recipe);
            ice.SetVector("_Average",recipe);
            if(quiet>19)return;
            Vector4 optics=new Vector4(silkRefraction,transmittedLight,0,0);
            mats[6].SetVector("_Clarity",optics);
            ice.SetVector("_Clarity",optics);
            float remaining=Mathf.Clamp01(freeSyrup/Mathf.Max(.001f,Vector4.Dot(content[6],sinkMask)));
            Vector4 activeSink=sinkMask*remaining*syrupSink;
            if(studioMode){
                float meanDensity=Vector4.Dot(density,recipe);
                for(int k=0;k<4;k++){
                    float heavy=Mathf.Clamp01((density[k]-meanDensity)*8);
                    activeSink[k]=sinkMask[k]*heavy*Mathf.Clamp01(syrupLeft[k]/Mathf.Max(.001f,content[6][k]));
                }
            }
            transport.SetVector("_Settling",activeSink);
            transport.SetVector("_Velvet",velvetMenu?new Vector4(Vol(activeSink),1,studioMode?1:0,0):Vector4.zero);
            transport.SetVector("_Viscosity",Viscosity()*Strength());
            transport.SetFloat("_CurlStrength",curlStrength);
            transport.SetVector("_Clock",new Vector4(dt,gridTime,surface,oldSurface));
            transport.SetVector("_Ball",obstacle);
            transport.SetVector("_IceDrift",dynamicBar&&dock[0]?new Vector4(orbVelocity.x,orbVelocity.y,orbVelocity.z,1):Vector4.zero);
            transport.SetVector("_Nozzle",new Vector4(31.5f+800*splashPos.x,31.5f+800*splashPos.z,Mathf.Clamp(added/(dt*40)*plumeSpeed,0,2.8f),agitation));
            transport.SetVector("_InputDye",added>.00001f?injected/added:recipe);
            transport.SetVector("_Recipe",recipe);
            transport.SetVector("_Buoyancy",density);
            transport.SetVector("_Drag",new Vector4(stirRate,slosh.x,slosh.z,Mathf.Max(.001f,diffusion)+(velvetMenu?0:Mathf.Clamp01((quiet-9)/7)*1.3f)));
            SolveGrid(silkRefraction>.001f && calm<1);
            oldSurface=surface;injected=Vector4.zero;
        }

        // 0 = current dye, 1 = next dye, 2 = velocity, 3 = reusable predictor,
        // 4 = pressure, 5 = pressure scratch then refraction gradient.
        private void SolveGrid(bool lens){
            transport.SetTexture("_Liquid",basin[0]);
            MoveGrid(2,3,1);
            transport.SetTexture("_Head",basin[4]);
            MoveGrid(3,5,2);
            int pairs=Mathf.Clamp(pressurePairs,1,6);
            for(int j=0;j<pairs;j++){MoveGrid(5,4,3);MoveGrid(4,5,3);}
            MoveGrid(5,4,3);
            transport.SetTexture("_Velocity",basin[3]);
            MoveGrid(4,2,4);

            // Projection consumed the velocity predictor. Reuse its target for
            // the forward dye, keeping the old dye readable until correction.
            transport.SetTexture("_Velocity",basin[2]);
            MoveGrid(0,3,5);
            MoveGrid(3,1,6);
            RenderTexture previous=basin[0];
            basin[0]=basin[1];
            basin[1]=previous;
            BindDye();
            if(lens)MoveGrid(0,5,7);
        }
    }
}
