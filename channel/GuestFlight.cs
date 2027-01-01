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
            public JetpackController Owned; public CharacterMotor LocalMotor; public bool Remote; public int Speed=24;
        }

        private static readonly Dictionary<NetworkUser,Flight> Active = new Dictionary<NetworkUser,Flight>();
        private static readonly Dictionary<NetworkUser,int> Speeds=new Dictionary<NetworkUser,int>();
        private static readonly List<NetworkUser> Stale = new List<NetworkUser>();
        private static Run _run; private static bool _remoteOn;private static Run _remoteRun; private static readonly Flight ClientFlight=new Flight();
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
                    if (Active.ContainsKey(user)&&!StageEffects.IsTemporary(user,"Fly")) enabled++;
                }
            if (users.Count == 0) return;
            bool on = enabled == users.Count;
            var text = Label();
            var hint = Hint();
            var prev = GUI.backgroundColor;
            if (on) GUI.backgroundColor = ThemeButtons.Active();
            GUILayout.BeginHorizontal();
            if (GUILayout.Button(new GUIContent(text + " (" + enabled + "/" + users.Count + ")",hint), GUILayout.Width(230f),GUILayout.Height(28f)))
                foreach(var user in users)
                    if (on) {StageEffects.Mark(user,"Fly",false);Disable(user);}
                    else {StageEffects.Mark(user,"Fly",false);if (!Active.ContainsKey(user)) Active[user] = new Flight{Speed=GetSpeed(user)};}
            GUI.backgroundColor = prev;
            GUILayout.Label(Tr("Space / Ctrl", "Space up / Ctrl down (host)", "Espacio arriba / Ctrl abajo (host)"));
            GUILayout.EndHorizontal();
            users.RemoveAll(u=>!ManagedFlight(u)); DrawSpeed(users);
        }

        private static int GetSpeed(NetworkUser user)=>user!=null&&Speeds.TryGetValue(user,out var n)?n:24;
        private static void SetSpeed(NetworkUser user,int speed)
        {
            if(user==null)return;speed=Mathf.Clamp(speed,5,192);Speeds[user]=speed;
            if(Active.TryGetValue(user,out var flight)){flight.Speed=speed;if(flight.Remote)DelegatedAccess.SendFlight(user,true,speed);}
        }
        private static bool ManagedFlight(NetworkUser user)
        {
            if(user==null)return false;var body=user.GetCurrentBody();return body!=null&&Util.HasEffectiveAuthority(body.gameObject)||DelegatedAccess.IsPanelGuest(user);
        }
        private static void DrawSpeed(IList<NetworkUser> users)
        {
            if(users==null||users.Count==0)return;
            int speed=GetSpeed(users[0]);GUILayout.BeginHorizontal();
            GUILayout.Label(Tr("\u0421\u043a\u043e\u0440\u043e\u0441\u0442\u044c \u043f\u043e\u043b\u0451\u0442\u0430","Fly speed","Velocidad de vuelo")+": "+speed,GUILayout.Width(165f));
            int next=Mathf.RoundToInt(GUILayout.HorizontalSlider(speed,5f,192f));
            if(next!=speed)foreach(var user in users)SetSpeed(user,next);
            if(GUILayout.Button("24",GUILayout.Width(42f),GUILayout.Height(24f)))foreach(var user in users)SetSpeed(user,24);
            GUILayout.EndHorizontal();
        }
        private static bool InlineMultipliers(NetworkUser user)
        {
            var local=LocalUserManager.GetFirstLocalUser()?.currentNetworkUser;
            return PanelResize.Width >= (user==local?1100:1320);
        }
        private static void DrawMultipliers(NetworkUser user)
        {
            if(user==null)return;var previous=GUI.enabled;GUI.enabled=previous&&ManagedFlight(user);
            foreach(int factor in new[]{1,2,4,8})
            {
                var old=GUI.backgroundColor;if(GetSpeed(user)==24*factor)GUI.backgroundColor=ThemeButtons.Active();
                var tip=Tr("\u0421\u043a\u043e\u0440\u043e\u0441\u0442\u044c \u043f\u043e\u043b\u0451\u0442\u0430","Flight speed","Velocidad de vuelo")+": "+(24*factor);
                if(!ManagedFlight(user))tip=Tr("\u041d\u0443\u0436\u0435\u043d \u0442\u043e\u0442 \u0436\u0435 \u043c\u043e\u0434","Requires same panel on guest","Requiere el mismo panel");
                if(GUILayout.Button(new GUIContent("x"+factor,tip),GUILayout.Width(40f),GUILayout.Height(28f)))SetSpeed(user,24*factor);
                GUI.backgroundColor=old;
            }
            GUI.enabled=previous;
        }
        internal static void DrawUserSpeed(NetworkUser user)
        {
            if(!NetworkServer.active||user==null||InlineMultipliers(user))return;
            GUILayout.BeginHorizontal();
            GUILayout.Label(Tr("\u0421\u043a\u043e\u0440\u043e\u0441\u0442\u044c \u043f\u043e\u043b\u0451\u0442\u0430","Fly speed","Velocidad de vuelo"),GUILayout.Width(132f));
            DrawMultipliers(user);GUILayout.FlexibleSpace();GUILayout.EndHorizontal();
        }
        private static string Label()=>Tr("\u041f\u043e\u043b\u0451\u0442","Fly","Volar");
        private static string Hint()=>Tr("\u0425\u043e\u0441\u0442: Space \u0432\u0432\u0435\u0440\u0445, Ctrl \u0432\u043d\u0438\u0437. \u0413\u043e\u0441\u0442\u044c: \u0448\u0442\u0430\u0442\u043d\u044b\u0439 \u0440\u0430\u043d\u0435\u0446.","Host or panel guest: Space up, Ctrl down, Shift fast. Vanilla guest: limited native jetpack.","Host: espacio arriba, Ctrl abajo; invitado: mochila nativa (limitada).");
                internal static void DrawPersistentUser(NetworkUser user)
        {
            if(user==null)return;EnsureRun();
            bool on=Active.ContainsKey(user),temp=on&&StageEffects.IsTemporary(user,"Fly");var prev=GUI.backgroundColor;
            if(on)GUI.backgroundColor=ThemeButtons.Active();
            if(GUILayout.Button(new GUIContent(Label()+(temp?" *":""),Hint()),GUILayout.Height(28f)))
            {
                StageEffects.Mark(user,"Fly",false);
                if(on&&!temp)Disable(user);
                else
                {
                    if(user==LocalUserManager.GetFirstLocalUser()?.currentNetworkUser&&RemoteNoclip.LocalNoclipOn())RemoteNoclip.SetLocal(false);
                    if(!on)Active[user]=new Flight{Speed=GetSpeed(user)};
                }
            }
            GUI.backgroundColor=prev;
        }
        internal static void DrawPersistentSpeed(NetworkUser user)
        {
            var previous=GUI.enabled;GUI.enabled=previous&&ManagedFlight(user);
            DrawSpeed(new List<NetworkUser>{user});GUI.enabled=previous;
            if(!ManagedFlight(user))GUILayout.Label(Tr("\u041f\u043e\u043b\u043d\u044b\u0439 Fly \u0442\u0440\u0435\u0431\u0443\u0435\u0442 \u043f\u0430\u043d\u0435\u043b\u044c \u0443 \u0433\u043e\u0441\u0442\u044f","Full Fly speed control requires panel on guest","El control de vuelo requiere panel en invitado"));
        }
        internal static void DrawUserToggle(NetworkUser user)
        {
            if(user==null || !NetworkServer.active || Run.instance==null)return;
            EnsureRun();
            bool on=Active.ContainsKey(user);
            var prev=GUI.backgroundColor;if(on)GUI.backgroundColor=ThemeButtons.Active();
            if(GUILayout.Button(new GUIContent(Label(),Hint()),GUILayout.Width(86f),GUILayout.Height(28f)))
            {
                if(on){Disable(user);StageEffects.Mark(user,"Fly",false);}else {if(user==LocalUserManager.GetFirstLocalUser()?.currentNetworkUser&&RemoteNoclip.LocalNoclipOn())RemoteNoclip.SetLocal(false);Active[user]=new Flight{Speed=GetSpeed(user)};StageEffects.Mark(user,"Fly",true);}
            }
            GUI.backgroundColor=prev;
            if(InlineMultipliers(user))DrawMultipliers(user);
        }
        private static void LocalFlight(Flight flight,CharacterBody body)
        {
            if(RemoteNoclip.LocalNoclipOn()){ReleaseLocal(flight);return;}
            var m=body.characterMotor;
            if(m==null)return;
            if(flight.LocalMotor!=m)
            {
                ReleaseLocal(flight);
                var fp=m.flightParameters;fp.channeledFlightGranterCount++;m.flightParameters=fp;
                var gp=m.gravityParameters;gp.channeledAntiGravityGranterCount++;m.gravityParameters=gp;
                flight.LocalMotor=m;
            }
            if(!ChannelPlugin.WindowOpened() && Cursor.lockState==CursorLockMode.Locked)
            {
                var velocity=m.velocity;
                int direction=(Input.GetKey(KeyCode.Space)?1:0)-(Input.GetKey(KeyCode.LeftControl)||Input.GetKey(KeyCode.RightControl)?1:0);
                if(direction>0 && m.Motor!=null) m.Motor.ForceUnground();
                var move=body.inputBank!=null?body.inputBank.moveVector:Vector3.zero;move.y=0f;var speed=(Input.GetKey(KeyCode.LeftShift)||Input.GetKey(KeyCode.RightShift))?Mathf.Min(210f,flight.Speed*1.65f):flight.Speed;var planar=Vector3.ClampMagnitude(move,1)*speed;velocity.x=planar.x;velocity.z=planar.z;velocity.y=direction*speed;m.velocity=velocity;
            }
            else
            {
                m.velocity=Vector3.zero;
            }
        }
        private static void ReleaseLocal(Flight flight)
        {
            var m=flight.LocalMotor;
            if(m!=null)
            {
                var fp=m.flightParameters;if(fp.channeledFlightGranterCount>0)fp.channeledFlightGranterCount--;m.flightParameters=fp;
                var gp=m.gravityParameters;if(gp.channeledAntiGravityGranterCount>0)gp.channeledAntiGravityGranterCount--;m.gravityParameters=gp;
            }
            flight.LocalMotor=null;
        }
        private static bool EnsureRun()
        {
            if (_run != Run.instance)
            {
                foreach (var pair in Active){if(pair.Value.Remote)DelegatedAccess.SendFlight(pair.Key,false);RemoveOwned(pair.Value);}
                Active.Clear();
                _run = Run.instance;
            }
            return _run != null && NetworkServer.active;
        }

        private static void RemoveOwned(Flight flight)
        {
            ReleaseLocal(flight);
            if (flight.Owned != null && NetworkServer.active)
                NetworkServer.Destroy(flight.Owned.gameObject);
            flight.Owned = null;
            flight.Body = null;
        }

        internal static void Expire(NetworkUser user)=>Disable(user); private static void Disable(NetworkUser user)
        {
            if (Active.TryGetValue(user,out var flight)){if(flight.Remote)DelegatedAccess.SendFlight(user,false);RemoveOwned(flight);}
            Active.Remove(user);
        }

        internal static void Tick()
        {
            if (!EnsureRun() || Active.Count == 0) return;
            bool maintainGuest=Time.unscaledTime>=_nextTick; if(maintainGuest)_nextTick=Time.unscaledTime+2f;
            Stale.Clear();
            foreach (var pair in Active)
            {
                var user = pair.Key;
                if (user == null) {Stale.Add(user);continue;}
                var body = user.GetCurrentBody();
                var flight = pair.Value;
                if (flight.Body != body) RemoveOwned(flight);
                if (body == null || body.healthComponent == null || !body.healthComponent.alive) continue;
                if (Util.HasEffectiveAuthority(body.gameObject)) { if(flight.Owned!=null)RemoveOwned(flight); flight.Body=body; LocalFlight(flight,body);continue; }
                if(DelegatedAccess.IsPanelGuest(user)){if(!flight.Remote){RemoveOwned(flight);flight.Body=body;flight.Remote=DelegatedAccess.SendFlight(user,true,flight.Speed);}if(flight.Remote)continue;}
                flight.Remote=false; if(!maintainGuest)continue;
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

        internal static void ReceiveRemote(bool on,int speed=24)
        {
            _remoteOn=on;_remoteRun=Run.instance;ClientFlight.Speed=Mathf.Clamp(speed,5,192);
            if(!on)ReleaseLocal(ClientFlight);
        }
        internal static void TickClient()
        {
            if(NetworkServer.active||!_remoteOn||Run.instance==null||!ReferenceEquals(Run.instance,_remoteRun))
            {if(_remoteOn||ClientFlight.LocalMotor!=null)ReceiveRemote(false);return;}
            var body=LocalUserManager.GetFirstLocalUser()?.cachedBody;
            if(body==null||body.healthComponent==null||!body.healthComponent.alive){ReleaseLocal(ClientFlight);return;}
            if(Util.HasEffectiveAuthority(body.gameObject))LocalFlight(ClientFlight,body);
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