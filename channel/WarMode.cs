using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using RoR2;
using RoR2.CharacterAI;
using UnityEngine;
using UnityEngine.Networking;
namespace RoRCheatPanel.Channel
{
    internal static class WarMode
    {
        internal sealed class Army
        {
            public TeamIndex Team; public bool Custom; public readonly HashSet<GameObject> Members=new HashSet<GameObject>();public int Loot=1,Count=3,Elite;
            public string Preset="";public readonly List<KeyValuePair<ItemIndex,int>> Items=new List<KeyValuePair<ItemIndex,int>>();
            public EquipmentIndex Equipment=EquipmentIndex.None;
            public Army Copy(){var a=new Army{Team=Team,Custom=Custom,Loot=Loot,Count=Count,Elite=Elite,Preset=Preset,Equipment=Equipment};a.Members.UnionWith(Members);a.Items.AddRange(Items);return a;}
        }
        private sealed class Fighter{public CharacterMaster Master;public int Side;public float Created;}
        private static readonly Army[] Draft={new Army{Team=TeamIndex.Player},new Army{Team=TeamIndex.Monster}};private static Army[] active;
        private static readonly List<Fighter> Fighters=new List<Fighter>();
        private static readonly List<ItemIndex> randomItems=new List<ItemIndex>();private static readonly List<string> names=new List<string>();
        private static readonly BindingFlags Flags=BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Static|BindingFlags.Instance;
        private static Run run;private static int side,allyLimit=12,enemyLimit=12,activeAllyLimit=12,activeEnemyLimit=12,turn;private static string allyText="12",enemyText="12";private static SpawnRateLimit Rate=>NoEnemySpawn.Rate;private static int activeTotalLimit=>NoEnemySpawn.TotalLimit;private static int activeRateLimit=>NoEnemySpawn.RateLimit;
        private static bool open;private static int teamMenu=-1;private static readonly TeamIndex[] Teams={TeamIndex.Player,TeamIndex.Monster,TeamIndex.Lunar,TeamIndex.Void,TeamIndex.Neutral};private static float nextPresets,lastAttempt,lastSuccess;private static int attempts,successes;
        internal static void Stop(){active=null;} internal static bool Running {get{CheckRun();return active!=null&&NetworkServer.active;}}
        private static void CheckRun()
        {
            if(!ReferenceEquals(run,Run.instance)||!NetworkServer.active){active=null;Fighters.Clear();Rate.Clear();run=Run.instance;turn=0;attempts=successes=0;lastAttempt=lastSuccess=0;}
        }
        private static string T(string ru,string en,string es)=>StageEffects.Tr(ru,en,es);
        private static object Field(object o,string key)=>o?.GetType().GetField(key,Flags)?.GetValue(o);
        private static void LoadPresets(bool force=false)
        {
            if(!force&&Time.unscaledTime<nextPresets)return;nextPresets=Time.unscaledTime+8;names.Clear();
            var store=Type.GetType("RoRCheatPanel.PresetStore, RoRCheatPanel");
            try
            {
                foreach(var army in Draft){army.Items.Clear();army.Equipment=EquipmentIndex.None;}
                if(store?.GetMethod("LoadAll",Flags)?.Invoke(null,null) is IEnumerable list)foreach(var p in list)
                {
                    var name=Field(p,"Name") as string;if(string.IsNullOrEmpty(name))continue;names.Add(name);
                    foreach(var a in Draft)if(a.Preset==name)
                    {
                        if(Field(p,"Items") is IEnumerable items)foreach(var row in items)
                        {
                            var def=store.GetMethod("ResolveItem",Flags)?.Invoke(null,new object[]{Field(row,"Id") as string}) as ItemDef;
                            if(def!=null&&Field(row,"Count") is int n&&n>0)a.Items.Add(new KeyValuePair<ItemIndex,int>(def.itemIndex,Mathf.Clamp(n,1,999)));
                        }
                        var id=Field(p,"EquipmentId") as string;if(!string.IsNullOrEmpty(id)&&store.GetMethod("ResolveEquipment",Flags)?.Invoke(null,new object[]{id}) is EquipmentDef e)a.Equipment=e.equipmentIndex;
                    }
                }
                names.Sort(StringComparer.OrdinalIgnoreCase);foreach(var a in Draft)if(!names.Contains(a.Preset))a.Preset="";
            }
            catch(Exception ex){Debug.LogWarning("War presets: "+ex.Message);}
        }
        private static int Alive(int which)
        {
            int n=0;for(int i=Fighters.Count-1;i>=0;i--)
            {
                var f=Fighters[i];if(f.Master==null){Fighters.RemoveAt(i);continue;}
                var body=f.Master.GetBody();if((body!=null&&body.healthComponent!=null&&!body.healthComponent.alive)||(body==null&&Time.unscaledTime-f.Created>5)){Fighters.RemoveAt(i);continue;}
                if(f.Side==which)n++;
            }
            return n;
        }
        internal static bool Choose(out int which,out GameObject master,out TeamIndex team)
        {
            which=-1;master=null;team=TeamIndex.Monster;if(!Running)return false;attempts++;lastAttempt=Time.unscaledTime;
            int a=Alive(0),b=Alive(1);if(!Rate.Allows(activeRateLimit)||a+b>=activeTotalLimit||(a>=activeAllyLimit&&b>=activeEnemyLimit))return false;
            which=a>=activeAllyLimit?1:b>=activeEnemyLimit?0:a==b?turn++%2:(a/(float)activeAllyLimit)<(b/(float)activeEnemyLimit)?0:1;
            var army=active[which];team=army.Team;
            if(army.Custom){var list=new List<GameObject>(army.Members);list.RemoveAll(m=>m==null);if(list.Count>0)master=list[UnityEngine.Random.Range(0,list.Count)];}
            else master=MonsterSpawn.RandomWarMaster();
            return master!=null;
        }
        internal static void OnSpawn(CharacterMaster master,int which)
        {
            if(master==null||active==null||which<0||which>1)return;
            Fighters.Add(new Fighter{Master=master,Side=which,Created=Time.unscaledTime});Rate.Record();successes++;lastSuccess=Time.unscaledTime;
            var a=active[which];var inv=master.inventory;if(inv==null)return;NoEnemySpawn.QueueElite(master,a.Elite);
            if(a.Loot==1)
            {
                if(randomItems.Count==0)for(int i=0;i<ItemCatalog.itemCount;i++){var d=ItemCatalog.GetItemDef((ItemIndex)i);if(d!=null&&!d.hidden&&(d.tier==ItemTier.Tier1||d.tier==ItemTier.Tier2||d.tier==ItemTier.Tier3))randomItems.Add(d.itemIndex);}
                for(int i=0;i<a.Count&&randomItems.Count>0;i++)inv.GiveItem(randomItems[UnityEngine.Random.Range(0,randomItems.Count)],1);
            }
            else if(a.Loot==2)
            {
                foreach(var item in a.Items)inv.GiveItem(item.Key,item.Value);
                if(a.Equipment!=EquipmentIndex.None){inv.SetEquipmentIndex(a.Equipment);foreach(var driver in master.GetComponents<AISkillDriver>())if(driver!=null)driver.shouldFireEquipment=true;}
            }
        }
        private static bool Opt(string label,bool on)
        {var old=GUI.backgroundColor;if(on)GUI.backgroundColor=ThemeButtons.Active();var clicked=GUILayout.Button(label,GUILayout.Height(28));GUI.backgroundColor=old;return clicked;}
        private static string TeamName(TeamIndex team)
        {
            switch(team)
            {
                case TeamIndex.Player:return T("\u0421\u043e\u044e\u0437\u043d\u0438\u043a\u0438","Allies","Aliados");
                case TeamIndex.Monster:return T("\u041c\u043e\u043d\u0441\u0442\u0440\u044b","Monsters","Monstruos");
                case TeamIndex.Lunar:return T("\u041b\u0443\u043d\u043d\u044b\u0435","Lunar","Lunares");
                case TeamIndex.Void:return "Void";
                case TeamIndex.Neutral:return T("\u041d\u0435\u0439\u0442\u0440\u0430\u043b\u044c\u043d\u044b\u0435","Neutral","Neutrales");
                default:return team.ToString();
            }
        }
        private static void DrawSide(int i)
        {
            var label=(i+1)+". "+TeamName(Draft[i].Team)+" ("+Alive(i)+") "+(teamMenu==i?"\u25b2":"\u25bc");
            if(Opt(label,side==i)){side=i;teamMenu=teamMenu==i?-1:i;}
        }
        private static void DrawTeamMenu()
        {
            if(teamMenu<0)return;
            var a=Draft[teamMenu];
            GUILayout.BeginVertical(GUI.skin.box);
            GUILayout.Label(T("\u0424\u0440\u0430\u043a\u0446\u0438\u044f \u0430\u0440\u043c\u0438\u0438 ","Army faction ","Facci\u00f3n del ej\u00e9rcito ")+(teamMenu+1));
            foreach(var team in Teams)
                if(Opt(TeamName(team),a.Team==team)){a.Team=team;teamMenu=-1;}
            GUILayout.EndVertical();
        }
        private static bool TryStart()
        {
            CheckRun();if(!NetworkServer.active||!Run.instance)return false;
            LoadPresets(true);
            if(Draft[0].Team==Draft[1].Team)return false;
            foreach(var a in Draft)if((a.Custom&&a.Members.Count==0)||(a.Loot==2&&a.Preset.Length==0))return false;
            NoEnemySpawn.AllowWar();active=new[]{Draft[0].Copy(),Draft[1].Copy()};activeAllyLimit=allyLimit;activeEnemyLimit=enemyLimit;NoEnemySpawn.CommitSharedLimits();return true;
        }
        internal static void QuickToggle()
        {
            if(Running){Stop();QuickHotkeys.Toast(T("War [ВЫКЛ]","War [OFF]","War [DESACTIVADA]"));}
            else if(TryStart())QuickHotkeys.Toast(T("War [ВКЛ]","War [ON]","War [ACTIVADA]"));
            else QuickHotkeys.Toast(T("Проверь настройки War","Check War settings","Revisa los ajustes de War"));
        }
        internal static void Draw()
        {
            CheckRun();
            GUILayout.BeginVertical(GUI.skin.box);
            if(!PanelSections.Header("war-mode","War"+(Running?T(" [ВКЛ]"," [ON]"," [ACTIVADA]"):T(" [ВЫКЛ]"," [OFF]"," [DESACTIVADA]")))){GUILayout.EndVertical();return;}
            var old=GUI.enabled;GUI.enabled=old&&NetworkServer.active&&Run.instance!=null;
            GUILayout.Label(T("\u0412\u043e\u0439\u043d\u0430 \u0434\u0432\u0443\u0445 \u0430\u0440\u043c\u0438\u0439. \u0421\u043f\u0430\u0443\u043d \u0447\u0435\u0440\u0435\u0437 \u0440\u0435\u0436\u0438\u0441\u0441\u0451\u0440\u0430 \u0438\u0433\u0440\u044b.","Two armies. Uses normal enemy director spawns, not timed waves.","Dos ejercitos. Apariciones normales, no oleadas temporizadas."));
                        allyLimit=SpawnRateLimit.DrawNumber(T("\u0410\u0440\u043c\u0438\u044f 1: ","Army 1: ","Ej\u00e9rcito 1: ")+TeamName(Draft[0].Team),allyLimit,ref allyText);
            enemyLimit=SpawnRateLimit.DrawNumber(T("\u0410\u0440\u043c\u0438\u044f 2: ","Army 2: ","Ej\u00e9rcito 2: ")+TeamName(Draft[1].Team),enemyLimit,ref enemyText);
            GUILayout.Label(T("\u0421\u043f\u0430\u0443\u043d \u043e\u0433\u0440\u0430\u043d\u0438\u0447\u0435\u043d \u0440\u0435\u0436\u0438\u0441\u0441\u0451\u0440\u043e\u043c \u0438 \u043b\u0438\u043c\u0438\u0442\u0430\u043c\u0438. 100 NPC \u043c\u043e\u0436\u0435\u0442 \u0441\u043d\u0438\u0437\u0438\u0442\u044c FPS.","Director pacing and limits still apply. 100 NPCs can reduce FPS.","100 PNJ pueden reducir FPS."));
            if(Running)
            {
                int aliveA=Alive(0),aliveB=Alive(1);int recent=Rate.Count;
                string state=recent>=activeRateLimit?T("\u041b\u0438\u043c\u0438\u0442 \u0437\u0430 10 \u0441","10s rate cap","Limite 10 s"):
                    aliveA+aliveB>=activeTotalLimit||(aliveA>=activeAllyLimit&&aliveB>=activeEnemyLimit)?T("\u041b\u0438\u043c\u0438\u0442 \u0436\u0438\u0432\u044b\u0445 NPC","Live NPC cap","Limite de PNJ vivos"):
                    T("\u041e\u0436\u0438\u0434\u0430\u0435\u043c \u0441\u043f\u0430\u0443\u043d \u0434\u0438\u0440\u0435\u043a\u0442\u043e\u0440\u0430","Waiting for game director","Esperando al director");
                GUILayout.Label("10s: "+recent+"/"+activeRateLimit+"  |  "+aliveA+"/"+activeAllyLimit+"  vs  "+aliveB+"/"+activeEnemyLimit+"  |  "+state);
                GUILayout.Label(T("\u0423\u0441\u043f\u0435\u0448\u043d\u044b\u0445 \u0441\u043f\u0430\u0443\u043d\u043e\u0432","Successful spawns","Apariciones exitosas")+": "+successes+"/"+attempts+" | "+(lastSuccess>0?Mathf.FloorToInt(Time.unscaledTime-lastSuccess)+" s": "--"));
            }
            GUILayout.BeginHorizontal();
            DrawSide(0);DrawSide(1);
            GUILayout.EndHorizontal();
            DrawTeamMenu();
            if(Running)
                GUILayout.Label(T("\u0410\u043a\u0442\u0438\u0432\u043d\u044b\u0435 \u0444\u0440\u0430\u043a\u0446\u0438\u0438: ","Active factions: ","Facciones activas: ")+TeamName(active[0].Team)+" vs "+TeamName(active[1].Team));
            if(Draft[0].Team==Draft[1].Team)
                GUILayout.Label(T("\u0412\u044b\u0431\u0435\u0440\u0438 \u0440\u0430\u0437\u043d\u044b\u0435 \u0444\u0440\u0430\u043a\u0446\u0438\u0438: \u0441\u0432\u043e\u0438 \u043d\u0435 \u0432\u043e\u044e\u044e\u0442 \u043c\u0435\u0436\u0434\u0443 \u0441\u043e\u0431\u043e\u0439.","Choose different factions: teammates do not fight each other.","Elige facciones distintas: los compa\u00f1eros no luchan entre s\u00ed."));
            else if(Draft[0].Team==TeamIndex.Neutral||Draft[1].Team==TeamIndex.Neutral)
                GUILayout.Label(T("\u041d\u0435\u0439\u0442\u0440\u0430\u043b\u044c\u043d\u044b\u0435 NPC \u043c\u043e\u0433\u0443\u0442 \u043d\u0435 \u0430\u0442\u0430\u043a\u043e\u0432\u0430\u0442\u044c.","Neutral NPCs may not attack.","Los PNJ neutrales pueden no atacar."));
            if(Running&&(Draft[0].Team!=active[0].Team||Draft[1].Team!=active[1].Team))
                GUILayout.Label(T("\u041d\u043e\u0432\u044b\u0435 \u0444\u0440\u0430\u043a\u0446\u0438\u0438 \u043f\u0440\u0438\u043c\u0435\u043d\u044f\u0442\u0441\u044f \u043a \u0441\u043b\u0435\u0434\u0443\u044e\u0449\u0438\u043c \u0431\u043e\u0439\u0446\u0430\u043c.","New factions apply to future spawns.","Las nuevas facciones se aplican a futuras apariciones."));
            var army=Draft[side];
            GUILayout.BeginHorizontal();if(Opt(T("\u0420\u0430\u043d\u0434\u043e\u043c NPC","Random NPCs","PNJ aleatorios"),!army.Custom))army.Custom=false;
            if(Opt(T("\u0421\u0432\u043e\u0438 NPC","Custom NPCs","PNJ propios"),army.Custom))army.Custom=true;GUILayout.EndHorizontal();
            GUILayout.BeginHorizontal();if(Opt(T("\u0411\u0435\u0437 \u0432\u0435\u0449\u0435\u0439","Default items","Objetos normales"),army.Loot==0))army.Loot=0;
            if(Opt(T("\u0421\u043b\u0443\u0447\u0430\u0439\u043d\u044b\u0435 \u0432\u0435\u0449\u0438","Random items","Objetos aleatorios"),army.Loot==1))army.Loot=1;
            if(Opt(T("\u0418\u0437 \u043f\u0440\u0435\u0441\u0435\u0442\u0430","Preset items","Equipo guardado"),army.Loot==2)){army.Loot=2;LoadPresets(true);}GUILayout.EndHorizontal();
            if(army.Loot==1){GUILayout.BeginHorizontal();GUILayout.Label(T("\u0412\u0435\u0449\u0435\u0439","Items per NPC","Objetos por PNJ")+": "+army.Count,GUILayout.Width(155));army.Count=Mathf.RoundToInt(GUILayout.HorizontalSlider(army.Count,1,30));GUILayout.EndHorizontal();}
            if(army.Loot==2)
            {
                if(Event.current.type==EventType.Layout)LoadPresets();
                GUILayout.BeginHorizontal();
                if(GUILayout.Button("<",GUILayout.Width(35))&&names.Count>0){int k=names.IndexOf(army.Preset);army.Preset=names[(k<0?0:(k+names.Count-1)%names.Count)];LoadPresets(true);}
                GUILayout.Label(army.Preset.Length>0?army.Preset:T("\u0412\u044b\u0431\u0435\u0440\u0438 \u043f\u0440\u0435\u0441\u0435\u0442","Choose preset","Elegir equipo"));
                if(GUILayout.Button(">",GUILayout.Width(35))&&names.Count>0){int k=names.IndexOf(army.Preset);army.Preset=names[(k+1)%names.Count];LoadPresets(true);}GUILayout.EndHorizontal();
            }
            army.Elite=NoEnemySpawn.DrawEliteChoices(army.Elite); if(army.Custom)MonsterSpawn.DrawWorldNpcBasket(army.Members,"war-"+side);
            bool valid=Draft[0].Team!=Draft[1].Team;foreach(var a in Draft)if((a.Custom&&a.Members.Count==0)||(a.Loot==2&&a.Preset.Length==0))valid=false;
            GUILayout.BeginHorizontal();bool can=GUI.enabled;GUI.enabled=can&&valid;
            if(Opt(Running?T("\u041f\u0440\u0438\u043c\u0435\u043d\u0438\u0442\u044c","Apply","Aplicar"):T("\u041d\u0430\u0447\u0430\u0442\u044c \u0432\u043e\u0439\u043d\u0443","Start War","Iniciar guerra"),Running)){TryStart();}
            GUI.enabled=can&&Running;if(GUILayout.Button(T("Остановить War","Stop War","Detener War"),GUILayout.Height(28)))active=null;
            GUI.enabled=old;GUILayout.EndHorizontal();GUILayout.EndVertical();
        }
    }
}