using System;
using System.Reflection;
using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.Networking;
using Version=System.Version;
namespace RoRCheatPanel.Channel
{
    internal static class UpdateChecker
    {
        private const string Page="https://ror-cheat-panel.netlify.app/ror/";
        private const string Manifest="https://ror-cheat-panel.netlify.app/api/ror/version"; private const string TrackedOpen="https://ror-cheat-panel.netlify.app/api/ror/open-update";
        private static UnityWebRequest _request;
        private static UnityWebRequestAsyncOperation _op;
        private static Version _published;
        private static string _name="";
        private static int _state; // 0 idle, 1 checking, 2 success, 3 unavailable
        private static bool _fallback,_autoChecked,_tracked;
        private static readonly Regex SemVer=new Regex(@"^\d{1,4}\.\d{1,4}\.\d{1,4}(?:\.\d{1,4})?$",RegexOptions.CultureInvariant);
        private static string Tr(string ru,string en,string es)
        {
            var loc=Type.GetType("RoRCheatPanel.Loc, RoRCheatPanel");const BindingFlags f=BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Static;
            var l=loc?.GetProperty("Current",f)?.GetValue(null)??loc?.GetField("Current",f)?.GetValue(null);
            return l?.ToString()=="En"?en:l?.ToString()=="Es"?es:ru;
        }
        private static void Start(bool fallback)
        {
            _fallback=fallback;_state=1;_published=null;_name="";_tracked=false;
            try
            {
                _request=UnityWebRequest.Get(fallback?Page:Manifest);_request.timeout=8;_request.redirectLimit=2;
                _request.SetRequestHeader("Cache-Control","no-cache");_op=_request.SendWebRequest();
            }
            catch{Dispose();_state=3;}
        }
        private static void Dispose(){_request?.Dispose();_request=null;_op=null;}
        private static bool Parse(string text,bool fallback)
        {
            if(string.IsNullOrWhiteSpace(text)||text.Length>1024*1024)return false;
            string value,name;
            if(!fallback)
            {
                var ver=Regex.Match(text,@"\x22version\x22\s*:\s*\x22([0-9.]+)\x22");
                var title=Regex.Match(text,@"\x22name\x22\s*:\s*\x22([^\x22]{1,80})\x22");
                value=ver.Success?ver.Groups[1].Value:"";name=title.Success?title.Groups[1].Value:"";
            }
            else
            {
                var m=Regex.Match(text,"(?is)<meta\\s+name\\s*=\\s*[\"']description[\"']\\s+content\\s*=\\s*[\"']((?:Silans )?RoR (?:Cheat|Admin) Panel)\\s+(\\d+\\.\\d+\\.\\d+)");
                if(!m.Success)return false;name=m.Groups[1].Value;value=m.Groups[2].Value;
            }
            if(!Regex.IsMatch(name,@"^(?:Silans )?RoR (?:Cheat|Admin) Panel$",RegexOptions.IgnoreCase)||!SemVer.IsMatch(value)||!Version.TryParse(value,out var verObj))return false;
            _published=verObj;_name=name;_tracked=!fallback&&text.Contains(TrackedOpen);return true;
        }
        internal static void Tick()
        {
            if(!_autoChecked && ChannelPlugin.WindowOpened()){_autoChecked=true;Start(false);} if(_op==null||!_op.isDone)return;
            bool ok=false;
            try{if(_request.result==UnityWebRequest.Result.Success)ok=Parse(_request.downloadHandler.text,_fallback);}
            catch{}
            bool tryPage=!ok&&!_fallback;Dispose();
            if(tryPage)Start(true);else _state=ok?2:3;
        }
        internal static void DrawUpdateNotice()
        {
            if(_published==null||!Version.TryParse(ChannelPlugin.ShownVersion,out var installed)||_published<=installed)return;
            var old=GUI.backgroundColor;GUI.backgroundColor=ThemeButtons.Active();
            if(GUILayout.Button(Tr("\u0414\u043e\u0441\u0442\u0443\u043f\u043d\u043e \u043e\u0431\u043d\u043e\u0432\u043b\u0435\u043d\u0438\u0435","Update available","Actualizacion disponible")+" "+_published,GUILayout.Height(27f)))Application.OpenURL(_tracked?TrackedOpen:Page);
            GUI.backgroundColor=old;
        }
        internal static void Draw()
        {
            GUILayout.BeginVertical(GUI.skin.box);
            GUILayout.Label(Tr("\u041e\u0431\u043d\u043e\u0432\u043b\u0435\u043d\u0438\u044f","Updates","Actualizaciones"));
            GUILayout.Label("Silans RoR Admin Panel "+ChannelPlugin.ShownVersion);
            GUILayout.BeginHorizontal();
            var prev=GUI.enabled;GUI.enabled=prev&&_state!=1;
            if(GUILayout.Button(Tr("\u041f\u0440\u043e\u0432\u0435\u0440\u0438\u0442\u044c \u043e\u0431\u043d\u043e\u0432\u043b\u0435\u043d\u0438\u044f","Check for updates","Buscar actualizaciones"),GUILayout.Height(28f)))Start(false);
            GUI.enabled=prev;
            if(_published!=null&&Version.TryParse(ChannelPlugin.ShownVersion,out var installed)&&_published>installed)
            {
                var old=GUI.backgroundColor;GUI.backgroundColor=ThemeButtons.Active();
                if(GUILayout.Button(Tr("\u0421\u043a\u0430\u0447\u0430\u0442\u044c","Download","Descargar"),GUILayout.Height(28f)))Application.OpenURL(_tracked?TrackedOpen:Page);
                GUI.backgroundColor=old;
            }
            else if(GUILayout.Button(Tr("\u041e\u0442\u043a\u0440\u044b\u0442\u044c \u0441\u0430\u0439\u0442","Open website","Abrir sitio"),GUILayout.Height(28f)))Application.OpenURL(Page);
            GUILayout.EndHorizontal();
            if(_state==1)GUILayout.Label(Tr("\u041f\u0440\u043e\u0432\u0435\u0440\u044f\u044e...","Checking...","Comprobando..."));
            else if(_state==3)GUILayout.Label(Tr("\u0421\u0430\u0439\u0442 \u043d\u0435 \u043e\u0442\u0432\u0435\u0442\u0438\u043b \u0438\u043b\u0438 \u0432\u0435\u0440\u0441\u0438\u044f \u043d\u0435\u0434\u043e\u0441\u0442\u0443\u043f\u043d\u0430.","Could not read the published version.","No se pudo leer la version publicada."));
            else if(_state==2&&_published!=null)
            {
                GUILayout.Label(Tr("\u041d\u0430 \u0441\u0430\u0439\u0442\u0435: ","Published: ","Publicada: ")+_name+" "+_published);
                if(Version.TryParse(ChannelPlugin.ShownVersion,out var local))
                    GUILayout.Label(_published>local?Tr("\u0415\u0441\u0442\u044c \u043e\u0431\u043d\u043e\u0432\u043b\u0435\u043d\u0438\u0435","Update available","Actualizacion disponible"):_published==local?Tr("\u0423 \u0432\u0430\u0441 \u0441\u0432\u0435\u0436\u0430\u044f \u0432\u0435\u0440\u0441\u0438\u044f","Up to date","Al dia"):Tr("\u0412\u0430\u0448\u0430 \u043b\u043e\u043a\u0430\u043b\u044c\u043d\u0430\u044f \u0432\u0435\u0440\u0441\u0438\u044f \u043d\u043e\u0432\u0435\u0435","Local beta is newer than the public release","La beta local es mas nueva"));
            }
            GUILayout.EndVertical();
        }
    }
}