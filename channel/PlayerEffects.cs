using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using RoR2;
using UnityEngine;
using UnityEngine.Networking;

namespace RoRCheatPanel.Channel
{
    // Selection is a UI input, never a continuously applied effect target.
    internal static class PlayerEffects
    {
        private const BindingFlags Flags = BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Static;
        private static readonly Type Runtime=Type.GetType("RoRCheatPanel.CheatRuntime, RoRCheatPanel");
        private static readonly Type Admin=Type.GetType("RoRCheatPanel.PlayerAdmin, RoRCheatPanel");
        private static readonly Type Helpers=Type.GetType("RoRCheatPanel.UI.UiHelpers, RoRCheatPanel");
        private static readonly MethodInfo TargetsMethod=Type.GetType("RoRCheatPanel.GameUtil, RoRCheatPanel")?.GetMethod("Targets",Flags);
        private static readonly MethodInfo Toggle=Helpers?.GetMethod("ToggleButton",Flags,null,new[]{typeof(string),typeof(bool),typeof(float)},null);
        private static readonly MethodInfo IsGod=Admin?.GetMethod("IsGod",Flags);
        private static readonly MethodInfo SetGod=Admin?.GetMethod("SetGod",Flags);
        private static readonly MethodInfo Loc=Type.GetType("RoRCheatPanel.Loc, RoRCheatPanel")?.GetMethod("T",Flags,null,new[]{typeof(string)},null);
        private static readonly MethodInfo Toast=Helpers?.GetMethod("Toast",Flags,null,new[]{typeof(string)},null);
        private static readonly HashSet<NetworkUser> Skills=new HashSet<NetworkUser>();
        private static readonly HashSet<NetworkUser> Equipment=new HashSet<NetworkUser>();
        private static Run _run;
        internal static List<NetworkUser> ScopedTargets;
        private static string T(string key)=>Loc?.Invoke(null,new object[]{key}) as string??key;
        private static NetworkUser Local()=>LocalUserManager.GetFirstLocalUser()?.currentNetworkUser;
        private static bool God(NetworkUser u)=>IsGod?.Invoke(null,new object[]{u}) is bool b&&b;

        internal static List<NetworkUser> Selected()
        {
            var list=new List<NetworkUser>();
            if(TargetsMethod?.Invoke(null,null) is IEnumerable<NetworkUser> users)
                foreach(var u in users) if(u!=null&&!list.Contains(u)) list.Add(u);
            return list;
        }

        internal static void Install(Harmony harmony)
        {
            if (Toggle==null||IsGod==null||SetGod==null||TargetsMethod==null) throw new InvalidOperationException("Missing player effect UI methods");
            foreach(var name in new[]{"SkillsTab"})
            {
                var tab=Type.GetType("RoRCheatPanel.UI.Tabs."+name+", RoRCheatPanel");
                var draw=tab?.GetMethod(name=="ToolsTab"?"DrawToggles":"Draw",Flags);
                if(draw!=null) harmony.Patch(draw,transpiler:new HarmonyMethod(typeof(PlayerEffects),nameof(ReplaceToggles)));
            }
            harmony.Patch(TargetsMethod,prefix:new HarmonyMethod(typeof(PlayerEffects),nameof(TargetOverride)));
            var inf=Runtime?.GetMethod("ApplyInfinite",Flags);
            if(inf!=null) harmony.Patch(inf,prefix:new HarmonyMethod(typeof(PlayerEffects),nameof(ApplyInfinite)));
            var status=Type.GetType("RoRCheatPanel.UI.CheatWindow, RoRCheatPanel")?.GetMethod("DrawStatus",Flags);
            if(status!=null)harmony.Patch(status,transpiler:new HarmonyMethod(typeof(PlayerEffects),nameof(GodStatus)));
            var hotkey=Runtime?.GetMethod("ToggleGodMode",Flags);
            if(hotkey!=null) harmony.Patch(hotkey,prefix:new HarmonyMethod(typeof(PlayerEffects),nameof(Hotkey)));
        }

        private static bool LocalGodOn(){var user=Local();return user!=null&&God(user);}
        private static IEnumerable<CodeInstruction> GodStatus(IEnumerable<CodeInstruction> instructions)
        {
            foreach(var ins in instructions)
            {
                if(ins.opcode==System.Reflection.Emit.OpCodes.Ldsfld&&ins.operand is FieldInfo f&&f.DeclaringType==Runtime&&f.Name=="GodMode")
                {ins.opcode=System.Reflection.Emit.OpCodes.Call;ins.operand=AccessTools.Method(typeof(PlayerEffects),nameof(LocalGodOn));}
                yield return ins;
            }
        }
        private static IEnumerable<CodeInstruction> ReplaceToggles(IEnumerable<CodeInstruction> instructions)
        {
            foreach(var code in instructions)
            {
                if(code.operand is MethodInfo m&&m==Toggle) code.operand=AccessTools.Method(typeof(PlayerEffects),nameof(DrawToggle));
                yield return code;
            }
        }

