using System;
using System.Collections.Generic;
using System.Reflection;
using RoR2;
using UnityEngine;
using UnityEngine.Networking;

namespace RoRCheatPanel.Channel
{
    internal static class GuestFlight
    {
        private sealed class Flight
        {
            public CharacterBody Body;
            public JetpackController Owned;
        }

        private static readonly Dictionary<NetworkUser,Flight> Active = new Dictionary<NetworkUser,Flight>();
        private static readonly List<NetworkUser> Stale = new List<NetworkUser>();
        private static Run _run;
        private static float _nextTick;
        private static GameObject _prefab;
        private static readonly MethodInfo TargetMethod = Type.GetType("RoRCheatPanel.GameUtil, RoRCheatPanel")?.GetMethod("Targets", BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Static);

        internal static void DrawToggle()
        {
            if (!NetworkServer.active || Run.instance == null) return;
            EnsureRun();
            var selected = TargetMethod?.Invoke(null,null) as IEnumerable<NetworkUser>;
            if (selected == null) return;
            var users = new List<NetworkUser>();
            int enabled = 0;
            foreach (var user in selected)
                if (user != null && user.master != null)
                {
                    users.Add(user);
                    if (Active.ContainsKey(user)) enabled++;
                }
            if (users.Count == 0) return;
            bool on = enabled == users.Count;
            var text = Tr("\u041f\u043e\u043b\u0451\u0442 \u0441 \u0440\u0430\u043d\u0446\u0435\u043c", "Jetpack flight", "Vuelo con mochila");
            var hint = Tr("\u0428\u0442\u0430\u0442\u043d\u044b\u0439 \u043f\u043e\u043b\u0451\u0442 \u0434\u043b\u044f \u0432\u044b\u0431\u0440\u0430\u043d\u043d\u044b\u0445 \u0438\u0433\u0440\u043e\u043a\u043e\u0432; \u0441\u0442\u043e\u043b\u043a\u043d\u043e\u0432\u0435\u043d\u0438\u044f \u043e\u0441\u0442\u0430\u044e\u0442\u0441\u044f. \u0412\u044b\u043a\u043b\u044e\u0447\u0435\u043d\u0438\u0435 \u0443\u0431\u0438\u0440\u0430\u0435\u0442 \u0440\u0430\u043d\u0435\u0446 \u043c\u043e\u0434\u0430.",
                "Native flight for selected players; normal collision remains. Turning off removes only the mod's jetpack.",
                "Vuelo nativo para los elegidos; conserva las colisiones. Al desactivar, se quita solo la mochila del mod.");
            var prev = GUI.backgroundColor;
            if (on) GUI.backgroundColor = new Color(0.42f,0.72f,0.48f);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button(new GUIContent(text + " (" + enabled + "/" + users.Count + ")",hint), GUILayout.Width(230f),GUILayout.Height(28f)))
                foreach(var user in users)
                    if (on) Disable(user);
                    else if (!Active.ContainsKey(user)) Active[user] = new Flight();
            GUI.backgroundColor = prev;
            GUILayout.Label(Tr("\u0411\u0435\u0437 \u043c\u043e\u0434\u0430 \u0443 \u0433\u043e\u0441\u0442\u044f; \u0431\u0435\u0437 \u0441\u043c\u0435\u043d\u044b \u0441\u043d\u0430\u0440\u044f\u0436\u0435\u043d\u0438\u044f.", "No guest mod; no equipment swap.", "Sin mod del invitado; no cambia el equipo."));
            GUILayout.EndHorizontal();
        }

        private static bool EnsureRun()
        {
            if (_run != Run.instance)
            {
                foreach (var flight in Active.Values) RemoveOwned(flight);
                Active.Clear();
                _run = Run.instance;
            }
            return _run != null && NetworkServer.active;
        }

        private static void RemoveOwned(Flight flight)
        {
            if (flight.Owned != null && NetworkServer.active)
                NetworkServer.Destroy(flight.Owned.gameObject);
            flight.Owned = null;
            flight.Body = null;
        }

        private static void Disable(NetworkUser user)
        {
            if (Active.TryGetValue(user,out var flight)) RemoveOwned(flight);
            Active.Remove(user);
        }

        internal static void Tick()
        {
            if (!EnsureRun() || Active.Count == 0 || Time.unscaledTime < _nextTick) return;
            _nextTick = Time.unscaledTime + 2f;
            Stale.Clear();
            foreach (var pair in Active)
            {
                var user = pair.Key;
                if (user == null) {Stale.Add(user);continue;}
                var body = user.GetCurrentBody();
                var flight = pair.Value;
                if (flight.Body != body) RemoveOwned(flight);
                if (body == null || body.healthComponent == null || !body.healthComponent.alive) continue;
                if (flight.Owned != null)
                {
                    flight.Owned.ResetTimer();
                    continue;
                }
                // Leave a naturally-equipped jetpack alone. Attach our own only after it finishes.
                if (JetpackController.FindJetpackController(body.gameObject) != null) continue;
                if (_prefab == null) _prefab = LoadJetpackPrefab();
                if (_prefab == null) continue;
                var go = UnityEngine.Object.Instantiate(_prefab);
                var attach = go.GetComponent<NetworkedBodyAttachment>();
                var controller = go.GetComponent<JetpackController>();
                if (attach == null || controller == null)
                {
                    UnityEngine.Object.Destroy(go);
                    continue;
                }
                flight.Body = body;
                flight.Owned = controller;
                attach.AttachToGameObjectAndSpawn(body.gameObject, null);
            }
            foreach (var user in Stale) Disable(user);
        }

        private static GameObject LoadJetpackPrefab()
        {
            var type = HarmonyLib.AccessTools.TypeByName("RoR2.LegacyResourcesAPI");
            if (type == null) return null;
            foreach (var method in type.GetMethods(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static))
            {
                var args = method.GetParameters();
                if (method.Name == "Load" && method.IsGenericMethodDefinition && args.Length == 1 && args[0].ParameterType == typeof(string))
                    return method.MakeGenericMethod(typeof(GameObject)).Invoke(null,new object[]{"Prefabs/NetworkedObjects/BodyAttachments/JetpackController"}) as GameObject;
            }
            return null;
        }

        private static string Tr(string ru,string en,string es)
        {
            var loc=Type.GetType("RoRCheatPanel.Loc, RoRCheatPanel");
            var flags=BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Static;
            var lang=loc?.GetProperty("Current",flags)?.GetValue(null)??loc?.GetField("Current",flags)?.GetValue(null);
            switch(lang?.ToString()){case "En":return en;case "Es":return es;default:return ru;}
        }
    }
}