using UnityEngine;
using UdonSharp;
using VRC.SDKBase;

namespace NocturneVR {
    [UdonBehaviourSyncMode(BehaviourSyncMode.None)]
    public class BarGrip : UdonSharpBehaviour {
        public LocalBar bar;
        public int slot;
        public override void OnPickup(){bar.Grab(slot);}
        public override void OnDrop(){bar.ReleaseItem(slot);}
        public override void OnPickupUseDown(){
            if(bar.manualGrip||slot>=32)return;
            bool desktop=Utilities.IsValid(Networking.LocalPlayer) && !Networking.LocalPlayer.IsUserInVR();
            if(desktop&&slot<4&&(Input.GetKey(KeyCode.LeftShift)||Input.GetKey(KeyCode.RightShift)))
                bar.BeginDesktopSip(slot);
            else bar.UseTool(slot,desktop);
        }
        public override void OnPickupUseUp(){if(!bar.manualGrip&&slot<32)bar.StopUse(slot);}
    }
}