        private static bool DrawToggle(string label,bool oldValue,float width)
        {
            bool god=label=="Godmode";
            bool skill=label==T("inf_skills");
            bool equip=label==T("inf_equip");
            if(!god&&!skill&&!equip) return (bool)Toggle.Invoke(null,new object[]{label,oldValue,width});
            EnsureRun();
            var selected=Selected();
            var set=skill?Skills:Equipment;
            int count=0;
            foreach(var u in selected) if((god?God(u):set.Contains(u))&&!StageEffects.IsTemporary(u,god?"SetGod":skill?"Skills":"Equipment")) count++;
            bool on=selected.Count>0&&count==selected.Count;
            string caption=count>0&&!on?label+" ("+count+"/"+selected.Count+")":label;
            if((bool)Toggle.Invoke(null,new object[]{caption,on,width})!=on&&NetworkServer.active&&selected.Count>0)
            {
                foreach(var u in selected)
                {
                    StageEffects.Mark(u,god?"SetGod":skill?"Skills":"Equipment",false); if(god) SetGod.Invoke(null,new object[]{u,!on});
                    else if(on) set.Remove(u);
                    else set.Add(u);
                }
                if(!god&&selected.Contains(Local()))
                    Toast?.Invoke(null,new object[]{T(skill?(!on?"dot_inf_skills_on":"dot_inf_skills_off"):(!on?"dot_inf_equip_on":"dot_inf_equip_off"))});
            }
            // Do not write the old global fields; only the explicitly clicked users changed.
            return oldValue;
        }

        private static bool TargetOverride(ref IEnumerable<NetworkUser> __result)
        {
            if(ScopedTargets==null) return true;
            __result=ScopedTargets;
            return false;
        }

        private static bool Hotkey()
        {
            var u=Local();
            if(NetworkServer.active&&u!=null)
            {
                var on=!God(u);
                StageEffects.Mark(u,"SetGod",false); SetGod.Invoke(null,new object[]{u,on});
            }
            return false;
        }

        internal static void ResetSelected()
        {
            foreach(var u in Selected())
            {
                if(NetworkServer.active&&God(u)) SetGod.Invoke(null,new object[]{u,false});
                Skills.Remove(u);
                Equipment.Remove(u);
            }
        }

        private static void EnsureRun()
        {
            if(!ReferenceEquals(_run,Run.instance)||!NetworkServer.active)
            {
                Skills.Clear(); Equipment.Clear(); _run=Run.instance;
            }
            Skills.RemoveWhere(u=>u==null);
            Equipment.RemoveWhere(u=>u==null);
        }

