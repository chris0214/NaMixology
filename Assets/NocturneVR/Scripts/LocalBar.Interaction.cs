using UnityEngine;
using VRC.SDKBase;
using VRC.Udon.Common;

namespace NocturneVR {
    public partial class LocalBar {
        [Header("互动 | 放置、环境与饮用")]
        [Tooltip("只包含桌面、地板、墙等环境层，排除 Pickup 和玩家")]
        public LayerMask surfaceLayers=2049; // Default + Environment
        public bool placeOnDrop=true;
        [Tooltip("放下后闲置多久自动归位（秒）。0 表示仅越界或手动复位")]
        [Range(0,600)] public float returnAfter=0;
        [Range(0,1)] public float pourRipple=.60f;
        [Tooltip("0 关闭，1 嘴部附近，2 嘴部和上半身。只判定本地玩家")]
        [Range(0,2)] public int drinkMode=1;
        [Tooltip("相对头显或桌面视点，按角色眼高缩放，单位为米")]
        public Vector3 mouthOffset=new Vector3(0,-.079f,.038f);
        [Range(.025f,.14f)] public float mouthRadius=.067f;
        [HideInInspector] public float drunkMl,drunkWaterMl;
        [HideInInspector] public Vector4 drunkMix;
        private bool[] falling=new bool[32];
        private float[] fallSpeed=new float[32],awayTime=new float[32];
        private bool mouthActive;
        private Vector3 sipCentre,sipPrev,chestCentre;
        private float sipRadius,chestRadius;
        private float[] ageJet=new float[96];
        private int firstNewJet;
        private Vector3 exitSpeed;
        private Vector4[] spotPlanes=new Vector4[14];
        [HideInInspector] public bool manualGrip;

        private void ConfigureGrip(){
#if UNITY_EDITOR && !COMPILER_UDONSHARP
            if(!Application.isPlaying)return;
#endif
            VRCPlayerApi player=Networking.LocalPlayer;
            manualGrip=placeOnDrop&&motionRenderer!=null&&Utilities.IsValid(player)&&player.IsUserInVR();
            if(!manualGrip)return;
            for(int i=0;i<items.Length;i++)items[i].GetComponent<VRC_Pickup>().AutoHold=VRC_Pickup.AutoHoldMode.No;
        }

        // With hold-to-grab, use events come from the controller, not AutoHold.
        // Route only the hand holding this station's tool, never the other hand.
        public override void InputUse(bool value,UdonInputEventArgs args){
            if(!manualGrip)return;
            VRC_Pickup.PickupHand hand=args.handType==HandType.LEFT?VRC_Pickup.PickupHand.Left:VRC_Pickup.PickupHand.Right;
            for(int i=0;i<items.Length;i++){
                if(i>=6&&i!=18&&i!=23)continue;
                if(!held[i]||items[i].GetComponent<VRC_Pickup>().currentHand!=hand)continue;
                if(value)UseTool(i,false);else StopUse(i);
            }
        }

