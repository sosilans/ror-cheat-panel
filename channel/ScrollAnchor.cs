using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using UnityEngine;
namespace RoRCheatPanel.Channel
{
    internal static class ScrollAnchor
    {
        private sealed class State {public float Height,View,Before;public bool Valid;}
        private static readonly Dictionary<string,State> States=new Dictionary<string,State>();
        private static readonly Dictionary<string,FieldInfo> Fields=new Dictionary<string,FieldInfo>();
        private static readonly BindingFlags Flags=BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Static;
        private static State Get(string key){if(!States.TryGetValue(key,out var s))States[key]=s=new State();return s;}
        internal static void Begin(string key,Vector2 scroll){Get(key).Before=scroll.y;GUILayout.BeginVertical();}
        internal static float EndContent()
        {
            GUILayout.EndVertical();
            return Event.current.type==EventType.Repaint?GUILayoutUtility.GetLastRect().height:0;
        }
        internal static Vector2 Finish(string key,Vector2 current,float height,float viewport)
        {
            if(Event.current.type!=EventType.Repaint||height<=0||viewport<=0)return current;
            var s=Get(key);
            float oldLimit=Mathf.Max(0,s.Height-s.View),newLimit=Mathf.Max(0,height-viewport);
            // Preserve distance from the bottom, but do not jump when the user was reading the top.
            float bottom=Mathf.Max(0,oldLimit-s.Before);
            if(s.Valid&&oldLimit>1&&bottom<=Mathf.Max(85f,s.View*.20f)&&Mathf.Abs(newLimit-oldLimit)>1f)
                current.y=Mathf.Clamp(newLimit-bottom,0,newLimit);
            s.Height=height;s.View=viewport;s.Valid=true;return current;
        }
        internal static void Install(Harmony h)
        {
            foreach(var name in new[]{"ItemsTab","EquipmentTab","CharactersTab","SkillsTab","AchievementsTab","StagesTab","PlayersTab","ToolsTab","PresetsTab","RunTab","TeamsTab"})
            {
                var t=Type.GetType("RoRCheatPanel.UI.Tabs."+name+", RoRCheatPanel");
                var method=t?.GetMethod("Draw",Flags);var f=t?.GetField("_scroll",Flags);
                if(method==null||f==null)continue;Fields[name]=f;
                var transpiler=new HarmonyMethod(typeof(ScrollAnchor),nameof(Rewrite)){priority=Priority.Last};
                h.Patch(method,transpiler:transpiler);
            }
        }
        private static IEnumerable<CodeInstruction> Rewrite(IEnumerable<CodeInstruction> instructions,MethodBase __originalMethod)
        {
            var code=new List<CodeInstruction>(instructions);var key=__originalMethod.DeclaringType.Name;
            var start=AccessTools.Method(typeof(GUILayout),"BeginScrollView",new[]{typeof(Vector2),typeof(GUILayoutOption[])});
            var end=AccessTools.Method(typeof(GUILayout),"EndScrollView",Type.EmptyTypes);
            var fixedScroll=AccessTools.Method(typeof(PanelResize),nameof(PanelResize.VerticalScroll));
            int a=code.FindIndex(x=>Equals(x.operand,start)||Equals(x.operand,fixedScroll));
            int b=code.FindLastIndex(x=>Equals(x.operand,end));
            if(a<0||b<=a)return code;
            var beginKey=new CodeInstruction(OpCodes.Ldstr,key);beginKey.labels.AddRange(code[a].labels);code[a].labels.Clear();
            code.Insert(a,beginKey);code[a+1].operand=AccessTools.Method(typeof(ScrollAnchor),nameof(BeginTab));
            b++;var endKey=new CodeInstruction(OpCodes.Ldstr,key);endKey.labels.AddRange(code[b].labels);code[b].labels.Clear();code.Insert(b,endKey);code[b+1].operand=AccessTools.Method(typeof(ScrollAnchor),nameof(EndTab));
            return code;
        }
        private static Vector2 BeginTab(Vector2 scroll,GUILayoutOption[] options,string key)
        {
            var next=key=="PresetsTab"?PanelResize.VerticalScroll(scroll,options):GUILayout.BeginScrollView(scroll,options);
            Begin(key,scroll);if(key=="ToolsTab")LobbySize.DrawBox();return next;
        }
        private static void EndTab(string key)
        {
            float content=EndContent();GUILayout.EndScrollView();
            if(Event.current.type!=EventType.Repaint)return;
            var viewport=GUILayoutUtility.GetLastRect().height;
            if(Fields.TryGetValue(key,out var f)&&f.GetValue(null) is Vector2 scroll)f.SetValue(null,Finish(key,scroll,content,viewport));
        }
    }
}