                        private static bool PermanentButton(string label,bool active,bool temporary=false)
        {
            var prev=GUI.backgroundColor;if(active)GUI.backgroundColor=ThemeButtons.Active();
            bool clicked=GUILayout.Button(new GUIContent(label+(temporary?" *":""),temporary?StageEffects.Tr("\u0412\u0440\u0435\u043c\u0435\u043d\u043d\u043e. \u041d\u0430\u0436\u043c\u0438, \u0447\u0442\u043e\u0431\u044b \u0441\u0434\u0435\u043b\u0430\u0442\u044c \u043f\u043e\u0441\u0442\u043e\u044f\u043d\u043d\u044b\u043c.","Temporary. Click to make persistent.","Temporal. Pulsar para mantener."):""),GUILayout.Height(28f));
            GUI.backgroundColor=prev;return clicked;
        }
        private static void PersistentAdmin(NetworkUser u,string label,string getter,string setter)
        {
            bool actual=Admin?.GetMethod(getter,Flags)?.Invoke(null,new object[]{u}) is bool b&&b;
            bool temp=actual&&StageEffects.IsTemporary(u,setter);
            if(PermanentButton(label,actual,temp))
            {
                StageEffects.Mark(u,setter,false);
                Admin?.GetMethod(setter,Flags)?.Invoke(null,new object[]{u,!actual||temp});
            }
        }
        private static void PersistentSet(NetworkUser u,HashSet<NetworkUser> set,string key,string label)
        {
            bool actual=set.Contains(u); bool temp=actual&&StageEffects.IsTemporary(u,key);
            if(PermanentButton(label,actual,temp))
            {
                StageEffects.Mark(u,key,false);if(actual&&!temp)set.Remove(u);else set.Add(u);
            }
        }
        internal static bool DrawPersistentRows()
        {
            EnsureRun();
            GUILayout.BeginVertical(GUI.skin.box);GUILayout.Label(StageEffects.Tr("\u041f\u043e\u0441\u0442\u043e\u044f\u043d\u043d\u044b\u0435 \u044d\u0444\u0444\u0435\u043a\u0442\u044b","Persistent effects","Efectos persistentes"));
            StageEffects.DrawToolsNote();
            var all=Type.GetType("RoRCheatPanel.GameUtil, RoRCheatPanel")?.GetMethod("AllUsers",Flags)?.Invoke(null,null) as IEnumerable<NetworkUser>;
            if(NetworkServer.active&&Run.instance!=null&&all!=null)foreach(var u in all)
            {
                if(u==null)continue;bool host=u==Local();
                GUILayout.BeginVertical(GUI.skin.box);
                GUILayout.Label(u.userName+(host?" [Host]":""));
                GUILayout.BeginHorizontal();
                PersistentAdmin(u,StageEffects.Tr("\u0411\u0435\u0441\u0441\u043c\u0435\u0440\u0442\u0438\u0435","Godmode","Invulnerable"),"IsGod","SetGod");
                PersistentAdmin(u,StageEffects.Tr("\u0417\u0430\u043c\u043e\u0440\u043e\u0437\u043a\u0430","Freeze","Congelar"),"IsFrozen","SetFrozen");
                EnemyCloak.DrawPersistent(u);
                if(host)PersistentAdmin(u,"Noclip","IsNoclip","SetNoclip");
                GuestFlight.DrawPersistentUser(u);
                GUILayout.EndHorizontal();GUILayout.BeginHorizontal();
                PersistentSet(u,Skills,"Skills",T("inf_skills"));
                PersistentSet(u,Equipment,"Equipment",T("inf_equip"));
                if(GUILayout.Button(StageEffects.Tr("\u0425\u0438\u043b","Heal","Curar"),GUILayout.Height(28f)))
                {
                    var old=ScopedTargets;
                    try{ScopedTargets=new List<NetworkUser>{u};Type.GetType("RoRCheatPanel.GameUtil, RoRCheatPanel")?.GetMethod("HealFull",Flags)?.Invoke(null,null);}
                    finally{ScopedTargets=old;}
                }
                HostVanilla.DrawRevive(u);GUILayout.EndHorizontal();
                if(host)DrawNoclipSpeed();
                GuestFlight.DrawPersistentSpeed(u);
                GUILayout.EndVertical();
            }
            GUILayout.EndVertical();return false;
        }
        private static void DrawNoclipSpeed()
        {
            var field=Runtime?.GetField("NoclipSpeed",Flags);if(field==null)return;
            float speed=field.GetValue(null) is float f?f:22f;
            GUILayout.BeginHorizontal();GUILayout.Label("Noclip: "+Mathf.RoundToInt(speed),GUILayout.Width(165));
            float next=GUILayout.HorizontalSlider(speed,4f,600f);
            if(Mathf.Abs(next-speed)>0.01f)
            {
                field.SetValue(null,next);
                var entry=Type.GetType("RoRCheatPanel.CheatConfig, RoRCheatPanel")?.GetField("NoclipSpeed",Flags)?.GetValue(null);entry?.GetType().GetProperty("Value")?.SetValue(entry,next,null);
            }
            GUILayout.EndHorizontal();
        }
        internal static void Expire(NetworkUser user,bool skill){(skill?Skills:Equipment).Remove(user);}
        internal static void DrawWorldInfinite(NetworkUser user)
        {
            if(user==null||!NetworkServer.active||Run.instance==null)return;
            EnsureRun();
            GUILayout.BeginHorizontal();
            WorldInfinite(user,Skills,"Skills",T("inf_skills"));
            WorldInfinite(user,Equipment,"Equipment",T("inf_equip"));
            GUILayout.FlexibleSpace();
            GUILayout.EndHorizontal();
        }
        private static void WorldInfinite(NetworkUser u,HashSet<NetworkUser> set,string key,string label)
        {
            bool on=set.Contains(u);bool permanent=on&&!StageEffects.IsTemporary(u,key);
            var prev=GUI.backgroundColor;var enabled=GUI.enabled;
            if(on)GUI.backgroundColor=ThemeButtons.Active();
            GUI.enabled=enabled&&!permanent;
            if(GUILayout.Button(new GUIContent(label+(permanent?" ∞":""),StageEffects.Tr("\u0414\u043e \u0441\u043c\u0435\u043d\u044b \u044d\u0442\u0430\u043f\u0430","Until next stage; persistent effects are set in Tools","Hasta la siguiente etapa")),GUILayout.Height(28f)))
            {if(on)set.Remove(u);else set.Add(u);StageEffects.Mark(u,key,!on);}
            GUI.enabled=enabled;GUI.backgroundColor=prev;
        }
        private static bool ApplyInfinite()
        {
            EnsureRun();
            if(!NetworkServer.active||Run.instance==null) return false;
            foreach(var user in Skills)
            {
                var body=user.GetCurrentBody();
                if(body==null||body.skillLocator==null) continue;
                foreach(var skill in body.skillLocator.AllSkills)
                    if(skill!=null) skill.stock=skill.maxStock;
            }
            foreach(var user in Equipment)
                if(user.master!=null&&user.master.inventory!=null)
                    user.master.inventory.DeductActiveEquipmentCooldown(999f);
            return false;
        }
    }
}