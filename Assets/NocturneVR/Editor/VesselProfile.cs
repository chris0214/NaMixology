using UnityEngine;
using UnityEditor;
using System;

namespace NocturneVR {
    [CreateAssetMenu(menuName="Nocturne/杯型或瓶型",fileName="Vessel")]
    public sealed class VesselProfile : ScriptableObject {
        [InspectorName("作为原料瓶")] public bool bottle;
        [InspectorName("名称")] public string title="Highball";
        [Tooltip("毫米。X 为从桌面起算的高度，Y 为该高度处的内半径。由杯底排到杯口。")]
        [InspectorName("内壁轮廓（高，半径）mm")] public Vector2[] inside={new Vector2(9,27),new Vector2(135,30)};
        [InspectorName("壁厚 mm"),Range(1,6)] public float wallMM=2;
        [Tooltip("0 表示平底。高脚杯填底座半径，杯脚长度由内腔起点决定。")]
        [InspectorName("底座半径 mm")] public float footMM;
        [InspectorName("握点高度 mm")] public float gripMM=68;
        [InspectorName("出液速度倍率"),Range(.25f,2)] public float flow=1;
        [Tooltip("只对瓶子生效，含自动补充的上限。")]
        [InspectorName("瓶内装量 mL")] public float stockMl=510;
        [InspectorName("玻璃透色")] public Color glass=new Color(.965f,.987f,1f,1);
        public float Floor=>inside[0].x;
        public float Rim=>inside[inside.Length-1].x;
        public float Width=>inside[inside.Length-1].y;
        public float Radius(float h){
            for(int i=1;i<inside.Length;i++){
                var a=inside[i-1];var b=inside[i];
                if(h<=b.x)return Mathf.Lerp(a.y,b.y,Mathf.InverseLerp(a.x,b.x,h));
            }
            return Width;
        }
        public float Capacity {
            get{
                double sum=0;
                for(int i=1;i<inside.Length;i++){
                    var a=inside[i-1];var b=inside[i];
                    sum+=(b.x-a.x)*(a.y*a.y+a.y*b.y+b.y*b.y);
                }
                return (float)(Math.PI*sum/3000);
            }
        }
        public string Problem(){
            if(inside==null||inside.Length<2||inside.Length>64)return "轮廓需要 2 到 64 个点。";
            float prev=0;
            foreach(var p in inside){
                if(!(p.x>=prev+.5f&&p.x<=360&&p.y>=3&&p.y<=85))return "高度须递增，每段至少 0.5 mm，总高最多 360 mm，内半径 3 到 85 mm。";
                prev=p.x;
            }
            if(!(wallMM>=1&&wallMM<=6&&flow>=.25f&&flow<=2))return "壁厚或流速超出范围。";
            if(!(Floor>=4&&Rim-Floor>=32&&gripMM>=0&&gripMM<=Rim))return "底厚至少 4 mm，内腔至少 32 mm 深，握点须在器皿范围内。";
            if(!(footMM==0||(!bottle&&Floor>=33&&footMM>=16&&footMM<=65)))return "高脚杯底座半径应为 16 到 65 mm，内腔起点至少 33 mm。";
            if(bottle&&!(stockMl>=1&&stockMl<=Capacity&&Rim>=90&&Floor<Rim*.45f))return "请检查瓶高、瓶底高度和装量。装量不能超过满口容量。";
            if(!bottle&&Width<17)return "杯口内半径至少 17 mm，便于放入小冰球。";
            if(string.IsNullOrWhiteSpace(title))return "请填写名称。";
            return null;
        }
    }

    [CustomEditor(typeof(VesselProfile))]
    public sealed class VesselProfileEditor:UnityEditor.Editor {
        public override void OnInspectorGUI(){
            DrawDefaultInspector();
            var v=(VesselProfile)target;
            string issue=v.Problem();
            if(issue!=null){EditorGUILayout.HelpBox(issue,MessageType.Error);return;}
            EditorGUILayout.LabelField($"满口 {v.Capacity:F1} mL    高 {v.Rim} mm    口径 {2*v.Width} mm",EditorStyles.boldLabel);
            var rect=GUILayoutUtility.GetRect(150,155,GUILayout.ExpandWidth(true));
            EditorGUI.DrawRect(rect,new Color(.08f,.11f,.14f));
            if(Event.current.type==EventType.Repaint){
                float scale=Mathf.Min(135/v.Rim,(rect.width-10)/184);
                Vector3 Pos(float h,float r)=>new Vector3(rect.center.x+r*scale,rect.yMax-9-h*scale,0);
                Handles.BeginGUI();
                Handles.color=new Color(.63f,.91f,1);
                var line=NocturneWareSetup.Shell(v);
                for(int i=1;i<line.Count;i++)for(int k=-1;k<=1;k+=2)
                    Handles.DrawAAPolyLine(2,Pos(line[i-1].x,k*line[i-1].y),Pos(line[i].x,k*line[i].y));
                Handles.color=new Color(1,.72f,.38f);
                Handles.DrawDottedLine(Pos(v.gripMM,-90),Pos(v.gripMM,90),3);
                Handles.EndGUI();
            }
            EditorGUILayout.HelpBox("橙线表示握持高度。要换型，先复制配置，在吧台器皿面板中指定槽位，再生成。",MessageType.Info);
            if(GUILayout.Button("打开吧台器皿面板"))NocturneWareSetup.Open();
        }
    }
}
