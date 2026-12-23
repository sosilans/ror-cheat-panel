using System;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace RoRCheatPanel.Channel
{
    internal static class ThemePortraits
    {
        private static readonly BindingFlags Flags=BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Static;
        private static readonly Type Theme=Type.GetType("RoRCheatPanel.UiTheme, RoRCheatPanel");
        private static readonly MethodInfo Icon=Theme?.GetMethod("Icon",Flags);
        private static readonly MethodInfo Key=Theme?.GetMethod("LocKey",Flags);
        private static readonly MethodInfo Set=Theme?.GetMethod("Set",Flags);
        private static readonly MethodInfo Accent=Theme?.GetMethod("AccentOf",Flags);
        private static readonly MethodInfo Off=Theme?.GetMethod("OffOf",Flags);
        private static readonly PropertyInfo Current=Theme?.GetProperty("Current",Flags);
        private static readonly MethodInfo Loc=Type.GetType("RoRCheatPanel.Loc, RoRCheatPanel")?.GetMethod("T",Flags,null,new[]{typeof(string)},null);
        internal static void Install(Harmony harmony)
        {
            var tab=Type.GetType("RoRCheatPanel.UI.Tabs.AboutTab, RoRCheatPanel");
            var method=tab?.GetMethod("ThemeButton",Flags);
            if(method!=null) harmony.Patch(method,prefix:new HarmonyMethod(typeof(ThemePortraits),nameof(Draw)));
        }
        private static bool Draw(object __0)
        {
            if(__0==null || Icon==null || Key==null || Set==null || Accent==null || Off==null || Current==null || Loc==null) return true;
            var args=new[]{__0};
            var icon=Icon.Invoke(null,args) as Texture;
            var key=Key.Invoke(null,args) as string;
            var name=Loc.Invoke(null,new object[]{key}) as string ?? __0.ToString();
            bool selected=Equals(Current.GetValue(null),__0);
            var accent=Accent.Invoke(null,args) is Color a ? a : Color.white;
            var color=selected?accent:(Off.Invoke(null,args) is Color o ? o : Color.gray);
            var rect=GUILayoutUtility.GetRect(88f,84f,GUILayout.Width(88f),GUILayout.Height(84f));
            var prev=GUI.backgroundColor;
            GUI.backgroundColor=color;
            if(GUI.Button(rect,new GUIContent(string.Empty,name))) Set.Invoke(null,args);
            GUI.backgroundColor=prev;
            if(Event.current.type==EventType.Repaint)
            {
                var inner=new Rect(rect.x+6f,rect.y+6f,rect.width-12f,rect.height-12f);
                if(icon!=null) GUI.DrawTexture(inner,icon,ScaleMode.ScaleToFit,true);
                else
                {
                    var old=GUI.color;
                    GUI.color=accent;
                    GUI.DrawTexture(inner,Texture2D.whiteTexture,ScaleMode.ScaleToFit,true);
                    GUI.color=old;
                }
                if(selected)
                {
                    var old=GUI.color;
                    GUI.color=accent;
                    GUI.DrawTexture(new Rect(rect.x+2f,rect.yMax-5f,rect.width-4f,3f),Texture2D.whiteTexture);
                    GUI.color=old;
                }
            }
            return false;
        }
    }
}