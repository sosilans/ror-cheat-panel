using System;
using System.Reflection;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;
namespace RoRCheatPanel.Channel
{
    internal static class ThemeButtons
    {
        private const BindingFlags Flags=BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Static;
        private static readonly Type Theme=Type.GetType("RoRCheatPanel.UiTheme, RoRCheatPanel");
        private static readonly PropertyInfo Accent=Theme?.GetProperty("Accent",Flags);
        private static readonly PropertyInfo Off=Theme?.GetProperty("AccentOff",Flags);
        private static readonly PropertyInfo Window=Theme?.GetProperty("Window",Flags);
        private static readonly Type Panel=Type.GetType("RoRCheatPanel.UI.CheatWindow, RoRCheatPanel");
        private static readonly FieldInfo PanelRect=Panel?.GetField("_rect",Flags);
        private static bool _inside;
        private static Color _accent, _off, _window;
        internal static Color Active()=>_inside?_accent:Read(Accent,new Color(.68f,.4f,.95f));
        private static Color Read(PropertyInfo p,Color fallback)=>p?.GetValue(null) is Color c?c:fallback;
        internal static void Install(Harmony h)
        {
            var draw=Panel?.GetMethod("Draw",Flags);
            var button=AccessTools.Method(typeof(GUI),"Button",new[]{typeof(Rect),typeof(GUIContent),typeof(GUIStyle)});
            if(draw==null||button==null)throw new InvalidOperationException("Theme button hook unavailable");
            h.Patch(draw,prefix:new HarmonyMethod(typeof(ThemeButtons),nameof(Enter)),finalizer:new HarmonyMethod(typeof(ThemeButtons),nameof(Exit)));
            h.Patch(button,prefix:new HarmonyMethod(typeof(ThemeButtons),nameof(Before)),postfix:new HarmonyMethod(typeof(ThemeButtons),nameof(After)));
            foreach(var m in typeof(GUILayout).GetMethods(BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Static)) if((m.Name=="Button" || m.Name=="DoButton") && m.ReturnType==typeof(bool)) h.Patch(m,postfix:new HarmonyMethod(typeof(ThemeButtons),nameof(ClickResult)));
        }
        private static void Enter(out bool __state)
        {
            __state=_inside;_inside=true;
            _accent=Read(Accent,new Color(.68f,.4f,.95f));
            _off=Read(Off,new Color(.22f,.22f,.26f));
            _window=Read(Window,new Color(.18f,.1f,.28f));
        }
        private static Exception Exit(Exception __exception,bool __state){_inside=__state;return __exception;}
        private static bool Near(Color a,Color b)=>Mathf.Abs(a.r-b.r)+Mathf.Abs(a.g-b.g)+Mathf.Abs(a.b-b.b)<.035f;
        private static readonly Dictionary<GUIStyle,GUIStyle> Styles=new Dictionary<GUIStyle,GUIStyle>();
        private static Texture2D _normal,_hover,_pressed;
        private static Texture2D Surface(float fill,float edge)
        {
            const int n=16;var tex=new Texture2D(n,n,TextureFormat.RGBA32,false);
            tex.hideFlags=HideFlags.HideAndDontSave;tex.wrapMode=TextureWrapMode.Clamp;
            var pixels=new Color[n*n];const float radius=4f;
            for(int y=0;y<n;y++)for(int x=0;x<n;x++)
            {
                float dx=Mathf.Max(Mathf.Max(radius-x-.5f,x+.5f-(n-radius)),0);
                float dy=Mathf.Max(Mathf.Max(radius-y-.5f,y+.5f-(n-radius)),0);
                float dist=Mathf.Sqrt(dx*dx+dy*dy);
                float alpha=Mathf.Clamp01(radius+.3f-dist);
                bool rim=x==0||x==n-1||y==0||y==n-1||dist>radius-1.2f;
                float value=rim?edge:fill*Mathf.Lerp(.96f,1.03f,y/(n-1f));
                pixels[y*n+x]=new Color(value,value,value,alpha);
            }
            tex.SetPixels(pixels);tex.Apply(false,true);return tex;
        }
        private static void State(GUIStyleState s,Texture2D t)
        {
            s.background=t;s.textColor=Color.white;
        }
        private static GUIStyle Flat(GUIStyle source)
        {
            if(Styles.TryGetValue(source,out var style))return style;
            if(_normal==null){_normal=Surface(.82f,1f);_hover=Surface(.98f,1f);_pressed=Surface(.60f,.9f);}
            style=new GUIStyle(source);style.border=new RectOffset(5,5,5,5);
            style.fontStyle=FontStyle.Normal;
            State(style.normal,_normal);State(style.onNormal,_normal);State(style.hover,_hover);State(style.onHover,_hover);
            State(style.active,_pressed);State(style.onActive,_pressed);State(style.focused,_hover);State(style.onFocused,_hover);
            Styles[source]=style;return style;
        }
        private static readonly Dictionary<int,GUIStyle> EliteStyles=new Dictionary<int,GUIStyle>();
        private static Texture2D ElementSurface(int kind,bool on,float hover)
        {
            const int w=128,h=32;var t=new Texture2D(w,h,TextureFormat.RGBA32,false);
            t.hideFlags=HideFlags.HideAndDontSave;t.wrapMode=TextureWrapMode.Clamp;
            Color hue=kind==1?new Color(.96f,.32f,.12f):kind==2?new Color(.25f,.48f,1f):new Color(.35f,.80f,.98f);
            Color baseColor=Color.Lerp(new Color(.20f,.22f,.25f),hue,on?.46f:.17f);
            var pixels=new Color[w*h];
            for(int y=0;y<h;y++)for(int x=0;x<w;x++)
            {
                float u=x/(float)w,v=y/(float)h;
                float pattern=0;
                if(kind==1)pattern=Mathf.Pow(Mathf.Max(0,Mathf.Sin(u*26+v*7+.9f*Mathf.Sin(u*38))),5)*Mathf.Pow(1-v,1.5f);
                else if(kind==2)pattern=Mathf.Max(0,1-Mathf.Abs(v-(.48f+.10f*Mathf.Sin(u*43)+.10f*Mathf.Sin(u*92)))*38);
                else pattern=Mathf.Max(0,1-Mathf.Abs(Mathf.Sin(u*34+v*4))*14)*.65f+Mathf.Max(0,1-Mathf.Abs(Mathf.Sin(u*20-v*7))*16)*.35f;
                float dx=Mathf.Max(Mathf.Max(4-x-.5f,x+.5f-(w-4)),0),dy=Mathf.Max(Mathf.Max(4-y-.5f,y+.5f-(h-4)),0);
                float dist=Mathf.Sqrt(dx*dx+dy*dy);
                bool edge=x==0||x==w-1||y==0||y==h-1||dist>2.8f;
                var c=Color.Lerp(baseColor,hue,pattern*(on?.16f:.10f)+hover);
                if(edge)c=Color.Lerp(baseColor,hue,on?.58f:.32f);
                c.a=Mathf.Clamp01(4.3f-dist);pixels[y*w+x]=c;
            }
            t.SetPixels(pixels);t.Apply(false,true);return t;
        }
        internal static bool EliteButton(string label,int kind,bool on)
        {
            int key=kind*2+(on?1:0);
            if(!EliteStyles.TryGetValue(key,out var style))
            {
                style=new GUIStyle(GUI.skin.button);style.name="silans-elite";style.border=new RectOffset(5,5,5,5);
                Texture2D normal=ElementSurface(kind,on,0),hover=ElementSurface(kind,on,.10f),pressed=ElementSurface(kind,on,.18f);
                State(style.normal,normal);State(style.onNormal,normal);State(style.hover,hover);State(style.onHover,hover);
                State(style.active,pressed);State(style.onActive,pressed);State(style.focused,hover);State(style.onFocused,hover);
                EliteStyles[key]=style;
            }
            var old=GUI.backgroundColor;GUI.backgroundColor=Color.white;
            var clicked=GUILayout.Button(label,style,GUILayout.Height(28f));GUI.backgroundColor=old;return clicked;
        }
        private static void Before(Rect __0,ref GUIStyle __2,out Color __state)
        {
            __state=GUI.backgroundColor;
            if(!_inside||Event.current==null||Event.current.type!=EventType.Repaint||__2==null)return;
            // Leave invisible clickable image overlays and custom styles intact.
            if(__2!=GUI.skin.button && !string.Equals(__2.name,"button",StringComparison.OrdinalIgnoreCase))return;
            __2=Flat(__2);
            var input=__state;
            bool active=Near(input,_accent)||Near(input,new Color(.4f,.7f,.4f))||Near(input,new Color(.45f,.75f,.4f));
            if(active)
            {
                var r=PanelRect?.GetValue(null) is Rect area?area:new Rect(0,0,Screen.width,Screen.height);
                float y=GUIUtility.GUIToScreenPoint(__0.center).y;
                float t=Mathf.Clamp01((y-r.y)/Mathf.Max(1f,r.height));
                var gain=Mathf.Lerp(.91f,.73f,t);
                var c=Color.Lerp(_accent,new Color(.20f,.20f,.24f),.22f);
                GUI.backgroundColor=new Color(c.r*gain,c.g*gain,c.b*gain,input.a);
            }
            else if(Near(input,_off)||Near(input,_window)||Mathf.Max(input.r,input.g,input.b)-Mathf.Min(input.r,input.g,input.b)<.075f)
            {
                var tint=Color.Lerp(new Color(.31f,.32f,.35f,input.a),new Color(_accent.r*.42f,_accent.g*.42f,_accent.b*.42f,input.a),.20f);
                GUI.backgroundColor=tint;
            }
            else
            {
                var color=Color.Lerp(input,new Color(.26f,.27f,.30f,input.a),.30f);
                GUI.backgroundColor=color;
            }
        }
        private static void ClickResult(bool __result){if(_inside&&__result)PanelClick.Play();}
        private static void After(Color __state,bool __result){GUI.backgroundColor=__state;ClickResult(__result);}
    }
}