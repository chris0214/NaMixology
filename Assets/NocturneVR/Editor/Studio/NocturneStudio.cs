using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;
namespace NocturneVR.Editor {
    public sealed class NocturneStudio : EditorWindow {
        [SerializeField] Formula snapshot;
        [SerializeField] int focusRow=2;
        [SerializeField] bool pending;
        [SerializeField] DrinkRecipe file;
        const string Recovery="Library/NocturneStudio.draft.json";
        StudioBoard board;
        double backupAt=-1;
        void Sync(){
            pending=board.changed;
            file=board.source;
            hasUnsavedChanges=pending;
            saveChangesMessage="「"+board.draft.title+"」有未保存的修改。是否保存？";
            backupAt=pending?EditorApplication.timeSinceStartup+.35:-1;
            if(!pending)ClearBackup();
        }
        static void ClearBackup(){
            try{File.Delete(Recovery);}
            catch(IOException e){Debug.LogWarning(e.Message);}
        }
        internal static void StoreDraft(string path,Formula f){
            File.WriteAllText(path+".tmp",JsonUtility.ToJson(f));
            if(File.Exists(path))File.Replace(path+".tmp",path,null);
            else File.Move(path+".tmp",path);
        }
        internal static Formula ReadDraft(string path){
            var draft=JsonUtility.FromJson<Formula>(File.ReadAllText(path));
            draft.Validate();
            return draft;
        }
        void Backup(){
            if(!pending||board==null||backupAt<0)return;
            backupAt=-1;
            try{
                StoreDraft(Recovery,board.draft);
            }catch(System.Exception e){board.Message("草稿备份失败，请手动另存。"+e.Message);}
        }
        public override void SaveChanges(){
            if(board==null)return;
            Backup();
            board.SaveCurrent();
            if(!board.changed)base.SaveChanges();
        }
        public override void DiscardChanges(){
            pending=false;
            backupAt=-1;
            if(board!=null)board.changed=false;
            ClearBackup();
            base.DiscardChanges();
        }
        double last;
        bool visible=true;
        [MenuItem("Nocturne/调酒实验室",priority=1)]
        public static void Open(){
            var window=GetWindow<NocturneStudio>();
            window.titleContent=new GUIContent("Nocturne · 调酒实验室");
            window.minSize=new Vector2(1050,742);window.Show();
        }
        void OnEnable(){
            minSize=new Vector2(1050,742);
            EditorApplication.playModeStateChanged+=PlayMode;
        }
        void PlayMode(PlayModeStateChange s){
            if(s==PlayModeStateChange.ExitingEditMode)ClosePreview();
            if(s==PlayModeStateChange.EnteredEditMode)CreateGUI();
        }
        void OnBecameVisible(){visible=true;}
        void OnBecameInvisible(){visible=false;}
        public void CreateGUI(){
            ClosePreview();rootVisualElement.Clear();
            if(EditorApplication.isPlayingOrWillChangePlaymode){
                rootVisualElement.Add(new Label("停止播放后可恢复调酒预览。"));return;
            }
            var start=snapshot!=null&&snapshot.rows!=null&&snapshot.rows.Count>0?snapshot:null;
            bool recovered=false;
            if(!pending&&File.Exists(Recovery)){
                try{
                    var f=ReadDraft(Recovery);
                    start=f;file=null;pending=recovered=true;
                }catch(System.Exception e){Debug.LogWarning("不能恢复上次的调酒草稿。"+e.Message);}
            }
            board=new StudioBoard(rootVisualElement,start,focusRow);
            board.ResumeDraft(file,pending);
            board.onChange=Sync;
            if(pending)Sync();
            if(recovered)board.Message("已恢复本机未保存的草稿，请另存配方。");
        }
        void ClosePreview(){
            if(board==null)return;
            Backup();
            snapshot=board.draft;focusRow=board.index;pending=board.changed;
            board.Dispose();board=null;
        }
        void OnDisable(){EditorApplication.playModeStateChanged-=PlayMode;ClosePreview();}
        void Update(){
            if(backupAt>=0&&EditorApplication.timeSinceStartup>=backupAt)Backup();
            if(!visible||board==null||EditorApplication.isPlayingOrWillChangePlaymode)return;
            double now=EditorApplication.timeSinceStartup;
            if(now-last<1.0/31)return;
            last=now;board.Step();
        }
    }
}
