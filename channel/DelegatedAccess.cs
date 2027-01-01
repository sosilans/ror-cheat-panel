using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using RoR2;
using RoR2.Skills;
using UnityEngine;
using UnityEngine.Networking;
namespace RoRCheatPanel.Channel
{
    // Commands are fixed and validated server-side. No client-supplied method or target names.
    internal static class DelegatedAccess
    {
        private const short RequestId=28071,ResponseId=28072;
        private const int Magic=0x534C1201;
        private const int Loot=1, Character=2, Tools=4, Spawn=8, World=16, Chaos=32, All=63;
        private const BindingFlags Flags=BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Static;
        private static readonly Type Game=Type.GetType("RoRCheatPanel.GameUtil, RoRCheatPanel");
        private static readonly Type Loc=Type.GetType("RoRCheatPanel.Loc, RoRCheatPanel");
        private static readonly Type Admin=Type.GetType("RoRCheatPanel.PlayerAdmin, RoRCheatPanel");
        private static readonly string[] Labels={"Loot (self)","Character (self)","Tools (self)","Spawn","World","Chaos"};
        private sealed class Entry {public NetworkUser User;public NetworkConnection Connection;public int Mask;public float Next;public int WindowCount;public float WindowStart;}
        public sealed class Packet : MessageBase
        {
            public int magic=Magic,op,a,b; public string key="";
            public override void Serialize(NetworkWriter w){w.Write(magic);w.Write(op);w.Write(a);w.Write(b);w.Write(key??"");}
            public override void Deserialize(NetworkReader r){magic=r.ReadInt32();op=r.ReadInt32();a=r.ReadInt32();b=r.ReadInt32();key=r.ReadString();}
        }
        private static readonly Dictionary<NetworkConnection,Entry> Guests=new Dictionary<NetworkConnection,Entry>();
        private static readonly List<NetworkConnection> Stale=new List<NetworkConnection>();
        private static bool _serverRegistered,_requested,_connected;private static NetworkClient _client;private static NetworkConnection _clientConn;
        private static int _grant;private static float _helloAt;private static string _state="";
        private static readonly Dictionary<string,int> Ops=new Dictionary<string,int>{
            {"GiveItem",10},{"SetEquipment",11},{"ClearInventory",12},{"RechargeEquipment",13},
            {"TransformBodyPrefab",20},{"TransformSurvivor",21},{"SetSkill",22},{"ResetSkills",23},{"ResetSkillCooldowns",24},
            {"HealFull",30},{"GiveMoney",31},{"GiveLunar",32},{"SpawnGummyClone",40},{"SpawnDroneBackup",41},
            {"SetArtifact",50},{"SetDifficulty",51},{"SetNextStage",52},{"ActivateTeleporter",53},{"ChargeTeleporter",54},
            {"GiveRandomItem",60},{"GiveRandomEquipment",61},{"RandomSurvivor",62},{"ToggleRandomArtifact",63}
        };
        internal static void Install(Harmony h)
        {
            if(Game==null)return;
            foreach(var kv in Ops)
            {
                var m=Game.GetMethod(kv.Key,Flags);
                if(m!=null)h.Patch(m,prefix:new HarmonyMethod(typeof(DelegatedAccess),nameof(Route)));
            }
        }
        private static IEnumerable<NetworkUser> Users()
        {
            if(Game?.GetMethod("AllUsers",Flags)?.Invoke(null,null) is IEnumerable<NetworkUser> users)
                foreach(var u in users)if(u!=null)yield return u;
        }
        private static NetworkUser Resolve(NetworkConnection conn)
        {
            if(conn==null)return null;
            // Split-screen users on the same connection are ambiguous: deny rather than guess.
            NetworkUser found=null;
            foreach(var u in Users())
                if(u.connectionToClient==conn){if(found!=null)return null;found=u;}
            return found;
        }
        private static int Scope(int op)=>op>=10&&op<=13?Loot:op>=20&&op<=24?Character:op>=30&&op<=32?Tools:op>=40&&op<=44?Spawn:op>=50&&op<=54?World:op>=60&&op<=63?Chaos:0;
        internal static void Tick()
        {
            if(NetworkServer.active)
            {
                if(!_serverRegistered){NetworkServer.RegisterHandler(RequestId,ReceiveRequest);_serverRegistered=true;}
                Stale.Clear();foreach(var pair in Guests)if(pair.Value.User==null||Resolve(pair.Key)!=pair.Value.User)Stale.Add(pair.Key);
                foreach(var k in Stale)Guests.Remove(k);
                _client=null;_clientConn=null;_grant=0;_requested=false;_connected=false;return;
            }
            if(_serverRegistered){Guests.Clear();_serverRegistered=false;}
            var client=NetworkManager.singleton!=null?NetworkManager.singleton.client:null;
            var conn=client!=null&&client.isConnected?client.connection:null;
            if(client!=_client || conn!=_clientConn)
            {
                GuestFlight.ReceiveRemote(false);_client=client;_clientConn=conn;_requested=false;_connected=false;_grant=0;_state="";
                if(client!=null)client.RegisterHandler(ResponseId,ReceiveResponse);
            }
            if(_requested&&conn!=null&&!_connected&&Time.unscaledTime>_helloAt){_requested=false;_state=Tr("\u0425\u043e\u0441\u0442 \u043d\u0435 \u043e\u0442\u0432\u0435\u0442\u0438\u043b","Host did not respond","El host no respondio");}
        }
        private static void Reply(Entry e,int status)
        {
            if(e.Connection!=null)e.Connection.Send(ResponseId,new Packet{op=status,a=e.Mask&All});
        }
        private static void ReceiveRequest(NetworkMessage msg)
        {
            if(!NetworkServer.active)return;
            try
            {
                var p=msg.ReadMessage<Packet>();if(p==null||p.magic!=Magic||p.key==null||p.key.Length>160)return;
                var user=Resolve(msg.conn);if(user==null)return;
                if(p.op==0)
                {
                    if(!Guests.TryGetValue(msg.conn,out var existing)||existing.User!=user){existing=new Entry{User=user,Connection=msg.conn};Guests[msg.conn]=existing;}
                    if(Time.unscaledTime<existing.Next)return;existing.Next=Time.unscaledTime+.12f;Reply(existing,1);return;
                }
                if(!Guests.TryGetValue(msg.conn,out var e)||e.User!=user)return;
                int scope=Scope(p.op);
                if(scope==0||(e.Mask&scope)==0||Run.instance==null||Time.unscaledTime<e.Next)return;
                e.Next=Time.unscaledTime+.12f;
                if(Time.unscaledTime-e.WindowStart>=10f){e.WindowStart=Time.unscaledTime;e.WindowCount=0;}
                if(++e.WindowCount>28)return;
                var old=PlayerEffects.ScopedTargets;PlayerEffects.ScopedTargets=new List<NetworkUser>{user};
                try{if(Execute(user,p))Reply(e,2);}
                finally{PlayerEffects.ScopedTargets=old;}
            }
            catch(Exception){/* invalid or stale message; never execute an unchecked command */}
        }
        internal static bool IsPanelGuest(NetworkUser user)
        {
            return NetworkServer.active&&user!=null&&user.connectionToClient!=null&&Guests.TryGetValue(user.connectionToClient,out var e)&&e.User==user&&Resolve(e.Connection)==user;
        }
        internal static bool SendFlight(NetworkUser user,bool on,int speed=24)
        {
            if(!IsPanelGuest(user))return false;
            var entry=Guests[user.connectionToClient];
            return entry.Connection.Send(ResponseId,new Packet{op=3,a=entry.Mask&All,b=on?Mathf.Clamp(speed,5,192):0});
        }
        private static void ReceiveResponse(NetworkMessage msg)
        {
            if(NetworkServer.active||msg.conn!=_clientConn)return;
            try {var p=msg.ReadMessage<Packet>();if(p.magic!=Magic||p.op<1||p.op>3)return;_connected=true;_grant=p.a&All;if(p.op==3){GuestFlight.ReceiveRemote(p.b>=5&&p.b<=192,p.b);return;}if(p.op==2)_state=Tr("\u041a\u043e\u043c\u0430\u043d\u0434\u0430 \u043f\u0440\u0438\u043d\u044f\u0442\u0430","Command accepted","Comando aceptado");}
            catch{}
        }
        private static bool Invoke(string method,params object[] args)
        {
            var m=Game.GetMethod(method,Flags);if(m==null)return false;m.Invoke(null,args);return true;
        }
        private static bool Execute(NetworkUser user,Packet p)
        {
            switch(p.op)
            {
                case 10: if(p.a<0||p.a>=ItemCatalog.itemCount)return false;var item=ItemCatalog.GetItemDef((ItemIndex)p.a);return item!=null&&item.name==p.key&&p.b!=0&&p.b>=-100&&p.b<=100&&Invoke("GiveItem",item,p.b);
                case 11: if(p.a<0||p.a>=EquipmentCatalog.equipmentCount)return false;var equip=EquipmentCatalog.GetEquipmentDef((EquipmentIndex)p.a);return equip!=null&&equip.name==p.key&&Invoke("SetEquipment",equip);
                case 12:return Invoke("ClearInventory");
                case 13:return Invoke("RechargeEquipment");
                case 20:if(p.a<0||p.a>=BodyCatalog.bodyCount)return false;var prefab=BodyCatalog.GetBodyPrefab((BodyIndex)p.a);return prefab!=null&&prefab.name==p.key&&Invoke("TransformBodyPrefab",prefab,null);
                case 21:var survivor=SurvivorCatalog.GetSurvivorDef((SurvivorIndex)p.a);return survivor!=null&&survivor.cachedName==p.key&&Invoke("TransformSurvivor",survivor);
                case 22:var skill=SkillCatalog.GetSkillDef(p.a);return skill!=null&&skill.name==p.key&&p.b>=0&&p.b<=3&&Invoke("SetSkill",skill,(SkillSlot)p.b);
                case 23:return Invoke("ResetSkills");case 24:return Invoke("ResetSkillCooldowns");
                case 30:return Invoke("HealFull");
                case 31:if(p.a<1||p.a>100000||user.master==null)return false;user.master.GiveMoney((uint)p.a);return true;
                case 32:if(p.a<1||p.a>1000)return false;user.AwardLunarCoins((uint)p.a);return true;
                case 40:return Invoke("SpawnGummyClone");case 41:return Invoke("SpawnDroneBackup"); case 42:case 43:case 44:return MonsterSpawn.DelegatedSpawn(user,p.op,p.a,p.b,p.key);
                case 50:if(p.a<0||p.a>=ArtifactCatalog.artifactCount)return false;var artifact=ArtifactCatalog.GetArtifactDef((ArtifactIndex)p.a);return artifact!=null&&artifact.cachedName==p.key&&(p.b==0||p.b==1)&&Invoke("SetArtifact",artifact,p.b==1);
                case 51:return p.a>=0&&p.a<11&&DifficultyCatalog.GetDifficultyDef((DifficultyIndex)p.a)!=null&&Invoke("SetDifficulty",(DifficultyIndex)p.a);
                case 52:var scene=SceneCatalog.GetSceneDef((SceneIndex)p.a);return scene!=null&&scene.cachedName==p.key&&Invoke("SetNextStage",scene);
                case 53:return Invoke("ActivateTeleporter");case 54:return Invoke("ChargeTeleporter");
                case 60:return p.a>=1&&p.a<=100&&Invoke("GiveRandomItem",p.a);case 61:return Invoke("GiveRandomEquipment");case 62:return Invoke("RandomSurvivor");case 63:return Invoke("ToggleRandomArtifact");
                default:return false;
            }
        }
        internal static bool CanSpawn(NetworkUser user)
        {
            if(!NetworkServer.active||user==null)return false;
            return user.connectionToClient!=null&&Guests.TryGetValue(user.connectionToClient,out var e)&&e.User==user&&(e.Mask&Spawn)!=0&&Resolve(e.Connection)==user;
        }
        internal static void RequestSpawn(int op,int count,int options,string key)
        {
            if(!_connected||_clientConn==null||(_grant&Spawn)==0)return;
            if(op<42||op>44||string.IsNullOrEmpty(key)||key.Length>160)return;
            _clientConn.Send(RequestId,new Packet{op=op,a=count,b=options,key=key});
        }
        private static bool Route(MethodBase __originalMethod,object[] __args)
        {
            if(NetworkServer.active)return true;
            if(!Ops.TryGetValue(__originalMethod.Name,out var op))return true;
            if(!_connected||_clientConn==null||(_grant&Scope(op))==0)
            {
                _state=Tr("\u041d\u0435\u0442 \u0440\u0430\u0437\u0440\u0435\u0448\u0435\u043d\u0438\u044f","Permission not granted","Permiso no concedido");
                return false;
            }
            var p=new Packet{op=op};
            try
            {
                switch(op)
                {
                    case 10:var i=(ItemDef)__args[0];p.a=(int)i.itemIndex;p.b=(int)__args[1];p.key=i.name;break;
                    case 11:var e=(EquipmentDef)__args[0];p.a=(int)e.equipmentIndex;p.key=e.name;break;
                    case 20:var body=(GameObject)__args[0];p.a=(int)BodyCatalog.FindBodyIndex(body);p.key=body.name;break;
                    case 21:var s=(SurvivorDef)__args[0];p.a=(int)s.survivorIndex;p.key=s.cachedName;break;
                    case 22:var skill=(SkillDef)__args[0];p.a=(int)skill.skillIndex;p.b=(int)(SkillSlot)__args[1];p.key=skill.name;break;
                    case 50:if(p.a<0||p.a>=ArtifactCatalog.artifactCount)return false;var artifact=(ArtifactDef)__args[0];p.a=(int)artifact.artifactIndex;p.b=(bool)__args[1]?1:0;p.key=artifact.cachedName;break;
                    case 52:var scene=(SceneDef)__args[0];p.a=(int)scene.sceneDefIndex;p.key=scene.cachedName;break;
                    case 31:case 32:case 51:case 60:p.a=Convert.ToInt32(__args[0]);break;
                }
                _clientConn.Send(RequestId,p);_state=Tr("\u0417\u0430\u043f\u0440\u043e\u0441 \u0445\u043e\u0441\u0442\u0443","Requested host","Solicitud al host");
            }
            catch{_state="Invalid request";}
            // Never pretend the guest is the host; only the host processes approved commands.
            return false;
        }
        private static string Tr(string ru,string en,string es)
        {
            var v=Loc?.GetProperty("Current",Flags)?.GetValue(null)??Loc?.GetField("Current",Flags)?.GetValue(null);
            return v?.ToString()=="En"?en:v?.ToString()=="Es"?es:ru;
        }
        private static string LabelAt(int i)
        {
            string[] ru={"\u041b\u0443\u0442 (\u0441\u0435\u0431\u0435)","\u041f\u0435\u0440\u0441\u043e\u043d\u0430\u0436","\u0418\u043d\u0441\u0442\u0440\u0443\u043c\u0435\u043d\u0442\u044b","\u0421\u043f\u0430\u0432\u043d","\u041c\u0438\u0440","\u0425\u0430\u043e\u0441"};
            string[] es={"Botin propio","Personaje","Herramientas","Generar","Mundo","Caos"};
            return Tr(ru[i],Labels[i],es[i]);
        }
        private static int DrawFlags(int mask,bool editable)
        {
            bool prior=GUI.enabled;GUI.enabled=prior&&editable;
            int per=PanelResize.ContentWidth<850?3:6;
            GUILayout.BeginHorizontal();
            for(int i=0;i<6;i++)
            {
                if(i>0&&i%per==0){GUILayout.EndHorizontal();GUILayout.BeginHorizontal();}
                int bit=1<<i;bool on=(mask&bit)!=0;
                if(GUILayout.Toggle(on,LabelAt(i),GUILayout.Height(24f))!=on)mask^=bit;
            }
            GUILayout.EndHorizontal();GUI.enabled=prior;return mask;
        }
        internal static void Draw()
        {
            GUILayout.BeginVertical(GUI.skin.box);
            if(!PanelSections.Header("admin-permissions",Tr("\u0410\u0434\u043c\u0438\u043d\u0441\u043a\u0438\u0435 \u043f\u0440\u0430\u0432\u0430","Admin permissions","Permisos de administrador"),true)){GUILayout.EndVertical();return;}
            if(NetworkServer.active)
            {
                var me=LocalUserManager.GetFirstLocalUser()?.currentNetworkUser;
                GUILayout.BeginVertical(GUI.skin.box);
                GUILayout.Label("> [HOST] "+(me!=null?me.userName:"Host")+"  |  "+Tr("\u041f\u043e\u043b\u043d\u044b\u0439 \u0434\u043e\u0441\u0442\u0443\u043f","FULL ACCESS","ACCESO TOTAL"));
                GUILayout.BeginHorizontal();for(int i=0;i<6;i++){if(i==3&&PanelResize.ContentWidth<850){GUILayout.EndHorizontal();GUILayout.BeginHorizontal();}GUILayout.Label("\u2713 "+LabelAt(i));}GUILayout.EndHorizontal();GUILayout.EndVertical();
                foreach(var user in Users())
                {
                    if(user==null||user==me)continue;
                    Entry e=null;if(user.connectionToClient!=null)Guests.TryGetValue(user.connectionToClient,out e);
                    bool verified=e!=null&&e.User==user;
                    GUILayout.BeginVertical(GUI.skin.box);
                    GUILayout.Label("> [GUEST] "+user.userName+"  |  "+(verified?Tr("\u041f\u0430\u043d\u0435\u043b\u044c \u043d\u0430 \u0441\u0432\u044f\u0437\u0438","PANEL CONNECTED","PANEL CONECTADO"):Tr("\u041d\u0435\u0442 \u0437\u0430\u043f\u0440\u043e\u0441\u0430 \u0434\u043e\u0441\u0442\u0443\u043f\u0430","AWAITING PANEL REQUEST","ESPERANDO SOLICITUD")));
                    int next=DrawFlags(verified?e.Mask:0,verified);
                    if(verified)
                    {
                        GUILayout.BeginHorizontal();
                        if(GUILayout.Button(Tr("\u0412\u0441\u0435","Allow supported","Permitir todo"),GUILayout.Height(28f)))next=All;
                        if(GUILayout.Button(Tr("\u0417\u0430\u043f\u0440\u0435\u0442\u0438\u0442\u044c \u0432\u0441\u0451","Revoke all","Revocar todo"),GUILayout.Height(28f)))next=0;
                        GUILayout.EndHorizontal();if(next!=e.Mask){e.Mask=next;Reply(e,1);}
                    }
                    else GUILayout.Label(Tr("\u0413\u043e\u0441\u0442\u044c \u0434\u043e\u043b\u0436\u0435\u043d \u0437\u0430\u043f\u0440\u043e\u0441\u0438\u0442\u044c \u0434\u043e\u0441\u0442\u0443\u043f \u0432 Panel.","Guest must request access in Panel.","El invitado solicita acceso en Panel."));
                    GUILayout.EndVertical();
                }
            }
            else
            {
                if(_connected)
                {
                    GUILayout.Label("> [GUEST] "+Tr("\u0414\u043e\u0441\u0442\u0443\u043f \u043e\u0442 \u0445\u043e\u0441\u0442\u0430","Host grants","Permisos del host"));
                    DrawFlags(_grant,false);
                }
                else if(GUILayout.Button(Tr("\u0417\u0430\u043f\u0440\u043e\u0441\u0438\u0442\u044c \u0434\u043e\u0441\u0442\u0443\u043f \u0443 \u0445\u043e\u0441\u0442\u0430","Request panel access from host","Solicitar acceso al host"),GUILayout.Height(28f))&&_clientConn!=null)
                {_requested=true;_helloAt=Time.unscaledTime+8;_clientConn.Send(RequestId,new Packet{op=0});}
                if(_state.Length>0)GUILayout.Label(_state);
            }
            GUILayout.Label(Tr("\u0411\u0435\u0442\u0430: \u043f\u0440\u0430\u0432\u0430 \u043d\u0430 \u0440\u0430\u0437\u0440\u0435\u0448\u0451\u043d\u043d\u044b\u0435 \u0434\u0435\u0439\u0441\u0442\u0432\u0438\u044f, \u043d\u0435 \u0432\u0441\u0435 \u043a\u043d\u043e\u043f\u043a\u0438.","Beta: supported commands only. Personal actions target the guest. NPC presets and moderation remain host-only.","Beta: solo comandos compatibles. Permisos personales solo para el invitado."));
            GUILayout.EndVertical();
        }
    }
}