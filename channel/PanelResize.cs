using System;
using System.Reflection;
using UnityEngine;
namespace RoRCheatPanel.Channel
{
    internal static class PanelResize
    {
        private const BindingFlags Flags=BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Static;
        private static readonly FieldInfo RectField=Type.GetType("RoRCheatPanel.UI.CheatWindow, RoRCheatPanel")?.GetField("_rect",Flags);
        internal static bool Manual;
        private static bool pending,drag,loaded,save; private const string WKey="SilansRoR.PanelWidth",HKey="SilansRoR.PanelHeight";
        private static Vector2 size,startSize,startMouse; private static int dragControl; private static Texture2D gripTexture;
        internal static float Width=>RectField?.GetValue(null) is Rect r?r.width:1140f;
        internal static float ContentWidth=>Mathf.Max(300f,Width-96f);
        private static float Scale()
        {
            var config=Type.GetType("RoRCheatPanel.CheatConfig, RoRCheatPanel");
            var e=config?.GetField("UiScale",Flags)?.GetValue(null);
            return e?.GetType().GetProperty("Value")?.GetValue(e) is float f?Mathf.Clamp(f,.6f,2f):1f;
        }
        internal static void Apply()
        {
            if(Event.current==null || Event.current.type!=EventType.Layout || RectField==null)return;
            if(!(RectField.GetValue(null) is Rect r))return;
            if(!loaded){loaded=true;if(PlayerPrefs.HasKey(WKey)&&PlayerPrefs.HasKey(HKey)){Manual=true;size=new Vector2(PlayerPrefs.GetFloat(WKey,1140),PlayerPrefs.GetFloat(HKey,760));pending=true;}}
            if(drag&&!ChannelPlugin.WindowOpened()){drag=false;save=true;} float maxW=Mathf.Max(300,Screen.width/Scale()-12),maxH=Mathf.Max(240,Screen.height/Scale()-12);
            if(pending){r.width=size.x;r.height=size.y;pending=false;}
            r.width=Mathf.Clamp(r.width,Mathf.Min(880,maxW),maxW);
            r.height=Mathf.Clamp(r.height,Mathf.Min(470,maxH),maxH);
            r.x=Mathf.Clamp(r.x,0,Mathf.Max(0,maxW-r.width));r.y=Mathf.Clamp(r.y,0,Mathf.Max(0,maxH-r.height));
            RectField.SetValue(null,r); if(save){PlayerPrefs.SetFloat(WKey,r.width);PlayerPrefs.SetFloat(HKey,r.height);PlayerPrefs.Save();save=false;}
        }
        private static Vector2 Mouse()
        {
            var p=Input.mousePosition;float scale=Scale();return new Vector2(p.x/scale,(Screen.height-p.y)/scale);
        }
        internal static void CaptureBeforeWindow()
        {
            var e=Event.current;if(e==null||!drag)return;
            if(e.rawType==EventType.MouseDrag){UpdateDrag();if(e.type!=EventType.Used)e.Use();}
            if(e.rawType==EventType.MouseUp&&e.button==0){UpdateDrag();drag=false;save=true;if(e.type!=EventType.Used)e.Use();}
        }
        // Run inside the window before any GUILayout scrollbar can claim the mouse.
        internal static void CaptureInWindow()
        {
            var e=Event.current;if(e==null||drag||!(RectField?.GetValue(null) is Rect r))return;
            var handle=new Rect(r.width-37,r.height-37,37,37);
            if(e.type==EventType.MouseDown&&e.button==0&&handle.Contains(e.mousePosition))
            {
                drag=true;Manual=true;startMouse=new Vector2(r.x,r.y)+e.mousePosition;startSize=new Vector2(r.width,r.height);size=startSize;
                e.Use();
            }
        }
        private static void UpdateDrag()
        {
            size=startSize+(Mouse()-startMouse);
            pending=true;
        }
        private static Texture2D GripTexture()
        {
            if(gripTexture!=null)return gripTexture;
            const int n=32;gripTexture=new Texture2D(n,n,TextureFormat.RGBA32,false);
            var pixels=new Color32[n*n];
            for(int y=0;y<n;y++)for(int x=0;x<n;x++)
            {
                int diff=x-y;
                if(diff<5)continue;
                bool stroke=Mathf.Abs(diff-8)<=1||Mathf.Abs(diff-16)<=1||Mathf.Abs(diff-24)<=1;
                pixels[y*n+x]=stroke?new Color32(255,255,255,245):new Color32(255,255,255,38);
            }
            gripTexture.SetPixels32(pixels);gripTexture.Apply();gripTexture.hideFlags=HideFlags.HideAndDontSave;
            return gripTexture;
        }
        internal static void Grip()
        {
            if(!(RectField?.GetValue(null) is Rect r))return;
            var e=Event.current;if(e==null)return;
            var handle=new Rect(r.width-37,r.height-37,35,35);
            if(e.type==EventType.Repaint)
            {
                var old=GUI.color;GUI.color=drag||handle.Contains(e.mousePosition)?Color.white:Color.Lerp(ThemeButtons.Active(),Color.white,.75f);
                GUI.DrawTexture(handle,GripTexture());GUI.color=old;
            }
        }        internal static void DrawReset()
        {
            var loc=Type.GetType("RoRCheatPanel.Loc, RoRCheatPanel");
            var lang=(loc?.GetProperty("Current",Flags)?.GetValue(null)??loc?.GetField("Current",Flags)?.GetValue(null))?.ToString();
            var label=lang=="En"?"Reset window size":lang=="Es"?"Restablecer tamano":"\u0421\u0431\u0440\u043e\u0441\u0438\u0442\u044c \u0440\u0430\u0437\u043c\u0435\u0440 \u043e\u043a\u043d\u0430";
            if(GUILayout.Button(label,GUILayout.Height(28f))){Manual=true;size=new Vector2(1140,760);pending=true;save=true;}
        }
        internal static GUIStyle WrapStyle()
        {
            return new GUIStyle(GUI.skin.label){wordWrap=true,clipping=TextClipping.Clip};
        }
        internal static void WrappedLabel(string text,params GUILayoutOption[] options)
        {
            if(options!=null&&options.Length>0){GUILayout.Label(text,options);return;}
            GUILayout.Label(text,WrapStyle(),GUILayout.MaxWidth(ContentWidth));
        }
        internal static Vector2 VerticalScroll(Vector2 scroll,GUILayoutOption[] options)
        {
            scroll.x=0;var result=GUILayout.BeginScrollView(scroll,false,true,GUIStyle.none,GUI.skin.verticalScrollbar,GUILayout.Width(Mathf.Max(280,Width-34)));
            result.x=0;return result;
        }
    }
}