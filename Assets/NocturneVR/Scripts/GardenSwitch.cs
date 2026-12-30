using UdonSharp;
namespace NocturneVR {
    [UdonBehaviourSyncMode(BehaviourSyncMode.None)]
    public class GardenSwitch : UdonSharpBehaviour {
        public LocalBar bar;
        public int direction;
        public override void Interact(){bar.TurnDrawer(direction);}
    }
}
