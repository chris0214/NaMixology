using System;
using UnityEngine;

namespace NocturneVR.Editor {
    [Serializable]
    public sealed class Liquid {
        public string title="自定义原料";
        public Color tint=new Color(.72f,.58f,1f);
        [Range(0,100)] public float alcohol;
        [Range(0,2)] public float strength=1;
        [Range(.8f,1.4f)] public float density=1;
        [Range(0,1)] public float viscosity=.18f, spread=.5f, haze, gas, settling;
        [Range(1.30f,1.50f)] public float ior=1.345f;
        [Range(0,1)] public float glow;
        [Range(0,50)] public float temperature=20;
        [Range(0,1)] public float cling=.76f;
        [Range(0,1)] public float filament=1;
        public Liquid Copy(){return (Liquid)MemberwiseClone();}
        static float Check(float v,float lo,float hi){
            if(float.IsNaN(v)||float.IsInfinity(v))throw new ArgumentException("数值无效");
            return Mathf.Clamp(v,lo,hi);
        }
        public void Validate(){
            if(string.IsNullOrWhiteSpace(title))title="自定义原料";
            tint=new Color(Check(tint.r,0,1),Check(tint.g,0,1),Check(tint.b,0,1),1);
            alcohol=Check(alcohol,0,100);strength=Check(strength,0,2);
            density=Check(density,.8f,1.4f);viscosity=Check(viscosity,0,1);spread=Check(spread,0,1);
            haze=Check(haze,0,1);gas=Check(gas,0,1);settling=Check(settling,0,1);
            temperature=Check(temperature,0,50);cling=Check(cling,0,1);filament=Check(filament,0,1);
            ior=Check(ior,1.3f,1.5f);glow=Check(glow,0,1);
        }
        // A colour picker represents transmitted light. Mix absorption, not sRGB.
        public Vector4 Absorption(){
            Color t=tint.linear;
            return new Vector4(-Mathf.Log(Mathf.Max(.00025f,t.r))*strength,
                -Mathf.Log(Mathf.Max(.00025f,t.g))*strength,-Mathf.Log(Mathf.Max(.00025f,t.b))*strength,1);
        }
    }
    [CreateAssetMenu(fileName="Liquid",menuName="Nocturne/酒液")]
    public sealed class LiquidProfile : ScriptableObject {
        public string category="自定义";
        public Liquid liquid=new Liquid();
        [Range(1,312)] public int suggestedMl=25;
    }
}