        // Keep pickups kinematic. A released tool settles on its own vertical path,
        // without pushing the other pickups or losing their Udon ownership.
        private void SettleItems(float dt){
            for(int i=0;i<items.Length;i++){
                if(held[i])continue;
                if(awayTime[i]>0 && returnAfter>0){
                    awayTime[i]+=dt;
                    if(awayTime[i]>=returnAfter){Home(i);dirty=1;continue;}
                }
                if(!falling[i])continue;
                Transform item=items[i];
                Vector3 p=item.position;
                float foot=i==19?.0067f:i==8?iceRadius:IsSmallIce(i)?ColdFoot(IceIndex(i)):i>=9&&i<12?homes[i].y:0;
                Quaternion rest=transform.rotation*rots[i];
                if(i<7||IsGlass(i)||i==18||i==20){
                    Vector3 front=Vector3.ProjectOnPlane(item.forward,Vector3.up);
                    if(front.sqrMagnitude>.001f)rest=Quaternion.LookRotation(front);
                }
                item.rotation=Quaternion.RotateTowards(item.rotation,rest,dt*840);
                fallSpeed[i]=Mathf.Min(8,fallSpeed[i]+9.81f*dt);
                float step=fallSpeed[i]*dt;
                // Permit a hand to be a few centimetres inside the top before release.
                RaycastHit hit;
                Vector3 basePoint=p-Vector3.up*foot;
                if(Physics.Raycast(basePoint+Vector3.up*.075f,Vector3.down,out hit,.076f+step,surfaceLayers,QueryTriggerInteraction.Ignore)){
                    p.y=hit.point.y+foot+.0004f;
                    fallSpeed[i]=0;
                    if(Quaternion.Angle(item.rotation,rest)<.1f){
                        falling[i]=false;awayTime[i]=.0001f;
                        feet[i].transform.position=hit.point+Vector3.up*.0004f;
                        feet[i].enabled=hit.normal.y>.95f;
                    }
                }else p.y-=step;
                item.position=p;
                if(p.y<transform.position.y-5 || (p-transform.position).sqrMagnitude>400)Home(i);
                dirty=1;
            }
        }

        private void TrackDrinker(){
#if UNITY_EDITOR && !COMPILER_UDONSHARP
            if(!Application.isPlaying)return;
#endif
            VRCPlayerApi player=Networking.LocalPlayer;
            if(drinkMode<=0||!Utilities.IsValid(player)){mouthActive=false;return;}
            VRCPlayerApi.TrackingData head=player.GetTrackingData(VRCPlayerApi.TrackingDataType.Head);
            float eye=player.GetAvatarEyeHeightAsMeters();
            float scale=eye>.1f?Mathf.Clamp(eye/1.6f,.25f,3):1;
            Vector3 point=head.position+head.rotation*(mouthOffset*scale);
            // Missing tracking and teleportation must not sweep across the whole room.
            if(head.position.sqrMagnitude<.000001f){mouthActive=false;return;}
            sipPrev=mouthActive&&(sipCentre-point).sqrMagnitude<.0625f?sipCentre:point;
            sipCentre=point;sipRadius=mouthRadius*scale;mouthActive=true;
            if(sipSlot>=0){
                Vector3 forward=Vector3.ProjectOnPlane(head.rotation*Vector3.forward,Vector3.up);
                if(forward.sqrMagnitude>.001f)sipFacing=forward.normalized;
            }
            if(drinkMode==2){
                Vector3 chest=player.GetBonePosition(HumanBodyBones.Chest);
                float separation=(chest-head.position).magnitude;
                if(chest.sqrMagnitude<.000001f||separation<.12f*scale||separation>.65f*scale)
                    chest=head.position-Vector3.up*(.34f*scale);
                chestCentre=chest+player.GetRotation()*Vector3.forward*(.07f*scale);
                chestRadius=.215f*scale;
            }
        }
        // Earliest contact with a moving sphere, in [0,1]. 2 denotes no hit.
        private float SphereEntry(Vector3 offset,Vector3 step,float radius){
            float f=offset.sqrMagnitude-radius*radius;
            if(f<=0)return 0;
            float u=-Vector3.Dot(offset,step);
            float v=step.sqrMagnitude,disc=u*u-v*f;
            if(u<=0||disc<0||v<.00000000001f)return 2;
            return f/(u+Mathf.Sqrt(disc));
        }
        private float DrinkEntry(Vector3 a,Vector3 b,float framePart){
            Vector3 h=Vector3.Lerp(sipCentre,sipPrev,framePart);
            Vector3 delta=b-a;
            float t=SphereEntry(a-h,delta-(sipCentre-h),sipRadius);
            if(drinkMode==2){
                t=Mathf.Min(t,SphereEntry(a-chestCentre,delta,chestRadius));
                t=Mathf.Min(t,SphereEntry(a-Vector3.Lerp(sipCentre,chestCentre,.45f),delta,chestRadius*.65f));
            }
            return t;
        }
    }
}
