using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using RoR2;
using UnityEngine;
using UnityEngine.Networking;
namespace RoRCheatPanel.Channel
{
    internal static class PlayerStatsEditor
    {
        private const BindingFlags Flags=BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Static;
        private static readonly Type UtilType=Type.GetType("RoRCheatPanel.GameUtil, RoRCheatPanel");
        private static readonly Type Loc=Type.GetType("RoRCheatPanel.Loc, RoRCheatPanel");
        private static NetworkUser selected,pending;
        private static CharacterBody draftBody;
        private static float[] draft=new float[9];
        private static readonly string[] names={"HP","Shield","Damage","Atk spd","Move","Regen","Crit %","Jump","Jumps"};
        private static readonly float[] mins={1,0,0,.1f,0,0,0,0,0}, maxs={20000,20000,5000,20,40,500,100,80,20};
        internal static void Install(Harmony h)
        {
            var draw=Type.GetType("RoRCheatPanel.UI.Tabs.ToolsTab, RoRCheatPanel")?.GetMethod("DrawStats",Flags);
            if(draw!=null)h.Patch(draw,prefix:new HarmonyMethod(typeof(PlayerStatsEditor),nameof(Draw)));
        }
        private static string T(string key)=>Loc?.GetMethod("T",Flags,null,new[]{typeof(string)},null)?.Invoke(null,new object[]{key}) as string??key;
        private static string Tr(string ru,string en,string es)
        {
            var l=Loc?.GetProperty("Current",Flags)?.GetValue(null)??Loc?.GetField("Current",Flags)?.GetValue(null);
            return l?.ToString()=="En"?en:l?.ToString()=="Es"?es:ru;
        }
        private static void Load(CharacterBody b)
        {
            draftBody=b;
            if(b==null){Array.Clear(draft,0,draft.Length);return;}
            draft[0]=b.baseMaxHealth;draft[1]=b.baseMaxShield;draft[2]=b.baseDamage;draft[3]=b.baseAttackSpeed;
            draft[4]=b.baseMoveSpeed;draft[5]=b.baseRegen;draft[6]=b.baseCrit;draft[7]=b.baseJumpPower;draft[8]=b.baseJumpCount;
        }
        private static bool Draw()
        {
            var users=new List<NetworkUser>();
            if(UtilType?.GetMethod("AllUsers",Flags)?.Invoke(null,null) is IEnumerable<NetworkUser> all)
                foreach(var u in all)if(u!=null)users.Add(u);
            var local=LocalUserManager.GetFirstLocalUser();var own=local!=null?local.currentNetworkUser:null;
            if(Event.current.type==EventType.Layout)
            {
                if(pending!=null && users.Contains(pending)){selected=pending;pending=null;Load(selected.GetCurrentBody());}
                if(selected==null || !users.Contains(selected)){selected=own!=null&&users.Contains(own)?own:users.Count>0?users[0]:null;Load(selected!=null?selected.GetCurrentBody():null);}
                var current=selected!=null?selected.GetCurrentBody():null;
                if(current!=draftBody)Load(current);
            }
            GUILayout.BeginVertical(GUI.skin.box);
            GUILayout.Label(Tr("\u0425\u0430\u0440\u0430\u043a\u0442\u0435\u0440\u0438\u0441\u0442\u0438\u043a\u0438 \u0438\u0433\u0440\u043e\u043a\u0430","Player stats","Estadisticas del jugador"));
            GUILayout.BeginHorizontal();int n=0;
            foreach(var u in users)
            {
                var previous=GUI.backgroundColor;if(u==selected)GUI.backgroundColor=ThemeButtons.Active();
                if(GUILayout.Button(u.userName,GUILayout.Height(28f)))pending=u;
                GUI.backgroundColor=previous;
                if(++n%5==0 && n<users.Count){GUILayout.EndHorizontal();GUILayout.BeginHorizontal();}
            }
            GUILayout.EndHorizontal();
            bool target=selected!=null&&draftBody!=null&&draftBody==selected.GetCurrentBody();
            bool guest=selected!=null && selected!=own;
            if(guest)GUILayout.Label(Tr("\u0413\u043e\u0441\u0442\u044c: \u0441\u0442\u0430\u0442\u044b \u0441\u0435\u0440\u0432\u0435\u0440\u0430; \u0441\u0438\u043d\u0445\u0440\u043e\u043d\u0438\u0437\u0430\u0446\u0438\u044f \u043d\u0435 \u043f\u043e\u0434\u0442\u0432\u0435\u0440\u0436\u0434\u0435\u043d\u0430.","Guest: server-side stats; client sync is experimental.","Invitado: estadisticas del servidor; sincronizacion experimental."));
            var enabled=GUI.enabled;GUI.enabled=enabled&&target&&NetworkServer.active;
            GUILayout.BeginHorizontal();
            if(GUILayout.Button(T("read_stats"),GUILayout.Height(28f)))Load(draftBody);
            if(GUILayout.Button(T("apply_changes"),GUILayout.Height(28f)) && target && NetworkServer.active)
            {
                UtilType?.GetMethod("ApplyStats",Flags)?.Invoke(null,new object[]{draftBody,draft[0],draft[1],draft[2],draft[3],draft[4],draft[5],draft[6],draft[7],Mathf.RoundToInt(draft[8])});
            }
            GUILayout.EndHorizontal();
            for(int i=0;i<draft.Length;i++)
            {
                GUILayout.BeginHorizontal();
                GUILayout.Label(names[i]+" "+draft[i].ToString("0.##"),GUILayout.Width(140f));
                var next=GUILayout.HorizontalSlider(draft[i],mins[i],maxs[i]);
                if(!Mathf.Approximately(next,Mathf.Clamp(draft[i],mins[i],maxs[i])))draft[i]=i==8?Mathf.RoundToInt(next):next;
                GUILayout.EndHorizontal();
            }
            GUI.enabled=enabled;GUILayout.EndVertical();return false;
        }
    }
}