using UnityEditor;
using UnityEngine;
using UdonSharp;
namespace NocturneVR {
    public sealed partial class NocturneWareSetup {
        public static void EnsureGardenProgram(){
            const string root="Assets/NocturneVR/Scripts/GardenSwitch";
            if(!AssetDatabase.LoadAssetAtPath<UdonSharpProgramAsset>(root+".asset")){
                var program=ScriptableObject.CreateInstance<UdonSharpProgramAsset>();
                program.sourceCsScript=AssetDatabase.LoadAssetAtPath<MonoScript>(root+".cs");
                AssetDatabase.CreateAsset(program,root+".asset");
                AssetDatabase.SaveAssets();
            }
            UdonSharp.Compiler.UdonSharpCompilerV1.CompileSync();
            if(UdonSharpProgramAsset.AnyUdonSharpScriptHasError())throw new System.Exception("Garnish Udon compile failed");
            Debug.Log("INTERACTION Garden program ready");
        }
    }
}
