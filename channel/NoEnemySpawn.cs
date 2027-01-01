using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using RoR2;
using RoR2.CharacterAI;
using UnityEngine;
using UnityEngine.Networking;
namespace RoRCheatPanel.Channel
{
    internal static class NoEnemySpawn
    {
        private static bool ready,editor,openPending,closePending,limits,activeLimits;private static int liveLimit=30,spawnLimit=30,activeLiveLimit=30,activeSpawnLimit=30;private static string liveText="30",spawnText="30";internal static readonly SpawnRateLimit Rate=new SpawnRateLimit(); internal static int TotalLimit=>activeLiveLimit;internal static int RateLimit=>activeSpawnLimit;internal static void CommitSharedLimits(){activeLimits=limits;activeLiveLimit=liveLimit;activeSpawnLimit=spawnLimit;} private static Vector2 editorScroll; private static int activeMode,activeLoot,activeElite,activeCount=3; private static string activeName=""; private static EquipmentIndex activeEquipment=EquipmentIndex.None; private static readonly HashSet<GameObject> activeSelected=new HashSet<GameObject>(); private static readonly List<KeyValuePair<ItemIndex,int>> activeLoadout=new List<KeyValuePair<ItemIndex,int>>();
        private static Run run;
        private static int mode, loot, randomCount=3, presetIndex, elite; private static readonly HashSet<GameObject> selected=new HashSet<GameObject>(); private static readonly List<EliteDef> elites=new List<EliteDef>(); private static readonly List<KeyValuePair<CharacterMaster,int>> pendingElites=new List<KeyValuePair<CharacterMaster,int>>(); private static readonly Dictionary<string,CharacterSpawnCard> clones=new Dictionary<string,CharacterSpawnCard>(); private static readonly List<CharacterSpawnCard> naturalCards=new List<CharacterSpawnCard>();
        private static string presetName="";
        private static readonly List<string> names=new List<string>();
        private static readonly List<KeyValuePair<ItemIndex,int>> loadout=new List<KeyValuePair<ItemIndex,int>>();
        private static readonly List<ItemIndex> randomItems=new List<ItemIndex>();
        private static readonly List<CharacterSpawnCard> bosses=new List<CharacterSpawnCard>();
        private static EquipmentIndex equipment=EquipmentIndex.None;
        private static float nextPresets,nextBosses;
        private static readonly BindingFlags Flags=BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Static|BindingFlags.Instance;
        private static FieldInfo cardField;private static int blocked,resumeMode;
        private sealed class SpawnState {public SpawnCard Original;public bool Enemy; public TeamIndex? OriginalTeam; public int WarSide=-1;}
        internal static void Install(Harmony harmony)
        {
            var method=AccessTools.Method(typeof(DirectorCore),"TrySpawnObject",new[]{typeof(DirectorSpawnRequest)});
            cardField=AccessTools.Field(typeof(DirectorSpawnRequest),"spawnCard");
            if(method==null)throw new MissingMethodException("DirectorCore.TrySpawnObject");
            harmony.Patch(method,prefix:new HarmonyMethod(typeof(NoEnemySpawn),nameof(BeforeSpawn)),postfix:new HarmonyMethod(typeof(NoEnemySpawn),nameof(AfterSpawn)),finalizer:new HarmonyMethod(typeof(NoEnemySpawn),nameof(RestoreRequest)));
            var director=AccessTools.Method(typeof(CombatDirector),"FixedUpdate",Type.EmptyTypes);if(director!=null)harmony.Patch(director,prefix:new HarmonyMethod(typeof(NoEnemySpawn),nameof(DirectorTick)));var summon=AccessTools.Method(typeof(MasterSummon),"Perform",Type.EmptyTypes);if(summon!=null)harmony.Patch(summon,prefix:new HarmonyMethod(typeof(NoEnemySpawn),nameof(SummonCheck)));var draw=Type.GetType("RoRCheatPanel.UI.Tabs.ToolsTab, RoRCheatPanel")?.GetMethod("Draw",Flags);if(draw==null)throw new MissingMethodException("ToolsTab.Draw");harmony.Patch(draw,prefix:new HarmonyMethod(typeof(NoEnemySpawn),nameof(DrawPagePrefix)));ready=true;
        }
                private static bool DirectorTick()
        {
            CheckRun();return !NetworkServer.active||activeMode!=1;
        }
        private static bool SummonCheck(MasterSummon __instance,ref CharacterMaster __result)
        {
            if(!NetworkServer.active||activeMode!=1)return true;
            var source=__instance.summonerBodyObject;
            var body=source!=null?source.GetComponent<CharacterBody>():null;
            if(body==null||body.teamComponent==null||body.teamComponent.teamIndex==TeamIndex.Player||body.teamComponent.teamIndex==TeamIndex.Neutral)return true;
            blocked++;__result=null;return false;
        }
        internal static void QuickToggle()
        {
            CheckRun();if(!NetworkServer.active||!Run.instance)return;
            if(activeMode==1){activeMode=resumeMode;mode=activeMode;}else{resumeMode=activeMode;activeMode=mode=1;WarMode.Stop();}
            QuickHotkeys.Toast(activeMode==1?T("Автоспавн на паузе","Auto-spawn paused","Apariciones pausadas"):T("Автоспавн включен","Auto-spawn resumed","Apariciones activas"));
        }
        internal static void AllowWar(){if(activeMode==1){activeMode=resumeMode;mode=activeMode;}}
        private static void Reset()
        {mode=0;loot=0;elite=0;limits=false;liveLimit=spawnLimit=30;liveText=spawnText="30"; selected.Clear();randomCount=3;presetIndex=0;presetName="";loadout.Clear();equipment=EquipmentIndex.None;}
        private static void CheckRun()
        {
            if(!NetworkServer.active||!ReferenceEquals(run,Run.instance)){Reset();ApplyDraft();Rate.Clear();editor=false;openPending=false;closePending=false;run=Run.instance;bosses.Clear();naturalCards.Clear();pendingElites.Clear();foreach(var c in clones.Values)if(c!=null)UnityEngine.Object.Destroy(c);clones.Clear();nextBosses=0;}
        }
        private static bool Champion(CharacterSpawnCard card)
        {
            var master=card!=null&&card.prefab!=null?card.prefab.GetComponent<CharacterMaster>():null;
            var body=master!=null&&master.bodyPrefab!=null?master.bodyPrefab.GetComponent<CharacterBody>():null;
            return master!=null&&master.teamIndex!=TeamIndex.Player&&body!=null&&body.isChampion;
        }
        private static CharacterSpawnCard GetBoss()
        {
            if(Time.unscaledTime>=nextBosses)
            {
                nextBosses=Time.unscaledTime+15;bosses.Clear();
                naturalCards.Clear();foreach(var card in Resources.FindObjectsOfTypeAll<CharacterSpawnCard>())
                    {if(card!=null&&card.prefab!=null)naturalCards.Add(card);if(Champion(card))bosses.Add(card);}
            }
            bosses.RemoveAll(c=>c==null);
            return bosses.Count==0?null:bosses[UnityEngine.Random.Range(0,bosses.Count)];
        }
                private static CharacterSpawnCard ForMaster(CharacterSpawnCard original,GameObject master)
        {
            if(master==null)return null;
            foreach(var c in naturalCards)if(c!=null&&c.prefab==master)return c;
            string key=original.GetInstanceID()+":"+master.GetInstanceID();
            if(clones.TryGetValue(key,out var old)&&old!=null)return old;
            if(clones.Count>=256)return null;
            var clone=UnityEngine.Object.Instantiate(original);clone.prefab=master;clone.hideFlags=HideFlags.HideAndDontSave;
            clones[key]=clone;return clone;
        }
        private static bool BeforeSpawn(DirectorSpawnRequest __0,ref GameObject __result,out SpawnState __state)
        {
            __state=null;CheckRun();
            if((activeMode==0&&activeLoot==0&&activeElite==0&&!activeLimits&&!WarMode.Running)||!NetworkServer.active||__0==null||!(__0.spawnCard is CharacterSpawnCard card))return true;
            var master=card.prefab!=null?card.prefab.GetComponent<CharacterMaster>():null;
            var team=__0.teamIndexOverride??(master!=null?master.teamIndex:TeamIndex.Monster);
            if(team==TeamIndex.Player||team==TeamIndex.Neutral)return true; if(activeMode==1){blocked++;__result=null;return false;}
                        if(WarMode.Running)
            {
                // Do not turn teleporter champions into allies during the boss event.
                if(Champion(card)&&TeleporterInteraction.instance!=null&&TeleporterInteraction.instance.isCharging)return true;
                if(!WarMode.Choose(out var side,out var target,out var sideTeam)){__result=null;return false;}
                GetBoss();var replacement=ForMaster(card,target);
                if(replacement==null||cardField==null){__result=null;return false;}
                __state=new SpawnState{Enemy=true,Original=card,OriginalTeam=__0.teamIndexOverride,WarSide=side};
                try{cardField.SetValue(__0,replacement);__0.teamIndexOverride=sideTeam;}catch(Exception ex){Debug.LogWarning("War spawn: "+ex.Message);__result=null;return false;}
                return true;
            }

            if(activeLimits)
            {
                int live=0;foreach(var body in CharacterBody.readOnlyInstancesList)
                    if(body!=null&&body.healthComponent!=null&&body.healthComponent.alive&&body.teamComponent!=null&&body.teamComponent.teamIndex!=TeamIndex.Player&&body.teamComponent.teamIndex!=TeamIndex.Neutral&&body.teamComponent.teamIndex!=TeamIndex.None)live++;
                if((!Rate.Allows(activeSpawnLimit)||live>=activeLiveLimit)&&!(Champion(card)&&TeleporterInteraction.instance!=null&&TeleporterInteraction.instance.isCharging)){__result=null;return false;}
            }
            if((activeMode==2&&!Champion(card))||activeMode==3)
            {
                var boss=GetBoss();CharacterSpawnCard replacement=null;
                if(activeMode==2)replacement=boss??ForMaster(card,MonsterSpawn.WorldBossMaster());
                else
                {
                    var list=new List<GameObject>(activeSelected);list.RemoveAll(m=>m==null);
                    if(list.Count>0)replacement=ForMaster(card,list[UnityEngine.Random.Range(0,list.Count)]);
                }
                if(replacement==null||cardField==null){__result=null;return false;}
                __state=new SpawnState{Enemy=true,Original=card,OriginalTeam=__0.teamIndexOverride};
                try{cardField.SetValue(__0,replacement);__0.teamIndexOverride=team;}catch(Exception ex){Debug.LogWarning("NPC replacement: "+ex.Message);__state=null;__result=null;return false;}
            }
            else __state=new SpawnState{Enemy=true};
            return true;
        }
        private static Exception RestoreRequest(DirectorSpawnRequest __0,SpawnState __state,Exception __exception)
        {
            if(__state?.Original!=null&&__0!=null){cardField?.SetValue(__0,__state.Original);__0.teamIndexOverride=__state.OriginalTeam;}
            return __exception;
        }
        private static void AfterSpawn(GameObject __result,SpawnState __state)
        {
            if(__state==null||!__state.Enemy||__result==null||!NetworkServer.active)return; if(__state.WarSide>=0){try{WarMode.OnSpawn(__result.GetComponent<CharacterMaster>(),__state.WarSide);}catch(Exception ex){Debug.LogWarning("War loadout: "+ex.Message);}return;} if(activeLimits)Rate.Record(); if(activeLoot==0&&activeElite==0)return;
            try
            {
                var master=__result.GetComponent<CharacterMaster>();
                if(master==null||master.inventory==null)return;
                var inv=master.inventory;QueueElite(master,activeElite);
                if(activeLoot==1)
                {
                    if(randomItems.Count==0)
                        for(int i=0;i<ItemCatalog.itemCount;i++)
                        {
                            var def=ItemCatalog.GetItemDef((ItemIndex)i);
                            if(def!=null&&!def.hidden&&(def.tier==ItemTier.Tier1||def.tier==ItemTier.Tier2||def.tier==ItemTier.Tier3))randomItems.Add(def.itemIndex);
                        }
                    for(int i=0;i<activeCount&&randomItems.Count>0;i++)inv.GiveItem(randomItems[UnityEngine.Random.Range(0,randomItems.Count)],1);
                }
                else if(activeLoot==2)
                {
                    foreach(var kv in activeLoadout)inv.GiveItem(kv.Key,kv.Value);
                    if(activeEquipment!=EquipmentIndex.None)
                    {inv.SetEquipmentIndex(activeEquipment);foreach(var driver in master.GetComponents<AISkillDriver>())if(driver!=null)driver.shouldFireEquipment=true;}
                }
            }
            catch(Exception ex){Debug.LogWarning("Automatic NPC loadout: "+ex.Message);}
        }
                internal static void QueueElite(CharacterMaster master,int mode){if(master!=null&&mode!=0&&pendingElites.Count<512)pendingElites.Add(new KeyValuePair<CharacterMaster,int>(master,mode==5?UnityEngine.Random.Range(1,5):mode==6?UnityEngine.Random.Range(2,5):mode));} internal static void Tick()
        {
            CheckRun();if(!NetworkServer.active||pendingElites.Count==0)return;
            if(elites.Count==0&&AccessTools.Field(typeof(EliteCatalog),"eliteDefs")?.GetValue(null) is IEnumerable all)
                foreach(var v in all)if(v is EliteDef def&&def.eliteEquipmentDef!=null)elites.Add(def);
            for(int i=pendingElites.Count-1;i>=0;i--)
            {
                var pair=pendingElites[i];var master=pair.Key;
                if(master==null){pendingElites.RemoveAt(i);continue;}
                var body=master.GetBody();if(body==null)continue;pendingElites.RemoveAt(i);
                var inv=master.inventory;if(inv==null)continue;
                EliteDef choice=null;
                foreach(var e in elites)
                {
                    var gear=e.eliteEquipmentDef;var buff=gear.passiveBuffDef;
                    if(inv.currentEquipmentIndex==gear.equipmentIndex)inv.SetEquipmentIndex(EquipmentIndex.None);
                    if(buff!=null&&body.HasBuff(buff))body.SetBuffCount(buff.buffIndex,0);
                    string name=gear.name??"";
                    if((pair.Value==2&&name.IndexOf("Fire",StringComparison.OrdinalIgnoreCase)>=0)||(pair.Value==3&&name.IndexOf("Lightning",StringComparison.OrdinalIgnoreCase)>=0)||(pair.Value==4&&name.IndexOf("Ice",StringComparison.OrdinalIgnoreCase)>=0))choice=e;
                }
                if(choice!=null&&choice.eliteEquipmentDef.passiveBuffDef!=null)body.AddBuff(choice.eliteEquipmentDef.passiveBuffDef);
            }
        }
        private static object Field(object o,string key)=>o?.GetType().GetField(key,Flags)?.GetValue(o);
        private static void RefreshPresets(bool force=false)
        {
            if(!force&&Time.unscaledTime<nextPresets)return;nextPresets=Time.unscaledTime+8;
            var store=Type.GetType("RoRCheatPanel.PresetStore, RoRCheatPanel");
            try
            {
                var all=store?.GetMethod("LoadAll",Flags)?.Invoke(null,null) as IEnumerable;
                names.Clear();loadout.Clear();equipment=EquipmentIndex.None;
                if(all!=null)foreach(var p in all)
                {
                    var name=Field(p,"Name") as string;
                    if(string.IsNullOrWhiteSpace(name))continue;
                    names.Add(name);
                    if(name!=presetName)continue;
                    if(Field(p,"Items") is IEnumerable rows)foreach(var row in rows)
                    {
                        var id=Field(row,"Id") as string;var def=store.GetMethod("ResolveItem",Flags)?.Invoke(null,new object[]{id}) as ItemDef;
                        if(def!=null&&Field(row,"Count") is int n&&n>0)loadout.Add(new KeyValuePair<ItemIndex,int>(def.itemIndex,Mathf.Clamp(n,1,999)));
                    }
                    var eid=Field(p,"EquipmentId") as string;
                    var gear=string.IsNullOrEmpty(eid)?null:store.GetMethod("ResolveEquipment",Flags)?.Invoke(null,new object[]{eid}) as EquipmentDef;
                    equipment=gear!=null?gear.equipmentIndex:EquipmentIndex.None;
                }
                names.Sort(StringComparer.OrdinalIgnoreCase);presetIndex=names.IndexOf(presetName);
                if(presetIndex<0)presetName="";
            }
            catch(Exception ex){Debug.LogWarning("Automatic NPC preset: "+ex.Message);}
        }
        private static string T(string ru,string en,string es)=>StageEffects.Tr(ru,en,es);
        private static bool Option(string label,bool active)
        {var prev=GUI.backgroundColor;if(active)GUI.backgroundColor=ThemeButtons.Active();bool clicked=GUILayout.Button(label,GUILayout.Height(28f));GUI.backgroundColor=prev;return clicked;}
                private static void ApplyDraft()
        {
            if(mode==1&&activeMode!=1)resumeMode=activeMode;activeMode=mode;if(activeMode==1)WarMode.Stop();activeLoot=loot;activeElite=elite;activeCount=randomCount;activeName=presetName;activeLimits=limits;activeLiveLimit=liveLimit;activeSpawnLimit=spawnLimit;
            activeEquipment=equipment;activeSelected.Clear();activeSelected.UnionWith(selected);activeLoadout.Clear();activeLoadout.AddRange(loadout);
        }
        private static void LoadDraft()
        {
            mode=activeMode;loot=activeLoot;elite=activeElite;randomCount=activeCount;presetName=activeName;limits=activeLimits;liveLimit=activeLiveLimit;spawnLimit=activeSpawnLimit;liveText=liveLimit.ToString();spawnText=spawnLimit.ToString();
            equipment=activeEquipment;selected.Clear();selected.UnionWith(activeSelected);loadout.Clear();loadout.AddRange(activeLoadout);
            if(loot==2)RefreshPresets(true);
        }
        internal static void DrawOpen()
        {
            CheckRun();var was=GUI.enabled;GUI.enabled=was&&ready&&NetworkServer.active&&Run.instance!=null;
            GUILayout.BeginHorizontal();if(GUILayout.Button(T("\u041d\u0430\u0441\u0442\u0440\u043e\u0438\u0442\u044c \u0441\u043f\u0430\u0443\u043d","Configure spawning","Configurar aparicion"),GUILayout.Height(28)))openPending=true;
            var bg=GUI.backgroundColor;if(activeMode==1)GUI.backgroundColor=ThemeButtons.Active();if(GUILayout.Button(T("\u0411\u0435\u0437 \u0441\u043f\u0430\u0432\u043d\u0430","No spawns","Sin enemigos"),GUILayout.Height(28))){QuickToggle();}GUI.backgroundColor=bg;GUILayout.Label(WarMode.Running?T("War [ВКЛ]","War [ON]","War [ACTIVADA]"):activeMode==1?T("\u0412\u041a\u041b","ON","ACTIVO"):activeMode==0&&activeLoot==0&&activeElite==0&&!activeLimits?T("\u041e\u0431\u044b\u0447\u043d\u044b\u0439","Normal","Normal"):T("\u041d\u0430\u0441\u0442\u0440\u043e\u0435\u043d","Configured","Configurado"));GUILayout.EndHorizontal();GUI.enabled=was;
        }
        private static bool DrawPagePrefix()
        {
            CheckRun();
            if(Event.current.type==EventType.Layout)
            {
                if(closePending){editor=false;closePending=false;}
                if(openPending){editor=true;openPending=false;editorScroll=Vector2.zero;LoadDraft();}
            }
            if(!editor)return true;
            GUILayout.BeginHorizontal();if(GUILayout.Button(T("\u041d\u0430\u0437\u0430\u0434","Back","Volver"),GUILayout.Width(110),GUILayout.Height(28)))closePending=true;
            GUILayout.FlexibleSpace();var old=GUI.enabled;GUI.enabled=old&&(mode!=3||selected.Count>0)&&(loot!=2||presetName.Length>0);
            if(GUILayout.Button(T("\u041f\u0440\u0438\u043c\u0435\u043d\u0438\u0442\u044c","Apply","Aplicar"),GUILayout.Width(150),GUILayout.Height(28))){ApplyDraft();closePending=true;}
            GUI.enabled=old;GUILayout.EndHorizontal();
            var before=editorScroll;editorScroll=PanelResize.VerticalScroll(editorScroll,Array.Empty<GUILayoutOption>());ScrollAnchor.Begin("SpawnSettings",before);Draw();WarMode.Draw();var height=ScrollAnchor.EndContent();GUILayout.EndScrollView();editorScroll=ScrollAnchor.Finish("SpawnSettings",editorScroll,height,GUILayoutUtility.GetLastRect().height);
            return false;
        }
        internal static int DrawEliteChoices(int elite){
GUILayout.BeginHorizontal();
            if(Option(T("\u041a\u0430\u043a \u0432 \u0438\u0433\u0440\u0435","Game elites","Elites normales"),elite==0))elite=0;
            if(Option(T("\u0411\u0435\u0437 \u044d\u043b\u0438\u0442\u044b","No elites","Sin elites"),elite==1))elite=1;
            if(ThemeButtons.EliteButton(T("\u041e\u0433\u043e\u043d\u044c","Fire","Fuego"),1,elite==2))elite=2;
            if(ThemeButtons.EliteButton(T("\u041c\u043e\u043b\u043d\u0438\u044f","Lightning","Rayo"),2,elite==3))elite=3;
            if(ThemeButtons.EliteButton(T("\u041b\u0451\u0434","Ice","Hielo"),3,elite==4))elite=4;
            GUILayout.EndHorizontal();GUILayout.BeginHorizontal();
            if(Option(T("\u0421\u043c\u0435\u0441\u044c","Mixed","Mezcla"),elite==5))elite=5;
            if(Option(T("\u042d\u043b\u0438\u0442\u044b \u0441\u043b\u0443\u0447\u0430\u0439\u043d\u043e","Random elite","Elite aleatoria"),elite==6))elite=6;
            GUILayout.EndHorizontal();
            return elite; }
        internal static void Draw()
        {
            CheckRun();
            var was=GUI.enabled;GUI.enabled=was&&ready&&NetworkServer.active&&Run.instance!=null;
            GUILayout.BeginVertical(GUI.skin.box);
            GUILayout.Label(T("\u0410\u0432\u0442\u043e\u0441\u043f\u0430\u0443\u043d \u0432\u0440\u0430\u0433\u043e\u0432","World enemy spawning","Aparicion de enemigos"));if(activeMode==1)GUILayout.Label(T("\u0411\u0435\u0437 \u0441\u043f\u0430\u0432\u043d\u0430: \u0412\u041a\u041b","No spawns: ON","Sin enemigos: ACTIVO"));if(WarMode.Running)GUILayout.Label(T("War: \u044d\u0442\u0438 \u043f\u0440\u0430\u0432\u0438\u043b\u0430 \u0432\u0441\u0442\u0443\u043f\u044f\u0442 \u0432 \u0441\u0438\u043b\u0443 \u043f\u043e\u0441\u043b\u0435 Stop War.","War overrides these rules until Stop War.","War anula estas reglas hasta Stop War."));
            GUILayout.BeginHorizontal();
            if(Option(T("\u041e\u0431\u044b\u0447\u043d\u044b\u0439","Normal","Normal"),mode==0))mode=0;
            if(Option(T("\u0411\u0435\u0437 \u0441\u043f\u0430\u0432\u043d\u0430","No spawns","Sin enemigos"),mode==1))mode=1;
            if(Option(T("\u0422\u043e\u043b\u044c\u043a\u043e \u0431\u043e\u0441\u0441\u044b","Bosses only","Solo jefes"),mode==2))mode=2;
            if(Option(T("\u0421\u0432\u043e\u0438 NPC","Custom NPCs","PNJ propios"),mode==3))mode=3; if(Option(T("\u0421\u0431\u0440\u043e\u0441","Reset","Restablecer"),false))Reset();
            GUILayout.EndHorizontal();
            GUILayout.BeginHorizontal();
            if(Option(T("\u0411\u0435\u0437 \u0432\u0435\u0449\u0435\u0439","Default items","Objetos normales"),loot==0))loot=0;
            if(Option(T("\u0421\u043b\u0443\u0447\u0430\u0439\u043d\u044b\u0435 \u0432\u0435\u0449\u0438","Random items","Objetos aleatorios"),loot==1))loot=1;
            if(Option(T("\u0418\u0437 \u043f\u0440\u0435\u0441\u0435\u0442\u0430","Preset items","Equipo guardado"),loot==2)){loot=2;RefreshPresets(true);}
            GUILayout.EndHorizontal();
            if(loot==1)
            {GUILayout.BeginHorizontal();GUILayout.Label(T("\u0412\u0435\u0449\u0435\u0439 \u043d\u0430 \u043c\u043e\u0431\u0430","Items per mob","Objetos por enemigo")+": "+randomCount,GUILayout.Width(180));randomCount=Mathf.RoundToInt(GUILayout.HorizontalSlider(randomCount,1,30));GUILayout.EndHorizontal();}
            if(loot==2)
            {
                if(Event.current.type==EventType.Layout)RefreshPresets();
                GUILayout.BeginHorizontal();if(GUILayout.Button("<",GUILayout.Width(35))&&names.Count>0){presetIndex=(presetIndex+names.Count-1)%names.Count;presetName=names[presetIndex];RefreshPresets(true);}
                GUILayout.Label(presetName.Length==0?T("\u0412\u044b\u0431\u0435\u0440\u0438 \u043f\u0440\u0435\u0441\u0435\u0442","Select a preset","Elegir equipo"):presetName);
                if(GUILayout.Button(">",GUILayout.Width(35))&&names.Count>0){presetIndex=(presetIndex+1)%names.Count;presetName=names[presetIndex];RefreshPresets(true);}
                GUILayout.EndHorizontal();
            }
                        elite=DrawEliteChoices(elite);
            GUILayout.Label(T("\u041e\u0431\u0449\u0438\u0435 \u043b\u0438\u043c\u0438\u0442\u044b NPC","Shared NPC limits","Limites comunes de PNJ"));limits=GUILayout.Toggle(limits,T("\u041b\u0438\u043c\u0438\u0442 \u043e\u0431\u044b\u0447\u043d\u043e\u0433\u043e \u0441\u043f\u0430\u0432\u043d\u0430","Limit normal spawns (War always uses limits)","Limitar apariciones normales (War siempre limita)"));
            {liveLimit=SpawnRateLimit.DrawNumber(T("\u0412\u0441\u0435\u0433\u043e \u0436\u0438\u0432\u044b\u0445 NPC","Total alive NPCs","Total PNJ vivos"),liveLimit,ref liveText);spawnLimit=SpawnRateLimit.DrawNumber(T("\u041d\u043e\u0432\u044b\u0445 NPC \u0437\u0430 10 \u0441\u0435\u043a.","New NPCs per 10 sec","Nuevos PNJ por 10 s"),spawnLimit,ref spawnText);}
            if(mode==3)MonsterSpawn.DrawWorldNpcBasket(selected);
            if(mode!=0)GUILayout.Label(T("\u0412\u043d\u0438\u043c\u0430\u043d\u0438\u0435: \u043e\u0442\u043a\u043b\u044e\u0447\u0438\u0442\u0435 \u0434\u043b\u044f \u0441\u044e\u0436\u0435\u0442\u043d\u044b\u0445 \u0431\u043e\u0441\u0441\u043e\u0432.","Boss events may require Normal mode.","Los eventos de jefes pueden requerir modo normal."));
            GUILayout.EndVertical();GUI.enabled=was;
        }
    }
}
