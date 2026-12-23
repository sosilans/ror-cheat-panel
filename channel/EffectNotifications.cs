using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using RoR2;
using UnityEngine;

namespace RoRCheatPanel.Channel
{
    internal static class EffectNotifications
    {
        private static readonly BindingFlags Flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static;
        private static readonly Type Runtime = Type.GetType("RoRCheatPanel.CheatRuntime, RoRCheatPanel");
        private static readonly string[] Fields = {"GodMode","Noclip","InfiniteSkills","InfiniteEquipment"};
        private static readonly FieldInfo[] StateFields = Array.ConvertAll(Fields, name => Runtime?.GetField(name,Flags));
        private static readonly MethodInfo Targets = Type.GetType("RoRCheatPanel.GameUtil, RoRCheatPanel")?.GetMethod("Targets",Flags);
        private static readonly MethodInfo Toast = Type.GetType("RoRCheatPanel.UI.UiHelpers, RoRCheatPanel")?.GetMethod("Toast",Flags,null,new[]{typeof(string)},null);
        private static readonly MethodInfo Loc = Type.GetType("RoRCheatPanel.Loc, RoRCheatPanel")?.GetMethod("T",Flags,null,new[]{typeof(string)},null);

        public static void Install(Harmony harmony)
        {
            foreach(var tab in new[] {"ToolsTab","SkillsTab"})
            {
                var type = Type.GetType("RoRCheatPanel.UI.Tabs."+tab+", RoRCheatPanel");
                var draw = type?.GetMethod(tab=="ToolsTab"?"DrawToggles":"Draw",Flags);
                if (draw != null) harmony.Patch(draw,
                    prefix:new HarmonyMethod(typeof(EffectNotifications),nameof(Before)),
                    postfix:new HarmonyMethod(typeof(EffectNotifications),nameof(After)));
            }
        }

        private static int Read()
        {
            int bits=0;
            for(int i=0;i<StateFields.Length;i++)
                if(StateFields[i]?.GetValue(null) is bool b && b) bits |= 1<<i;
            return bits;
        }

        private static void Before(out int __state) { __state=Read(); }
        private static void After(int __state)
        {
            var now=Read();
            var changed=now^__state;
            if(changed==0 || Toast==null || Loc==null) return;
            var local = LocalUserManager.GetFirstLocalUser()?.currentNetworkUser;
            var selected = Targets?.Invoke(null,null) as IEnumerable<NetworkUser>;
            bool self = false;
            if(local!=null && selected!=null)
                foreach(var user in selected) if(user==local) {self=true;break;}
            for(int i=0;i<StateFields.Length;i++)
            {
                if((changed&(1<<i))==0 || (i!=1 && !self)) continue;
                var on=(now&(1<<i))!=0;
                var key = i==0 ? (on?"god_on":"god_off") :
                    i==1 ? (on?"noclip_on":"noclip_off") :
                    i==2 ? (on?"dot_inf_skills_on":"dot_inf_skills_off") :
                    (on?"dot_inf_equip_on":"dot_inf_equip_off");
                var message = Loc.Invoke(null,new object[]{key}) as string;
                if(!string.IsNullOrEmpty(message)) Toast.Invoke(null,new object[]{message});
            }
        }
    }
}