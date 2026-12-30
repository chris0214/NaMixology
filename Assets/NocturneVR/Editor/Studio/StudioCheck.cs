using System;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace NocturneVR.Editor {
    // Batch checks run in an isolated project, without loading a user's scene.
    internal static class StudioCheck {
        static void CheckLibrary(TastingGlass g){
            var folder=new[]{TastingGlass.Home+"Collection"};
            int drinks=0,ingredients=0;
            foreach(var id in AssetDatabase.FindAssets("t:LiquidProfile",folder)){
                var a=AssetDatabase.LoadAssetAtPath<LiquidProfile>(AssetDatabase.GUIDToAssetPath(id));
                a.liquid.Copy().Validate();
                Require(a.suggestedMl>0&&!string.IsNullOrEmpty(a.liquid.title),"ingredient "+id);
                ingredients++;
            }
            foreach(var id in AssetDatabase.FindAssets("t:DrinkRecipe",folder)){
                var asset=AssetDatabase.LoadAssetAtPath<DrinkRecipe>(AssetDatabase.GUIDToAssetPath(id));
                var f=asset.formula.Copy();
                f.Validate();
                g.Start(f,0,true);
                for(int i=0;i<1500&&g.Running;i++)g.Advance();
                float error=Mathf.Abs(g.Volume-g.Water-f.Total);
                Debug.Log($"MIXOLOGY recipe {f.title} {f.Total} mL, error {error:F3}");
                Require(error<.25f,"recipe volume "+f.title+" "+error);
                g.Render();
                if(Application.isBatchMode){
                    Capture(g.Image,"Builds/"+id+".png");
                    var prev=RenderTexture.active;
                    var small=RenderTexture.GetTemporary(156,130,0,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB);
                    try{
                        Graphics.Blit(g.Image,small);
                        Capture(small,"Builds/thumb-"+id+".png");
                    }finally{RenderTexture.active=prev;RenderTexture.ReleaseTemporary(small);}
                }
                drinks++;
            }
            Require(drinks>=18&&ingredients>=52,"collection missing");
            var taste=new Formula{rows={new Dose()}};
            for(int i=1;i<=56;i++){
                taste.garnish=i;taste.vessel=i%4;
                g.Start(taste,0);
                Require(g.Decoration>=0,"garnish "+i);
            }
            Debug.Log($"MIXOLOGY library {drinks} recipes {ingredients} ingredients 56 garnishes");
        }
        static void Require(bool ok,string reason){
            if(!ok)throw new InvalidOperationException(reason);
        }
        public static void Run(){
            if(!Application.isBatchMode)throw new InvalidOperationException("Batch mode only");
            try{
                Directory.CreateDirectory("Builds");
                using(var g=new TastingGlass()){
                    CheckLibrary(g);
                    for(int c=0;c<4;c++){
                        var f=new Formula{vessel=c,garnish=c+1,ice=true,iceForm=c%3};
                        f.rows.Add(new Dose{ml=45,liquid=new Liquid{alcohol=40}});
                        f.rows.Add(new Dose{ml=35,liquid=new Liquid{alcohol=0,tint=new Color(.1f,.6f,.86f)}});
                        g.Start(f,1);
                        for(int i=0;i<100;i++)g.Advance();
                        g.Render();
                        if(Application.isBatchMode)Capture(g.Image,"Builds/glass"+c+".png");
                        float ml=g.Volume-g.Water;
                        Debug.Log($"MIXOLOGY cup {c} dose {ml:F2} ice {g.bar.CupIce(f.Slot):F2} ABV {g.Alcohol:F2} garnish {g.Decoration}");
                        Require(Mathf.Abs(ml-80)<.2f&&g.Decoration>=0&&g.bar.CupIce(f.Slot)>0,"dose or garnish "+c);
                        Require(Mathf.Abs(g.Alcohol*g.Volume-1800)<3,"alcohol "+c);
                        g.Start(f,1,true);
                        for(int i=0;i<180;i++)g.Advance();
                        Require(Mathf.Abs(g.Volume-g.Water-80)<.2f,"series "+c);
                    }
                }
                using(var board=new StudioBoard(new UnityEngine.UIElements.VisualElement())){
                    board.Freeze();board.Compare();board.Compare();
                    Require(board.Card().Contains("160 mL"),"card");
                    int start=board.draft.Total;
                    board.SetDose("999");
                    Require(!board.changed&&board.draft.Total==start,"capacity guard");
                    board.SetDose("30");
                    Require(board.changed&&board.draft.Total==start+10,"edit");
                    board.Navigate(-1);
                    Require(!board.changed&&board.draft.Total==start,"undo");
                    board.Navigate(1);
                    Require(board.changed&&board.draft.Total==start+10,"redo");
                    board.Serve(1,2,3);
                    board.Navigate(-1);
                    Require(board.draft.Slot==6,"serving undo");
                    var path=AssetDatabase.GenerateUniqueAssetPath("Assets/StudioCheck.asset");
                    try{
                        var copy=(DrinkRecipe)board.WriteAsset(false,path);
                        Require(!board.changed&&copy.formula.Total==start+10,"save");
                        board.SetDose("12");
                        Require(copy.formula.Total==start+10&&board.changed,"independent copy");
                        board.Navigate(-1);
                        Require(!board.changed&&board.Card().Contains("170 mL"),"saved baseline");
                        board.OpenAsset(AssetDatabase.LoadAssetAtPath<DrinkRecipe>(path));
                        Require(board.draft.Total==start+10,"open");
                    }finally{
                        if(AssetDatabase.LoadAssetAtPath<DrinkRecipe>(path))AssetDatabase.DeleteAsset(path);
                    }
                    var b=board.glass.bar;
                    b.syrupSink=.66f;b.creamScatter=.84f;b.carbonation=.42f;
                    b.chilling=false;
                    board.draft.Pack(b,false);
                    Require(b.syrupSink==.66f&&b.creamScatter==.84f&&b.carbonation==.42f&&!b.chilling,"scene settings");
                }
                var state=new Formula{title="Draft check",rows={new Dose{ml=31}},notes="test"};
                string temp="Library/NaMixology-"+Guid.NewGuid().ToString("N")+".json";
                try{
                    NocturneStudio.StoreDraft(temp,state);
                    state.rows[0].ml=75;
                    NocturneStudio.StoreDraft(temp,state);
                    var restored=NocturneStudio.ReadDraft(temp);
                    Require(restored.Total==75&&restored.notes=="test","recovery");
                }finally{File.Delete(temp);}
                Debug.Log("MIXOLOGY PASS");
            }catch(Exception e){Debug.LogError("MIXOLOGY FAIL "+e);throw;}
        }
        static void Capture(RenderTexture image,string path){
            var old=RenderTexture.active;
            var tex=new Texture2D(image.width,image.height,TextureFormat.RGB24,false);
            try{
                RenderTexture.active=image;
                tex.ReadPixels(new Rect(0,0,image.width,image.height),0,0);
                tex.Apply();
                File.WriteAllBytes(path,tex.EncodeToPNG());
            }finally{RenderTexture.active=old;UnityEngine.Object.DestroyImmediate(tex);}
        }
    }
}
