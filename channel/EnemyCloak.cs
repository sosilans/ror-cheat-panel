using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using RoR2;
using RoR2.CharacterAI;
using UnityEngine;
using UnityEngine.Networking;

namespace RoRCheatPanel.Channel
{
    internal static class EnemyCloak
    {
        private static readonly HashSet<CharacterBody> Applied = new HashSet<CharacterBody>();
        private static readonly HashSet<CharacterBody> OwnedBuff = new HashSet<CharacterBody>();
        private static readonly List<CharacterBody> Drop = new List<CharacterBody>();
        private static readonly FieldInfo CurrentEnemy = AccessTools.Field(typeof(BaseAI), "<currentEnemy>k__BackingField");
        private static readonly FieldInfo CustomEnemy = AccessTools.Field(typeof(BaseAI), "<customTarget>k__BackingField");
        private static readonly HashSet<NetworkUser> Enabled = new HashSet<NetworkUser>();
        private static Run _run;
        private static MethodInfo _targets;
        private static MethodInfo _toggle;

        public static void Install(Harmony harmony, BepInEx.Configuration.ConfigFile file)
        {

            var util = Type.GetType("RoRCheatPanel.GameUtil, RoRCheatPanel");
            _targets = util?.GetMethod("Targets", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static);
            var helpers = Type.GetType("RoRCheatPanel.UI.UiHelpers, RoRCheatPanel");
            _toggle = helpers?.GetMethod(
                "ToggleButton",
                BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static,
                null,
                new[] { typeof(string), typeof(bool), typeof(float) },
                null);

            var search = AccessTools.Method(typeof(BullseyeSearch), nameof(BullseyeSearch.GetResults));
            if (search != null)
                harmony.Patch(search, postfix: new HarmonyMethod(typeof(EnemyCloak), nameof(HideFromSearch)));
        }

        public static void Tick()
        {
            if (!NetworkServer.active)
                return;

            EnsureRun();
            var want = new HashSet<CharacterBody>();
            if (Run.instance != null)
            {
                foreach (var user in Enabled)
                {
                    var body = user != null ? user.GetCurrentBody() : null;
                    if (body == null)
                        continue;
                    want.Add(body);
                    Ensure(body);
                }
            }

            Drop.Clear();
            foreach (var body in Applied)
            {
                if (body == null || !want.Contains(body))
                    Drop.Add(body);
            }

            for (var i = 0; i < Drop.Count; i++)
                Release(Drop[i]);

            if (want.Count > 0)
                ReleaseAggro(want);
        }

        private static void EnsureRun()
        {
            if (!ReferenceEquals(_run, Run.instance))
            {
                Enabled.Clear();
                _run = Run.instance;
            }
            Enabled.RemoveWhere(user => user == null);
        }

        private static IEnumerable<CodeInstruction> InsertRow(IEnumerable<CodeInstruction> instructions)
        {
            var draw = AccessTools.Method(typeof(EnemyCloak), nameof(DrawToggle));
            foreach (var ins in instructions)
            {
                if (ins.operand is MethodInfo method && method.DeclaringType == typeof(GUILayout) && method.Name == "EndVertical")
                {
                    var load = new CodeInstruction(OpCodes.Ldarg_0);
                    load.labels.AddRange(ins.labels);
                    ins.labels.Clear();
                    yield return load;
                    yield return new CodeInstruction(OpCodes.Call, draw);
                }
                yield return ins;
            }
        }

        internal static void DrawAllToggle()
        {
            EnsureRun();
            var method=Type.GetType("RoRCheatPanel.GameUtil, RoRCheatPanel")?.GetMethod("AllUsers",BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Static);
            var users=new List<NetworkUser>(Users(method));
            bool on=users.Count>0 && users.TrueForAll(u=>Enabled.Contains(u));
            var previous=GUI.backgroundColor;if(on)GUI.backgroundColor=ThemeButtons.Active();
            var label=Lang()=="En"?"All Invisible":Lang()=="Es"?"Todos invisibles":"\u041d\u0435\u0432\u0438\u0434\u0438\u043c\u043e\u0441\u0442\u044c \u0432\u0441\u0435\u043c";
            var tip=Lang()=="En"?"Toggle invisibility for all current players, regardless of selection.":Lang()=="Es"?"Activa o desactiva la invisibilidad de todos los jugadores.":"\u0412\u043a\u043b\u044e\u0447\u0438\u0442\u044c \u0438\u043b\u0438 \u0432\u044b\u043a\u043b\u044e\u0447\u0438\u0442\u044c \u043d\u0435\u0432\u0438\u0434\u0438\u043c\u043e\u0441\u0442\u044c \u0432\u0441\u0435\u043c.";
            if(GUILayout.Button(new GUIContent(label,tip),GUILayout.Height(28f)) && NetworkServer.active && Run.instance!=null)
            {
                foreach(var user in users){if(on)Enabled.Remove(user);else Enabled.Add(user);StageEffects.Mark(user,"Invisible",!on);}
                Tick();
            }
            GUI.backgroundColor=previous;
        }
                internal static void DrawPersistent(NetworkUser user)
        {
            if(user==null)return;EnsureRun();bool on=Enabled.Contains(user),temp=on&&StageEffects.IsTemporary(user,"Invisible");var old=GUI.backgroundColor;if(on)GUI.backgroundColor=ThemeButtons.Active();
            if(GUILayout.Button(StageEffects.Tr("\u041d\u0435\u0432\u0438\u0434\u0438\u043c\u043e\u0441\u0442\u044c","Invisible","Invisible")+(temp?" *":""),GUILayout.Height(28f)))
            {StageEffects.Mark(user,"Invisible",false);if(on&&!temp)Enabled.Remove(user);else Enabled.Add(user);Tick();}
            GUI.backgroundColor=old;
        }
        internal static void DrawToggle(NetworkUser user)
        {
            if (user == null || !NetworkServer.active) return;
            EnsureRun();
            var on = Enabled.Contains(user);
            var previous = GUI.backgroundColor;
            if (on) GUI.backgroundColor = ThemeButtons.Active();
            var label = Lang()=="En" ? "Invisible" : Lang()=="Es" ? "Invisible" : "\u041d\u0435\u0432\u0438\u0434\u0438\u043c\u043e\u0441\u0442\u044c";
            var tip = Lang()=="En" ? "Enemies ignore this player only." : Lang()=="Es" ? "Los enemigos ignoran solo a este jugador." : "\u0412\u0440\u0430\u0433\u0438 \u0438\u0433\u043d\u043e\u0440\u0438\u0440\u0443\u044e\u0442 \u0442\u043e\u043b\u044c\u043a\u043e \u044d\u0442\u043e\u0433\u043e \u0438\u0433\u0440\u043e\u043a\u0430.";
            var clicked=GUILayout.Button(new GUIContent(label,tip), GUILayout.Width(112f), GUILayout.Height(28f));
            GUI.backgroundColor=previous;
            if (!clicked) return;
            if (on) Enabled.Remove(user); else Enabled.Add(user); StageEffects.Mark(user,"Invisible",!on);
            Tick();
        }

