using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using RoR2;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.SceneManagement;

namespace RoRCheatPanel.Channel
{
    internal static class CharacterPersistence
    {
        private sealed class Choice
        {
            public BodyIndex Original;
            public BodyIndex Desired;
            public bool Pinned;
            public int Stage;
            public int Scene;
        }

        private static Run _run;
        private static readonly Dictionary<NetworkUser,Choice> Choices = new Dictionary<NetworkUser,Choice>();
        private static readonly List<NetworkUser> Targets = new List<NetworkUser>();
        private static MethodInfo _targets;
        private static MethodInfo _setPrefab;

        internal static void Install(Harmony harmony)
        {
            var util = Type.GetType("RoRCheatPanel.GameUtil, RoRCheatPanel");
            _targets = util?.GetMethod("Targets", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static);
            _setPrefab = AccessTools.Method(typeof(CharacterMaster), "SetBodyPrefabSilently", new[] {typeof(GameObject)});
            var tab = Type.GetType("RoRCheatPanel.UI.Tabs.CharactersTab, RoRCheatPanel");
            var draw = tab?.GetMethod("Draw", BindingFlags.Public | BindingFlags.Static);
            if (draw != null)
                harmony.Patch(draw, transpiler: new HarmonyMethod(typeof(CharacterPersistence), nameof(AddControls)));
            foreach (var method in typeof(CharacterMaster).GetMethods(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic))
            {
                var args = method.GetParameters();
                if (method.Name == "SpawnBody" && args.Length == 1 && args[0].ParameterType.Name == "SpawnBodyArgs")
                {
                    harmony.Patch(method, prefix: new HarmonyMethod(typeof(CharacterPersistence), nameof(BeforeSpawn)));
                    break;
                }
            }
        }

        private static IEnumerable<CodeInstruction> AddControls(IEnumerable<CodeInstruction> code)
        {
            var draw = AccessTools.Method(typeof(CharacterPersistence), nameof(DrawControls));
            foreach(var ins in code)
            {
                yield return ins;
                if (ins.operand is MethodInfo m && m.Name == "DrawPlayerPicker" && m.DeclaringType?.FullName == "RoRCheatPanel.UI.UiHelpers")
                    yield return new CodeInstruction(OpCodes.Call, draw);
            }
        }

        private static bool Ready()
        {
            if (_run != Run.instance)
            {
                Choices.Clear();
                _run = Run.instance;
            }
            return _run != null && NetworkServer.active;
        }

        private static void ReadTargets()
        {
            Targets.Clear();
            if (_targets?.Invoke(null, null) is IEnumerable<NetworkUser> users)
                foreach (var user in users)
                    if (user != null && user.master != null) Targets.Add(user);
        }

        private static int Scene => SceneManager.GetActiveScene().handle;
        private static int Stage => _run.stageClearCount;
        private static bool NewStage(Choice choice) => choice.Scene != Scene || choice.Stage != Stage;
        private static void Stamp(Choice choice) { choice.Stage = Stage; choice.Scene = Scene; }

        private static void DrawControls()
        {
            if (!Ready()) return;
            ReadTargets();
            if (Targets.Count == 0) return;
            int pinned = 0;
            foreach (var user in Targets)
                if (Choices.TryGetValue(user, out var c) && c.Pinned) pinned++;
            GUILayout.BeginHorizontal();
            bool all = pinned == Targets.Count;
            var label = Tr("\u0417\u0430\u043a\u0440\u0435\u043f\u0438\u0442\u044c \u043f\u0435\u0440\u0441\u043e\u043d\u0430\u0436\u0430", "Keep character across stages", "Mantener personaje entre mapas");
            var tip = Tr("\u0412\u043a\u043b\u044e\u0447\u0438: \u043d\u043e\u0432\u043e\u0435 \u0442\u0435\u043b\u043e \u0441\u043e\u0445\u0440\u0430\u043d\u0438\u0442\u0441\u044f. \u0412\u044b\u043a\u043b\u044e\u0447\u0438: \u043d\u0430 \u0441\u043b\u0435\u0434\u0443\u044e\u0449\u0435\u0439 \u043a\u0430\u0440\u0442\u0435 \u0432\u0435\u0440\u043d\u0451\u0442\u0441\u044f \u0438\u0441\u0445\u043e\u0434\u043d\u044b\u0439.",
                "On: keep the selected body; off: restore the original body next stage.",
                "Activado: conserva el cuerpo elegido; desactivado: restaura el original en el siguiente mapa.");
            bool next = GUILayout.Toggle(all, new GUIContent(label + " (" + pinned + "/" + Targets.Count + ")", tip), GUILayout.Height(28f));
            if (next != all)
                foreach(var user in Targets)
                    SetPin(user, next);
            GUILayout.FlexibleSpace();
            GUILayout.EndHorizontal();
        }

        private static void SetPin(NetworkUser user, bool on)
        {
            if (!Choices.TryGetValue(user, out var c))
            {
                if (!on) return;
                var original = user.bodyIndexPreference;
                if (original == BodyIndex.None || BodyCatalog.GetBodyPrefab(original) == null) return;
                c = new Choice { Original = original, Desired = original };
                Choices[user] = c;
            }
            if (on)
            {
                var body = user.GetCurrentBody();
                if (body != null && body.bodyIndex != BodyIndex.None) c.Desired = body.bodyIndex;
                else if (user.master.bodyPrefab != null) c.Desired = BodyCatalog.FindBodyIndex(user.master.bodyPrefab);
                if (c.Desired == BodyIndex.None) c.Desired = c.Original;
            }
            c.Pinned = on;
            Stamp(c);
        }

        internal static void RecordChoice(GameObject prefab)
        {
            if (!Ready() || prefab == null) return;
            var index = BodyCatalog.FindBodyIndex(prefab);
            if (index == BodyIndex.None) return;
            ReadTargets();
            foreach (var user in Targets)
                if (Choices.TryGetValue(user, out var c) && c.Pinned)
                {
                    c.Desired = index;
                    Stamp(c);
                }
        }

        private static void BeforeSpawn(CharacterMaster __instance)
        {
            if (!Ready() || __instance == null || Choices.Count == 0) return;
            NetworkUser chosen = null;
            Choice choice = null;
            foreach(var pair in Choices)
                if (pair.Key != null && pair.Key.master == __instance && NewStage(pair.Value))
                {
                    chosen = pair.Key; choice = pair.Value; break;
                }
            if (chosen == null || choice == null) return;
            var index = choice.Pinned ? choice.Desired : choice.Original;
            var prefab = BodyCatalog.GetBodyPrefab(index);
            if (prefab == null) return;
            // The native respawn restores originalBodyPrefab before invoking SpawnBody.
            // Set a valid prefab just before ResolveBodyPrefab applies its normal handling.
            __instance.bodyPrefab = prefab;
            Stamp(choice);
            if (!choice.Pinned) Choices.Remove(chosen);
        }

        private static string Tr(string ru,string en,string es)
        {
            var loc = Type.GetType("RoRCheatPanel.Loc, RoRCheatPanel");
            var flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static;
            var lang = loc?.GetProperty("Current",flags)?.GetValue(null) ?? loc?.GetField("Current",flags)?.GetValue(null);
            switch (lang?.ToString()) {case "En": return en;case "Es": return es;default: return ru;}
        }
    }
}