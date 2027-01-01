using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using RoR2;
using UnityEngine;
using UnityEngine.Networking;
namespace RoRCheatPanel.Channel
{
    internal static class StageEffects
    {
        private static readonly Dictionary<NetworkUser,HashSet<string>> Temporary = new Dictionary<NetworkUser,HashSet<string>>();
        private static Run run;
        private static Stage stage;
        private static readonly BindingFlags Flags=BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Static;
        private static readonly Type Admin=Type.GetType("RoRCheatPanel.PlayerAdmin, RoRCheatPanel");
        internal static bool IsTemporary(NetworkUser u,string key)=>u!=null&&Temporary.TryGetValue(u,out var set)&&set.Contains(key);
        internal static void Mark(NetworkUser u,string key,bool on)
        {
            if(u==null)return;
            if(on){Tick();if(!Temporary.TryGetValue(u,out var set))Temporary[u]=set=new HashSet<string>();set.Add(key);}
            else if(Temporary.TryGetValue(u,out var set)){set.Remove(key);if(set.Count==0)Temporary.Remove(u);}
        }
        private static void AdminSet(NetworkUser u,bool on,string key)
        {Admin?.GetMethod(key,Flags)?.Invoke(null,new object[]{u,on});}
        internal static void SetGod(NetworkUser u,bool on){AdminSet(u,on,"SetGod");Mark(u,"SetGod",on);}
        internal static void SetFrozen(NetworkUser u,bool on){AdminSet(u,on,"SetFrozen");Mark(u,"SetFrozen",on);}
        internal static void SetNoclip(NetworkUser u,bool on){AdminSet(u,on,"SetNoclip");Mark(u,"SetNoclip",on);}
        internal static void Tick()
        {
            if(!NetworkServer.active){Temporary.Clear();run=null;stage=null;return;}
            var next=Stage.instance;
            if(!ReferenceEquals(run,Run.instance)||(next!=null&&!ReferenceEquals(stage,null)&&!ReferenceEquals(next,stage)))
            {
                var old=new Dictionary<NetworkUser,HashSet<string>>(Temporary);Temporary.Clear();
                run=Run.instance;stage=next; (Admin?.GetField("FreezePos",Flags)?.GetValue(null) as System.Collections.IDictionary)?.Clear();
                foreach(var pair in old){if(pair.Key==null)continue;foreach(var key in pair.Value)
                    switch(key){
                        case "Fly":GuestFlight.Expire(pair.Key);break;
                        case "Invisible":EnemyCloak.Expire(pair.Key);break;
                        case "Skills":PlayerEffects.Expire(pair.Key,true);break;
                        case "Equipment":PlayerEffects.Expire(pair.Key,false);break;
                        default:AdminSet(pair.Key,false,key);break;
                    }}
            }
            if(next!=null)stage=next;
        }
        internal static string Tr(string ru,string en,string es)
        {var l=Type.GetType("RoRCheatPanel.Loc, RoRCheatPanel");var v=l?.GetProperty("Current",Flags)?.GetValue(null)??l?.GetField("Current",Flags)?.GetValue(null);switch(v?.ToString()){case "En":return en;case "Es":return es;default:return ru;}}
        internal static void DrawWorldNote()=>GUILayout.Label(Tr("\u0414\u043e \u0441\u043b\u0435\u0434\u0443\u044e\u0449\u0435\u0433\u043e \u044d\u0442\u0430\u043f\u0430 (Tools: \u0434\u043e \u043e\u0442\u043a\u043b\u044e\u0447\u0435\u043d\u0438\u044f)","Until next stage (Tools: until turned off)","Hasta la siguiente etapa (Tools: hasta desactivar)"));
        internal static void DrawToolsNote()=>GUILayout.Label(Tr("\u042d\u0444\u0444\u0435\u043a\u0442\u044b Tools: \u0434\u043e \u043e\u0442\u043a\u043b\u044e\u0447\u0435\u043d\u0438\u044f","Tools effects: until turned off","Efectos Tools: hasta desactivar"));
    }
}