        internal static void Expire(NetworkUser user){Enabled.Remove(user);} private static void Ensure(CharacterBody body)
        {
            var cloak = RoR2Content.Buffs.Cloak;
            if (cloak == null || body == null)
                return;
            if (!body.HasBuff(cloak))
            {
                body.AddBuff(cloak);
                OwnedBuff.Add(body);
            }
            Applied.Add(body);
        }

        private static void Release(CharacterBody body)
        {
            Applied.Remove(body);
            var cloak = RoR2Content.Buffs.Cloak;
            if (OwnedBuff.Remove(body) && body != null && cloak != null && body.HasBuff(cloak))
                body.RemoveBuff(cloak);
        }

        private static void ReleaseAggro(HashSet<CharacterBody> hidden)
        {
            var ais = InstanceTracker.GetInstancesList<BaseAI>();
            if (ais == null)
                return;
            for (var i = 0; i < ais.Count; i++)
            {
                var ai = ais[i];
                if (ai == null)
                    continue;
                Clear(ai, hidden, true);
                Clear(ai, hidden, false);
            }
        }

        private static void Clear(BaseAI ai, HashSet<CharacterBody> hidden, bool custom)
        {
            var field = custom ? CustomEnemy : CurrentEnemy;
            if (field == null || !(field.GetValue(ai) is BaseAI.Target target))
                return;
            var body = target.characterBody;
            if (body == null || !hidden.Contains(body))
                return;
            var viewer = ai.body;
            if (viewer != null && viewer.teamComponent != null && body.teamComponent != null
                && !TeamManager.IsTeamEnemy(viewer.teamComponent.teamIndex, body.teamComponent.teamIndex))
                return;
            target.Reset();
            field.SetValue(ai, target);
            if (!custom)
                ai.enemyAttention = 0f;
        }

        private static void HideFromSearch(BullseyeSearch __instance, ref IEnumerable<HurtBox> __result)
        {
            if (__result == null || Applied.Count == 0)
                return;
            var viewer = __instance != null ? __instance.viewer : null;
            var list = new List<HurtBox>();
            foreach (var box in __result)
            {
                if (box == null || !HiddenFrom(box, viewer))
                    list.Add(box);
            }

            __result = list;
        }

        private static bool HiddenFrom(HurtBox box, CharacterBody viewer)
        {
            var health = box.healthComponent;
            var body = health != null ? health.body : null;
            if (body == null || !Applied.Contains(body))
                return false;
            if (viewer == null || viewer.teamComponent == null || body.teamComponent == null)
                return true;
            return TeamManager.IsTeamEnemy(viewer.teamComponent.teamIndex, body.teamComponent.teamIndex);
        }

        private static IEnumerable<NetworkUser> Users(MethodInfo method)
        {
            if (method == null || !(method.Invoke(null, null) is System.Collections.IEnumerable items))
                yield break;
            foreach (var item in items)
            {
                if (item is NetworkUser user && user != null)
                    yield return user;
            }
        }

        private static string Label()
        {
            switch (Lang())
            {
                case "En":
                    return "Unseen";
                case "Es":
                    return "Invisible";
                default:
                    return "Невидимость";
            }
        }

        private static string Help()
        {
            switch (Lang())
            {
                case "En":
                    return "Enemies will not target you.";
                case "Es":
                    return "Los enemigos no te eligen.";
                default:
                    return "Враги не выбирают тебя целью.";
            }
        }

        private static string Lang()
        {
            var loc = Type.GetType("RoRCheatPanel.Loc, RoRCheatPanel");
            var current = loc != null
                ? loc.GetProperty("Current", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static)?.GetValue(null)
                  ?? loc.GetField("Current", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static)?.GetValue(null)
                : null;
            return current != null ? current.ToString() : "Ru";
        }
    }
}
