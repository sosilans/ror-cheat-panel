using System;
using System.Collections.Generic;
using System.Reflection;
using System.Text;
using RoR2;
using RoR2.CharacterAI;
using UnityEngine;
using UnityEngine.Networking;

namespace RoRCheatPanel.Channel
{
    internal static class MonsterSpawn
    {
        private enum NpcKind
        {
            Grunt,
            Boss,
            Drone,
            Survivor
        }

        private struct Entry
        {
            public string Name;
            public GameObject Master;
            public Texture Icon;
            public TeamIndex Team;
            public NpcKind Kind;
        }

        private struct Drop
        {
            public string Name;
            public Sprite Icon;
            public Texture Tex;
            public PickupIndex Pickup;
            public bool Hidden;
            public int Tier;
        }

        private struct Prop
        {
            public string Name;
            public InteractableSpawnCard Card;
            public Texture Icon;
        }

        private struct Pending
        {
            public CharacterMaster Master;
            public int Frames;
            public bool NoAi;
            public bool NoLoot;
            public int Elite;
        }

        private static readonly List<Entry> Catalog = new List<Entry>();
        private static readonly List<Drop> Items = new List<Drop>();
        private static readonly List<Drop> Gear = new List<Drop>();
        private static readonly List<Prop> Props = new List<Prop>();
        private static readonly List<Pending> Fresh = new List<Pending>();
        private static readonly List<GameObject> Spawned = new List<GameObject>();
        private static readonly List<DropWatch> DropWatches = new List<DropWatch>();
        private static readonly List<int> Order = new List<int>();
        private static readonly HashSet<string> Favs = new HashSet<string>();
        private static bool _favsLoaded;
        private static int _catalogCount = -1;
        private static int _itemCount = -1;
        private static int _gearCount = -1;
        private static bool _propsReady;
        private static Vector2 _scroll;
        private static float _scrollHeight = 360f;
        private static string _search = "";
        private static int _page;private static int _npcSection, _npcSectionPending=-1,_npcJump=-1;private static readonly float[] NpcSectionY=new float[3];
        private static bool _grunts = true;
        private static bool _bosses = true;
        private static bool _drones = true;
        private static bool _survivors = true;
        private static bool _hiddenItems;
        private static bool _tWhite = true;
        private static bool _tGreen = true;
        private static bool _tRed = true;
        private static bool _tLunar = true;
        private static bool _tBoss = true;
        private static bool _tVoid = true;
        private static bool _tOther = true;
        private static bool _noAi;
        private static bool _allies;
        private static bool _noLoot;
        private static int _count = 1;
        private static string _spawnCountText="1", _loadoutStepText="1";
        private static int _countPage=-1;
        private static int _place;
        private static int _elite;
        private static string[] _navNames;
        private static int _navLang = -1;

        public static void Install(HarmonyLib.Harmony harmony)
        {
            var window = Type.GetType("RoRCheatPanel.UI.CheatWindow, RoRCheatPanel");
            if (window == null)
            {
                Debug.LogWarning("[RoRCheatPanel.Channel] missing CheatWindow");
                return;
            }

            var onGui = window.GetMethod("OnGUI", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static);
            if (onGui != null)
                harmony.Patch(onGui, prefix: new HarmonyLib.HarmonyMethod(typeof(MonsterSpawn), nameof(FitSpawnWindow)));
            var presetTab=Type.GetType("RoRCheatPanel.UI.Tabs.PresetsTab, RoRCheatPanel");
            var presetDraw=presetTab?.GetMethod("DrawPreset",BindingFlags.NonPublic|BindingFlags.Static);
            if(presetDraw!=null)harmony.Patch(presetDraw,prefix:new HarmonyLib.HarmonyMethod(typeof(MonsterSpawn),nameof(AddPresetLabel)),postfix:new HarmonyLib.HarmonyMethod(typeof(MonsterSpawn),nameof(RestorePresetLabel)));
            var nav = window.GetMethod("DrawNav", BindingFlags.NonPublic | BindingFlags.Static);
            var category = window.GetMethod("DrawCategory", BindingFlags.NonPublic | BindingFlags.Static);
            if (nav != null)
                harmony.Patch(nav, prefix: new HarmonyLib.HarmonyMethod(typeof(MonsterSpawn), nameof(DrawNav)));
            if (category != null)
                harmony.Patch(category, prefix: new HarmonyLib.HarmonyMethod(typeof(MonsterSpawn), nameof(DrawCategory)));
        }

        private static bool _spawnExpanded;
        private static float _normalWindowHeight = 760f;

        private static void FitSpawnWindow()
        {
            PanelResize.CaptureBeforeWindow();if (Event.current == null || Event.current.type != EventType.Layout) return;
            PanelResize.Apply(); if(PanelResize.Manual)return;
            var window = WindowType();
            var cat = window?.GetField("_cat", BindingFlags.NonPublic | BindingFlags.Static);
            var field = window?.GetField("_rect", BindingFlags.NonPublic | BindingFlags.Static);
            if (!(cat?.GetValue(null) is int category) || !(field?.GetValue(null) is Rect area)) return;
            if (category != 4)
            {
                if (_spawnExpanded)
                {
                    area.height = _normalWindowHeight;
                    field.SetValue(null, area);
                    _spawnExpanded = false;
                }
                return;
            }
            if (!_spawnExpanded) { _normalWindowHeight = area.height; _spawnExpanded = true; }
            float scale = 1f;
            var config = Type.GetType("RoRCheatPanel.CheatConfig, RoRCheatPanel");
            var entry = config?.GetField("UiScale", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static)?.GetValue(null);
            if (entry?.GetType().GetProperty("Value")?.GetValue(entry) is float value) scale = Mathf.Clamp(value, 0.6f, 2f);
            float maxY = Screen.height / scale - 16f;
            area.y = Mathf.Clamp(area.y, 0f, Mathf.Max(0f, maxY - Mathf.Min(760f, maxY)));
            area.height = Mathf.Max(120f, maxY - area.y);
            field.SetValue(null, area);
        }

        public static void Tick()
        {
            TickNpcBatch();
            WatchDrops();
            for (var i = Fresh.Count - 1; i >= 0; i--)
            {
                var item = Fresh[i];
                if (item.Master == null || item.Frames <= 0)
                {
                    Fresh.RemoveAt(i);
                    continue;
                }

                Apply(item.Master, item.NoAi, item.NoLoot, item.Elite);
                item.Frames--;
                Fresh[i] = item;
            }
        }

        private static bool DrawNav()
        {
            UpdateChecker.DrawUpdateNotice();
            var window = WindowType();
            var catField = window != null ? window.GetField("_cat", BindingFlags.NonPublic | BindingFlags.Static) : null;
            var subField = window != null ? window.GetField("Sub", BindingFlags.NonPublic | BindingFlags.Static) : null;
            if (catField == null || subField == null || !(subField.GetValue(null) is int[] sub))
                return true;

            var generation = LocGeneration();
            if (_navNames == null || _navNames.Length != 7 || _navLang != generation)
            {
                _navLang = generation;
                _navNames = new[]
                {
                    L("cat_loot"),
                    L("cat_char"),
                    L("cat_world"),
                    L("cat_tools"),
                    Tr("Спавн", "Spawn", "Invocar"),
                    L("cat_fun"),
                    L("cat_panel")
                };
            }

            var cat = Pills(_navNames, (int)catField.GetValue(null), 32f);
            catField.SetValue(null, cat);
            var names = SubNames(cat);
            if (names != null && names.Length > 1 && cat >= 0 && cat < sub.Length)
            {
                GUILayout.Space(2f);
                sub[cat] = Pills(names, sub[cat], 26f);
            }

            return false;
        }

        private static bool DrawCategory()
        {
            var window = WindowType();
            var catField = window != null ? window.GetField("_cat", BindingFlags.NonPublic | BindingFlags.Static) : null;
            var subField = window != null ? window.GetField("Sub", BindingFlags.NonPublic | BindingFlags.Static) : null;
            if (catField == null || !(subField?.GetValue(null) is int[] sub))
                return true;

            var cat = (int)catField.GetValue(null);
            switch (cat)
            {
                case 0:
                    Tab(sub[0] == 1 ? "EquipmentTab" : sub[0] == 2 ? "PresetsTab" : "ItemsTab");
                    break;
                case 1:
                    Tab(sub[1] == 1 ? "SkillsTab" : sub[1] == 2 ? "AchievementsTab" : "CharactersTab");
                    break;
                case 2:
                    Tab(sub[2] == 1 ? "TeamsTab" : sub[2] == 2 ? "StagesTab" : sub[2] == 3 ? "RunTab" : "PlayersTab");
                    break;
                case 3:
                    Tab("ToolsTab");
                    break;
                case 4:
                    DrawPage();
                    break;
                case 5:
                    Tab("FunTab");
                    break;
                default:
                    Tab("AboutTab");
                    break;
            }

            return false;
        }

        private static void DrawPage()
        {
            if(Event.current.type==EventType.Layout&&_npcSectionPending>=0){_npcSection=_npcSectionPending;_npcJump=_npcSection;_npcSectionPending=-1;}
            GUILayout.Label(Tr(
                "Хост. НПС появляются перед тобой. Предметы и снаряжение падают на землю. Объекты — сундуки, бочки и прочее.",
                "Host only. NPCs appear in front of you. Items and equipment drop on the ground. Objects are chests, barrels, and the rest.",
                "Solo anfitrión. Los PNJ aparecen delante. Los objetos y el equipo caen al suelo. El resto son cofres, barriles y demás."));
            GUILayout.BeginHorizontal();
            _page = Pick(_page, Tr("НПС", "NPCs", "PNJ"), 0);
            _page = Pick(_page, Tr("Предметы", "Items", "Objetos"), 1);
            _page = Pick(_page, Tr("Снаряжение", "Equipment", "Equipo"), 2);
            _page = Pick(_page, Tr("Объекты", "Objects", "Cosas"), 3);
            GUILayout.EndHorizontal();

            if (_page == 0 && _showLoadout && _edit != null) { DrawLoadoutEditor(); return; }
            GUILayout.Space(6f);
            GUILayout.Label(Tr("Поиск в выбранной категории", "Search selected category", "Buscar en la categoría"));
            _search = GUILayout.TextField(_search ?? "", GUILayout.Height(24f));
            GUILayout.Label(Tr("Место и количество", "Placement and count", "Lugar y cantidad"));
            GUILayout.BeginHorizontal();
            _place = Pick(_place, Tr("Перед собой", "In front", "Delante"), 0);
            _place = Pick(_place, Tr("Под ноги", "At feet", "A los pies"), 1);
            _place = Pick(_place, Tr("Кольцо", "Ring", "Anillo"), 2);
            _place = Pick(_place, Tr("Прицел", "Crosshair", "Mira"), 3);
            var count = _page == 0 ? _npcCount : _count;
            if(_countPage!=_page){_countPage=_page;_spawnCountText=count.ToString();}
            var maxCount=_page==0?100:20;
            count=CompactCount(count,ref _spawnCountText,maxCount,10,Mathf.Min(50,maxCount),"npc-spawn-count");
            if(_page==0)_npcCount=count;else _count=count;
            if (GUILayout.Button(Tr("Убрать вызванное", "Clear spawned", "Quitar invocado"), GUILayout.Height(24f)))
            {
                _npcBatch = null;
                ClearSpawned();
            }
            GUILayout.EndHorizontal();
            if (_page == 0)
            {

                GUILayout.BeginHorizontal();
                _noAi = Toggle(_noAi, Tr("Без интеллекта", "No AI", "Sin IA"));
                _allies = Toggle(_allies, _allies ? Tr("\u0421\u043e\u044e\u0437\u043d\u0438\u043a\u0438", "Allies", "Aliados") : Tr("\u0412\u0440\u0430\u0433\u0438", "Enemies", "Enemigos"));
                GUILayout.EndHorizontal();
                GUILayout.BeginHorizontal();
                _elite = PickElite(_elite, Tr("Без элиты", "No elite", "Sin élite"), 0);
                _elite = PickElite(_elite, Tr("Огонь", "Fire", "Fuego"), 1);
                _elite = PickElite(_elite, Tr("Молния", "Lightning", "Rayo"), 2);
                _elite = PickElite(_elite, Tr("Лёд", "Glacial", "Glacial"), 3);
                GUILayout.EndHorizontal();
            }
            else if (_page == 1)
            {
                GUILayout.BeginHorizontal();
                _tWhite = Toggle(_tWhite, L("tier_white"));
                _tGreen = Toggle(_tGreen, L("tier_green"));
                _tRed = Toggle(_tRed, L("tier_red"));
                _tLunar = Toggle(_tLunar, L("tier_lunar"));
                _tBoss = Toggle(_tBoss, L("tier_boss"));
                _tVoid = Toggle(_tVoid, L("tier_void"));
                _tOther = Toggle(_tOther, L("tier_other"));
                _hiddenItems = Toggle(_hiddenItems, Tr("Скрытые", "Hidden", "Ocultos"));
                GUILayout.EndHorizontal();
            }

            if (_page == 0)
            {
                GUILayout.BeginHorizontal();
                for(int n=0;n<3;n++){var old=GUI.backgroundColor;if(_npcSection==n)GUI.backgroundColor=ThemeButtons.Active();if(GUILayout.Button(NpcSectionTitle(n),GUILayout.Height(28f)))_npcSectionPending=n;GUI.backgroundColor=old;}
                GUILayout.EndHorizontal();
                if (_npcBatch != null)
                {
                    GUILayout.BeginHorizontal();
                    GUILayout.Label(Tr("Очередь NPC: ", "NPC batch: ", "Lote de PNJ: ") + _npcBatch.Next + "/" + _npcBatch.Count);
                    if (GUILayout.Button(Tr("Отменить оставшихся", "Cancel remaining", "Cancelar pendientes")))
                        _npcBatch = null;
                    GUILayout.EndHorizontal();
                }
            }

            var anchorKey="Spawn."+_page;var beforeScroll=_scroll;var viewport=FitScroll(ref _scrollHeight);_scroll = GUILayout.BeginScrollView(_scroll, false, true, GUIStyle.none, GUI.skin.verticalScrollbar,GUILayout.Height(viewport));ScrollAnchor.Begin(anchorKey,beforeScroll);
            if(_page<=2)
            {
                GUILayout.BeginHorizontal();var selectedName=_page==0?(quickNpc.HasValue?quickNpc.Value.Name:""):(quickDrop.HasValue?quickDrop.Value.Name:"");
                GUILayout.Label(Tr("Выбрано для бинда: ","Selected for hotkey: ","Elegido para tecla: ")+(selectedName==""?"-":selectedName));
                if(GUILayout.Button(Tr("Снять выбор","Clear selection","Quitar selección"),GUILayout.Width(140f)))ClearQuickSelection();
                GUILayout.EndHorizontal();
            }
            var needle = (_search ?? "").Trim();
            var shown = 0;
            if (_page == 0){shown=-1;if(NpcHeader(0,NpcSectionTitle(0)))shown=DrawNpcs(needle);}
            else if (_page == 1)
                shown = DrawDropGrid(Items, EnsureItems, needle, true);
            else if (_page == 2)
                shown = DrawDropGrid(Gear, EnsureGear, needle, false);
            else
                shown = DrawProps(needle);

            if (shown == 0)
                GUILayout.Label(Tr("Никого не нашёл", "Nothing matches", "Nada coincide"));
            if (_page == 0) DrawSharedNpcPresets();
            GUILayout.Space(16f);
            var contentHeight=ScrollAnchor.EndContent();GUILayout.EndScrollView();_scroll=ScrollAnchor.Finish(anchorKey,_scroll,contentHeight,viewport);_scroll.x=0;if(_page==0&&_npcJump>=0&&Event.current.type==EventType.Repaint){_scroll.y=Mathf.Clamp(NpcSectionY[_npcJump]-4f,0f,Mathf.Max(0f,contentHeight-viewport));_npcJump=-1;}
        }

        private static float FitScroll(ref float remembered)
        {
            var window = WindowType();
            var panel = window?.GetField("_rect", BindingFlags.NonPublic | BindingFlags.Static)?.GetValue(null) is Rect area
                ? area.height
                : 720f;
            if (Event.current != null && Event.current.type == EventType.Repaint)
            {
                var last = GUILayoutUtility.GetLastRect();
                if (last.yMax > 24f && panel > last.yMax + 80f)
                    remembered = Mathf.Clamp(panel - last.yMax - 18f, 180f, panel - 36f);
            }

            return remembered;
        }

        internal static int CompactCount(int count,ref string text,int max,int first,int second,string control)
        {
            if(GUILayout.Button("-",GUILayout.Width(28f),GUILayout.Height(24f))){count=Mathf.Max(1,count-1);text=count.ToString();}
            if(GUILayout.Button("+",GUILayout.Width(28f),GUILayout.Height(24f))){count=Mathf.Min(max,count+1);text=count.ToString();}
            GUI.SetNextControlName(control);
            var edited=GUILayout.TextField(text??count.ToString(),3,GUILayout.Width(48f),GUILayout.Height(24f));
            if(edited!=text)
            {
                text=edited;
                if(int.TryParse(edited,out var value)&&value>0) count=Mathf.Clamp(value,1,max);
            }
            if(GUI.GetNameOfFocusedControl()!=control)text=count.ToString();
            if(GUILayout.Button("1",GUILayout.Width(28f),GUILayout.Height(24f))){count=1;text="1";}
            if(GUILayout.Button(first.ToString(),GUILayout.Width(38f),GUILayout.Height(24f))){count=first;text=count.ToString();}
            if(GUILayout.Button(second.ToString(),GUILayout.Width(42f),GUILayout.Height(24f))){count=second;text=count.ToString();}
            return count;
        }

        private static int PickElite(int selected,string label,int index)
        {
            if(index==0)return Pick(selected,label,index); if(ThemeButtons.EliteButton(label,index,selected==index))selected=index;return selected;
        }

        private static int Pick(int page, string label, int index)
        {
            var prev = GUI.backgroundColor;
            if (page == index)
                GUI.backgroundColor = ThemeButtons.Active();
            if (GUILayout.Button(label, GUILayout.Height(28f)))
                page = index;
            GUI.backgroundColor = prev;
            return page;
        }

        private static int DrawNpcs(string needle)
        {
            EnsureCatalog();
            if(Event.current.type==EventType.Layout&&_pendingNpcKinds!=null){_grunts=_pendingNpcKinds[0];_bosses=_pendingNpcKinds[1];_drones=_pendingNpcKinds[2];_survivors=_pendingNpcKinds[3];_pendingNpcKinds=null;}
            Order.Clear();
            for (var pass = 0; pass < 2; pass++)
            {
                for (var i = 0; i < Catalog.Count; i++)
                {
                    var entry = Catalog[i];
                    if (!NpcVisible(entry, needle))
                        continue;
                    var fav = IsFav("n:" + entry.Name);
                    if (pass == 0 && fav)
                        Order.Add(i);
                    if (pass == 1 && !fav)
                        Order.Add(i);
                }
            }

            return DrawCards(Order.Count, index =>
            {
                var entry = Catalog[Order[index]];
                DrawCard(entry.Icon, null, entry.Name, "n:" + entry.Name, NpcTip(entry), entry.Master != null ? entry.Master.name : "", "NPC", () => Spawn(entry),select:()=>{quickNpc=entry;quickNpcId=QuickId(0,entry.Master!=null?entry.Master.name:"");});
            });
        }

        private static bool[] _pendingNpcKinds;
        private static void DrawNpcKindFilters()
        {
            GUILayout.BeginHorizontal();
            bool grunts=Toggle(_grunts,Tr("\u041e\u0431\u044b\u0447\u043d\u044b\u0435","Grunts","Comunes"));
            bool bosses=Toggle(_bosses,Tr("\u0427\u0435\u043c\u043f\u0438\u043e\u043d\u044b","Champions","Campeones"));
            bool drones=Toggle(_drones,Tr("\u0414\u0440\u043e\u043d\u044b","Drones","Drones"));
            bool survivors=Toggle(_survivors,Tr("\u0412\u044b\u0436\u0438\u0432\u0448\u0438\u0435","Survivors","Supervivientes"));
            GUILayout.EndHorizontal();
            if(grunts!=_grunts||bosses!=_bosses||drones!=_drones||survivors!=_survivors)
                _pendingNpcKinds=new[]{grunts,bosses,drones,survivors};
        }

        private static bool NpcVisible(Entry entry, string needle)
        {
            if (entry.Kind == NpcKind.Grunt && !_grunts)
                return false;
            if (entry.Kind == NpcKind.Boss && !_bosses)
                return false;
            if (entry.Kind == NpcKind.Drone && !_drones)
                return false;
            if (entry.Kind == NpcKind.Survivor && !_survivors)
                return false;
            if (needle.Length > 0 && entry.Name.IndexOf(needle, StringComparison.OrdinalIgnoreCase) < 0)
                return false;
            return true;
        }

        private static readonly CatalogFilter SpawnEquipmentFilter=new CatalogFilter(), SpawnObjectFilter=new CatalogFilter(), NpcEquipmentFilter=new CatalogFilter();
        private static readonly ListFavorites.InventoryPages[] SpawnPages =
        {
            new ListFavorites.InventoryPages(), new ListFavorites.InventoryPages(),
            new ListFavorites.InventoryPages(), new ListFavorites.InventoryPages()
        };

        private static int DrawCards(int count, Action<int> draw)
        {
            ListFavorites.Metrics(out var columns,out var card); _gridCardWidth=card;
            int pageSize = columns * 4;
            var pages = SpawnPages[_page];
            ListFavorites.PageRange(count, pageSize, pages, _search+(_page==0?("|"+_grunts+_bosses+_drones+_survivors):_page==2?("|"+SpawnEquipmentFilter.Current):_page==3?("|"+SpawnObjectFilter.Current):""), out var start, out var end);
            if(_page==0) DrawNpcKindFilters(); else if(_page==2)SpawnEquipmentFilter.DrawEquipment(); else if(_page==3)SpawnObjectFilter.DrawObjects();
            for (int row = start; row < end; row += columns)
            {
                GUILayout.BeginHorizontal();
                GUILayout.FlexibleSpace();
                for (int i = row; i < Math.Min(row + columns, end); i++) draw(i);
                for(int i=Math.Min(row+columns,end);i<row+columns;i++)if(GUILayout.Button(GUIContent.none,GUIStyle.none,GUILayout.Width(card+4f),GUILayout.Height(110f)))ClearQuickSelection();
                GUILayout.FlexibleSpace();
                GUILayout.EndHorizontal();
            }
            GUILayout.Space(10f);
            ListFavorites.DrawPageControls(count, pageSize, pages, false);
            GUILayout.Space(8f);
            return count;
        }

                private static Entry? quickNpc;
        private static Drop? quickDrop;
        private static string quickNpcId="",quickDropId="";
        private static string QuickId(int page,string secondary)=>page+":"+secondary;
        private static void ClearQuickSelection(){if(_page==0){quickNpc=null;quickNpcId="";}else if(_page==1||_page==2){quickDrop=null;quickDropId="";}}
        private static bool AimSurface(out Vector3 point)
        {
            point=Vector3.zero;var body=HostBody();
            if(body&&body.inputBank&&Physics.Raycast(body.inputBank.GetAimRay(),out var hit,150f,LayerIndex.world.mask,QueryTriggerInteraction.Ignore)){point=hit.point;return true;}
            Toast(Tr("Наведи прицел на поверхность","Aim at a surface","Apunta a una superficie"));return false;
        }
        internal static void QuickNpc()
        {
            if(!quickNpc.HasValue||!quickNpc.Value.Master){Toast(Tr("Выбери NPC во вкладке Спавн","Select an NPC in Spawn","Elige un PNJ en Invocar"));return;}
            if(!AimSurface(out _))return;
            var saved=_place;try{_place=3;Spawn(quickNpc.Value);}finally{_place=saved;}
        }
        internal static void QuickPickup()
        {
            if(!quickDrop.HasValue||!quickDrop.Value.Pickup.isValid){Toast(Tr("Выбери предмет во вкладке Спавн","Select a pickup in Spawn","Elige un objeto en Invocar"));return;}
            if(!AimSurface(out _))return;
            int saved=_place;try{_place=3;SpawnDrop(quickDrop.Value);}finally{_place=saved;}
        }
        internal static void QuickRain(int amount)
        {
            if(!AimSurface(out var point))return;
            EnsureItems();
            var pool=Items.FindAll(d=>!d.Hidden&&d.Pickup.isValid&&TierOn(d.Tier));
            bool selected=quickDrop.HasValue&&quickDrop.Value.Pickup.isValid;
            if(!selected&&pool.Count==0){Toast(Tr("Нет предметов выбранной редкости","No items in selected tiers","Sin objetos de las rarezas elegidas"));return;}
            int n=Mathf.Clamp(amount,1,40);
            for(int i=0;i<n;i++)
            {
                var p=point+Vector3.up*10f+new Vector3(UnityEngine.Random.Range(-3f,3f),UnityEngine.Random.Range(0f,2f),UnityEngine.Random.Range(-3f,3f));
                var index=selected?quickDrop.Value.Pickup:pool[UnityEngine.Random.Range(0,pool.Count)].Pickup;
                PickupDropletController.CreatePickupDroplet(index,p,Vector3.down*2f);
            }
            Toast(Tr("Дождь предметов: ","Item rain: ","Lluvia de objetos: ")+n);
        }
        private static float _gridCardWidth=100f;
        private static void DrawCard(Texture texture, Sprite sprite, string name, string key, string tip, string secondary, string glyph, Action spawn, string npcKey = null, Action select=null)
        {
            var hint = (string.IsNullOrEmpty(tip) ? name : tip) + "\n" + secondary;
            var shortId = secondary.Length > 16 ? "…" + secondary.Substring(secondary.Length - 15) : secondary;
            GUILayout.BeginVertical(GUILayout.Width(_gridCardWidth));
            GUILayout.BeginHorizontal();
            GUILayout.FlexibleSpace(); Star(key);
            if(!string.IsNullOrEmpty(npcKey)){
                LoadProfiles();bool saved=NpcProfiles.ContainsKey(npcKey);var color=GUI.backgroundColor;if(saved)GUI.backgroundColor=ThemeButtons.Active();
                if(GUILayout.Button(new GUIContent(saved?"\u2713":"+",Tr("\u041b\u0438\u0447\u043d\u044b\u0439 \u043d\u0430\u0431\u043e\u0440 NPC","NPC-specific loadout","Equipo propio del PNJ")),GUILayout.Width(28f),GUILayout.Height(28f)))OpenProfile(npcKey,name);
                GUI.backgroundColor=color;
            }
            GUILayout.FlexibleSpace();
            GUILayout.EndHorizontal();
            GUILayout.BeginHorizontal();
            GUILayout.FlexibleSpace();
            DrawPortrait(texture, sprite, glyph, select);
            GUI.Label(GUILayoutUtility.GetLastRect(), new GUIContent(string.Empty, hint));
            GUILayout.FlexibleSpace();
            GUILayout.EndHorizontal();
            if(select!=null){if(GUILayout.Button(new GUIContent(name,hint),NameStyle(),GUILayout.Width(_gridCardWidth-8f),GUILayout.Height(32f)))select();}
            else GUILayout.Label(new GUIContent(name,hint),NameStyle(),GUILayout.Width(_gridCardWidth-8f),GUILayout.Height(32f));
            var spawnTip = Tr("Заспавнить: ", "Spawn: ", "Invocar: ") + name + "\n" + hint;
            if (GUILayout.Button(new GUIContent(Tr("Спавн", "Spawn", "Invocar"), spawnTip), GUILayout.Width(_gridCardWidth-8f), GUILayout.Height(24f)))
            {select?.Invoke();spawn();}
            GUILayout.EndVertical();
            bool chosen=select!=null&&QuickId(_page,secondary)==(_page==0?quickNpcId:quickDropId);
            Frame(GUILayoutUtility.GetLastRect(),chosen);
        }

        private static int DrawDropGrid(List<Drop> list, Action ensure, string needle, bool tiers)
        {
            ensure(); if(!tiers){var filter=SpawnEquipmentFilter.Current;}
            Order.Clear();
            for (var pass = 0; pass < 2; pass++)
            {
                for (var i = 0; i < list.Count; i++)
                {
                    var drop = list[i];
                    if(!tiers&&!SpawnEquipmentFilter.AllowsEquipment(EquipmentCatalog.GetEquipmentDef(PickupCatalog.GetPickupDef(drop.Pickup).equipmentIndex)))continue;
                    if (!DropVisible(drop, needle, tiers))
                        continue;
                    var fav = IsFav(DropKey(drop));
                    if (pass == 0 && fav)
                        Order.Add(i);
                    if (pass == 1 && !fav)
                        Order.Add(i);
                }
            }

            return DrawCards(Order.Count, index =>
            {
                var drop = list[Order[index]];
                DrawCard(drop.Tex, drop.Icon, drop.Name, DropKey(drop), DropTip(drop), drop.Pickup.ToString(), tiers ? "ITM" : "EQ", () => SpawnDrop(drop),select:()=>{quickDrop=drop;quickDropId=QuickId(_page,drop.Pickup.ToString());});
            });
        }

        private static bool DropVisible(Drop drop, string needle, bool tiers)
        {
            if (drop.Hidden && !_hiddenItems)
                return false;
            if (tiers && !TierOn(drop.Tier))
                return false;
            if (needle.Length > 0 && drop.Name.IndexOf(needle, StringComparison.OrdinalIgnoreCase) < 0)
                return false;
            return true;
        }

        private static string DropKey(Drop drop)
        {
            return "d:" + drop.Name;
        }

        private static int DrawProps(string needle)
        {
            EnsureProps(); var objectFilter=SpawnObjectFilter.Current;
            Order.Clear();
            for (var pass = 0; pass < 2; pass++)
            {
                for (var i = 0; i < Props.Count; i++)
                {
                    var prop = Props[i];
                    if(!SpawnObjectFilter.AllowsObject(prop.Card!=null?prop.Card.name:prop.Name,prop.Icon==null))continue;
                    if (needle.Length > 0 && prop.Name.IndexOf(needle, StringComparison.OrdinalIgnoreCase) < 0)
                        continue;
                    var fav = IsFav("p:" + prop.Name);
                    if (pass == 0 && fav)
                        Order.Add(i);
                    if (pass == 1 && !fav)
                        Order.Add(i);
                }
            }

            return DrawCards(Order.Count, index =>
            {
                var prop = Props[Order[index]];
                DrawCard(prop.Icon, null, prop.Name, "p:" + prop.Name, prop.Name, prop.Card != null ? prop.Card.name : "", "OBJ", () => SpawnProp(prop));
            });
        }

        private static string NpcTip(Entry entry)
        {
            var master = entry.Master != null ? entry.Master.GetComponent<CharacterMaster>() : null;
            var body = master != null && master.bodyPrefab != null ? master.bodyPrefab.GetComponent<CharacterBody>() : null;
            var text = body != null ? Describe(body) : null;
            return string.IsNullOrEmpty(text) ? entry.Name : text;
        }

        private static string DropTip(Drop drop)
        {
            var def = PickupCatalog.GetPickupDef(drop.Pickup);
            if (def.itemIndex != ItemIndex.None)
            {
                var item = ItemCatalog.GetItemDef(def.itemIndex);
                if (item != null)
                    return Describe(item);
            }

            if (def.equipmentIndex != EquipmentIndex.None)
            {
                var gear = EquipmentCatalog.GetEquipmentDef(def.equipmentIndex);
                if (gear != null)
                    return Describe(gear);
            }

            return drop.Name;
        }

        private static string Describe(object arg)
        {
            var type = Type.GetType("RoRCheatPanel.GameUtil, RoRCheatPanel");
            if (type == null || arg == null)
                return "";
            foreach (var info in type.GetMethods(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static))
            {
                if (info.Name != "Description")
                    continue;
                var parameters = info.GetParameters();
                if (parameters.Length == 1 && parameters[0].ParameterType.IsInstanceOfType(arg))
                    return info.Invoke(null, new[] { arg }) as string ?? "";
            }

            return "";
        }

        internal static void DrawPortrait(Texture texture, Sprite sprite, string glyph, Action select=null)
        {
            var rect = GUILayoutUtility.GetRect(44f, 44f, GUILayout.Width(44f), GUILayout.Height(44f));
            if (sprite != null && sprite.texture != null)
            {
                var area = sprite.textureRect;
                var uv = new Rect(
                    area.x / sprite.texture.width,
                    area.y / sprite.texture.height,
                    area.width / sprite.texture.width,
                    area.height / sprite.texture.height);
                GUI.DrawTextureWithTexCoords(rect, sprite.texture, uv, true);
            }
            else if (texture != null)
            {
                GUI.DrawTexture(rect, texture, ScaleMode.ScaleToFit, true);
            }
            else if (Event.current.type == EventType.Repaint)
            {
                GUI.Box(rect, glyph);
            }
            if(select!=null&&GUI.Button(rect,GUIContent.none,GUIStyle.none))select();
        }

        private static Texture2D _pixel;
        private static Texture2D _gem;

        internal static void Frame(Rect rect, bool selected=false)
        {
            if (Event.current.type != EventType.Repaint || rect.width < 2f)
                return;
            var prev = GUI.color;
            GUI.color = selected?new Color(.2f,1f,.55f,1f):new Color(0.62f, 0.72f, 0.98f, 0.95f);
            var pixel = Pixel();
            float edge = selected?3f:1f;
            GUI.DrawTexture(new Rect(rect.x, rect.y, rect.width, edge), pixel);
            GUI.DrawTexture(new Rect(rect.x, rect.yMax - edge, rect.width, edge), pixel);
            GUI.DrawTexture(new Rect(rect.x, rect.y, edge, rect.height), pixel);
            GUI.DrawTexture(new Rect(rect.xMax - edge, rect.y, edge, rect.height), pixel);
            GUI.color = prev;
        }

        private static Texture2D Pixel()
        {
            if (_pixel != null)
                return _pixel;
            _pixel = new Texture2D(1, 1, TextureFormat.RGBA32, false);
            _pixel.SetPixel(0, 0, Color.white);
            _pixel.Apply();
            _pixel.hideFlags = HideFlags.HideAndDontSave;
            return _pixel;
        }

        private static Texture2D Gem()
        {
            if (_gem != null)
                return _gem;
            const int n = 32;
            _gem = new Texture2D(n, n, TextureFormat.RGBA32, false);
            var pixels = new Color[n * n];
            for (var i = 0; i < pixels.Length; i++)
                pixels[i] = new Color(0f, 0f, 0f, 0f);
            for (var y = 0; y < n; y++)
            {
                for (var x = 0; x < n; x++)
                {
                    var dx = Mathf.Abs(x - 15.5f);
                    var dy = Mathf.Abs(y - 15.5f);
                    if (dx / 11f + dy / 14f > 1f)
                        continue;
                    var border = dx / 11f + dy / 14f > 0.82f;
                    pixels[y * n + x] = border
                        ? new Color(0.75f, 0.9f, 1f, 1f)
                        : Color.Lerp(new Color(0.25f, 0.15f, 0.55f, 1f), new Color(0.35f, 0.85f, 0.95f, 1f), y / 31f);
                }
            }

            _gem.SetPixels(pixels);
            _gem.Apply();
            _gem.hideFlags = HideFlags.HideAndDontSave;
            return _gem;
        }

        private static bool Toggle(bool value, string label)
        {
            var prev = GUI.backgroundColor;
            if (value)
                GUI.backgroundColor = ThemeButtons.Active();
            if (GUILayout.Button(label, GUILayout.Height(26f)))
                value = !value;
            GUI.backgroundColor = prev;
            return value;
        }

        private static void EnsureCatalog()
        {
            if (!BodyCatalog.availability.available)
                return;
            if (_catalogCount == BodyCatalog.bodyCount && Catalog.Count > 0)
                return;

            Catalog.Clear();
            _catalogCount = BodyCatalog.bodyCount;
            for (var i = 0; i < BodyCatalog.bodyCount; i++)
            {
                var body = BodyCatalog.GetBodyPrefabBodyComponent((BodyIndex)i);
                if (body == null)
                    continue;
                var team = body.teamComponent != null ? body.teamComponent.teamIndex : TeamIndex.None;
                var masterIndex = MasterCatalog.FindAiMasterIndexForBody(body.bodyIndex);
                if (!masterIndex.isValid)
                    continue;
                var prefab = MasterCatalog.GetMasterPrefab(masterIndex);
                if (prefab == null)
                    continue;
                if (team == TeamIndex.None)
                    team = TeamIndex.Monster;
                var name = Pretty(body);
                Catalog.Add(new Entry
                {
                    Name = name,
                    Master = prefab,
                    Icon = body.portraitIcon,
                    Team = team,
                    Kind = Classify(body, team)
                });
            }

            Catalog.Sort((a, b) => string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase));
        }

                private static readonly ListFavorites.InventoryPages WorldPickPages=new ListFavorites.InventoryPages(),WorldBasketPages=new ListFavorites.InventoryPages();
        private static readonly List<Action> WorldBasketPending=new List<Action>();
        private static string worldNeedle=""; private static int worldKinds=15,worldKindsPending=15;
                internal static GameObject RandomWarMaster()
        {
            EnsureCatalog();var list=Catalog.FindAll(e=>e.Master!=null&&(e.Kind==NpcKind.Grunt||e.Kind==NpcKind.Boss));
            return list.Count==0?null:list[UnityEngine.Random.Range(0,list.Count)].Master;
        }
        internal static GameObject WorldBossMaster()
        {
            EnsureCatalog(); var list=Catalog.FindAll(e=>e.Kind==NpcKind.Boss&&e.Master!=null);
            return list.Count==0?null:list[UnityEngine.Random.Range(0,list.Count)].Master;
        }
        internal static void DrawWorldNpcBasket(HashSet<GameObject> selected,string scope="world")
        {
            EnsureCatalog();
            if(Event.current.type==EventType.Layout){worldKinds=worldKindsPending;foreach(var a in WorldBasketPending)a();WorldBasketPending.Clear();}
            if(PanelSections.Header(scope+"-npc-catalog",Tr("\u041a\u0430\u0442\u0430\u043b\u043e\u0433 NPC","NPC catalog","Catalogo PNJ"),true)){GUILayout.BeginHorizontal();GUILayout.Label(Tr("\u041f\u043e\u0438\u0441\u043a NPC","Find NPC","Buscar PNJ"),GUILayout.Width(110));
            worldNeedle=GUILayout.TextField(worldNeedle??""); GUILayout.EndHorizontal();
            var visible=Catalog.FindAll(e=>e.Master!=null&&((worldKinds&(1<<(int)e.Kind))!=0)&&(worldNeedle.Length==0||e.Name.IndexOf(worldNeedle,StringComparison.OrdinalIgnoreCase)>=0));
            WorldGrid(visible,selected,WorldPickPages,scope+"|"+worldNeedle+"|"+worldKinds,true); }
            if(PanelSections.Header(scope+"-npc-basket",Tr("\u041a\u043e\u0440\u0437\u0438\u043d\u0430 \u043c\u043e\u0431\u043e\u0432","Enemy basket","Cesta de enemigos")+" ("+selected.Count+")",true)){GUILayout.BeginHorizontal();GUILayout.FlexibleSpace();
            if(GUILayout.Button(Tr("\u041e\u0447\u0438\u0441\u0442\u0438\u0442\u044c","Clear","Limpiar"),GUILayout.Width(125)))WorldBasketPending.Add(()=>selected.Clear());GUILayout.EndHorizontal();
            WorldGrid(Catalog.FindAll(e=>e.Master!=null&&selected.Contains(e.Master)),selected,WorldBasketPages,scope+"|basket"); }
        }
        private static void WorldGrid(List<Entry> list,HashSet<GameObject> selected,ListFavorites.InventoryPages pages,string key,bool filters=false)
        {
            ListFavorites.Metrics(out var cols,out var card);int size=cols*2;
                        ListFavorites.PageRange(list.Count,size,pages,key,out int start,out int end);
            if(filters)
            {
                string[] labels={Tr("\u041e\u0431\u044b\u0447\u043d\u044b\u0435","Grunts","Comunes"),Tr("\u0427\u0435\u043c\u043f\u0438\u043e\u043d\u044b","Champions","Campeones"),"Drones",Tr("\u0412\u044b\u0436\u0438\u0432\u0448\u0438\u0435","Survivors","Supervivientes")};
                GUILayout.BeginHorizontal();for(int i=0;i<labels.Length;i++){int bit=1<<i;bool on=(worldKinds&bit)!=0;if(Toggle(on,labels[i])!=on)worldKindsPending^=bit;}GUILayout.EndHorizontal();
            }
            for(int row=start;row<end;row+=cols)
            {
                GUILayout.BeginHorizontal();GUILayout.FlexibleSpace();
                for(int i=row;i<Math.Min(row+cols,end);i++)
                {
                    var e=list[i];bool on=selected.Contains(e.Master);var old=GUI.backgroundColor;
                    GUILayout.BeginVertical(GUILayout.Width(card));GUILayout.BeginHorizontal();GUILayout.FlexibleSpace();DrawPortrait(e.Icon,null,"NPC");GUILayout.FlexibleSpace();GUILayout.EndHorizontal();
                    GUILayout.Label(new GUIContent(e.Name,e.Master.name),NameStyle(),GUILayout.Width(card-8),GUILayout.Height(32));
                    if(on)GUI.backgroundColor=ThemeButtons.Active();
                    if(GUILayout.Button(on?"-":"+",GUILayout.Width(card-8),GUILayout.Height(26)))WorldBasketPending.Add(()=>{if(!selected.Remove(e.Master))selected.Add(e.Master);});
                    GUI.backgroundColor=old;GUILayout.EndVertical();Frame(GUILayoutUtility.GetLastRect());
                }
                GUILayout.FlexibleSpace();GUILayout.EndHorizontal();
            }
            ListFavorites.DrawPageControls(list.Count,size,pages,false);
        }

        private sealed class NpcBatch
        {
            public Entry Entry;
            public Run Run;
            public int SceneHandle;
            public CharacterBody Body; public NetworkUser DelegateUser;
            public Vector3 Origin;
            public Vector3 Forward;
            public int Count, Next, Spawned, Placement, Elite;
            public bool NoAi, NoLoot;
            public TeamIndex Team;
            public KeyValuePair<ItemIndex, int>[] Loadout; public EquipmentIndex Equipment;
        }

        private static NpcBatch _npcBatch;
        private static int _npcCount = 1;
        private static bool _showLoadout;
        private static string _loadoutSearch = "";
        private static readonly Dictionary<ItemIndex, int> NpcLoadout = new Dictionary<ItemIndex, int>();

        private static readonly Dictionary<string,Dictionary<ItemIndex,int>> NpcProfiles=new Dictionary<string,Dictionary<ItemIndex,int>>();
        private static readonly ListFavorites.InventoryPages NpcItemPages=new ListFavorites.InventoryPages();
        private static Dictionary<ItemIndex,int> _edit;
        private static string _profile="", _profileName="";
        private static Vector2 _npcItemScroll; private static float _npcItemHeight=550f;
        private static bool _profileLoaded, _onlyPicked;
        private static bool _spawnWithItems=true;
        private static string _presetName="", _selectedPreset="";
        private static int _presetIndex;
        private static float _presetsNext;
        private static List<object> _sharedPresets=new List<object>();
        private static Type PresetStoreType()=>Type.GetType("RoRCheatPanel.PresetStore, RoRCheatPanel");
        private static FieldInfo PresetField(object obj,string key)=>obj.GetType().GetField(key,BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Instance);
        private static string PresetName(object obj)=>PresetField(obj,"Name")?.GetValue(obj) as string??"";
        private static string DisplayPresetName(string name)=>name.StartsWith("[NPC] ",StringComparison.Ordinal)?name.Substring(6)+" (NPC)":name+Tr(" (\u0438\u0433\u0440\u043e\u043a)"," (Player)"," (Jugador)");
        private static void RefreshSharedPresets()
        {
            if(Time.realtimeSinceStartup<_presetsNext || (Event.current!=null && Event.current.type!=EventType.Layout && _sharedPresets.Count>0))return;_presetsNext=Time.realtimeSinceStartup+8f;
            try{var src=PresetStoreType()?.GetMethod("LoadAll",BindingFlags.Public|BindingFlags.Static)?.Invoke(null,null) as System.Collections.IEnumerable;_sharedPresets.Clear();if(src!=null)foreach(var item in src)if(item!=null)_sharedPresets.Add(item);_presetIndex=Mathf.Clamp(_presetIndex,0,_sharedPresets.Count);}catch(Exception ex){Debug.LogWarning("NPC presets: "+ex.Message);}
        }
        private static bool SaveNamedNpcPreset()
        {
            var name=(_presetName??"").Trim();if(name.Length==0||name.IndexOfAny(System.IO.Path.GetInvalidFileNameChars())>=0)return false;
            try{_presetsNext=0;RefreshSharedPresets();var stored="[NPC] "+name;if(_sharedPresets.Exists(p=>string.Equals(PresetName(p),stored,StringComparison.OrdinalIgnoreCase))){Toast(Tr("\u0418\u043c\u044f \u0443\u0436\u0435 \u0437\u0430\u043d\u044f\u0442\u043e","Name already exists","Nombre existente"));return false;}
                var type=Type.GetType("RoRCheatPanel.CheatPreset, RoRCheatPanel");var stack=Type.GetType("RoRCheatPanel.ItemStack, RoRCheatPanel");var obj=Activator.CreateInstance(type,true);PresetField(obj,"Name").SetValue(obj,stored); var equipment=EquipmentCatalog.GetEquipmentDef(_npcEquipment); PresetField(obj,"EquipmentId").SetValue(obj,equipment!=null?equipment.name:"");var list=(System.Collections.IList)PresetField(obj,"Items").GetValue(obj);
                foreach(var kv in _edit){var def=ItemCatalog.GetItemDef(kv.Key);if(def==null)continue;var row=Activator.CreateInstance(stack,true);PresetField(row,"Id").SetValue(row,def.name);PresetField(row,"Count").SetValue(row,kv.Value);list.Add(row);}
                PresetStoreType().GetMethod("Save",BindingFlags.Public|BindingFlags.Static).Invoke(null,new[]{obj});_selectedPreset=DisplayPresetName(stored);_presetsNext=0;return true;
            }catch(Exception ex){Debug.LogWarning("NPC save preset: "+ex.Message);return false;}
        }

        private static int _loadoutStep=1;
        private static bool _npcGearPage;
        private static readonly bool[] NpcCatalogTiers={true,true,true,true,true,true,true,true,false};
        private static readonly bool[] NpcInventoryTiers={true,true,true,true,true,true,true,true,true};
        private static EquipmentIndex _npcEquipment=EquipmentIndex.None;
        private static readonly ListFavorites.InventoryPages NpcCartPages=new ListFavorites.InventoryPages();
        private static readonly List<Action> NpcCartPending=new List<Action>();
                private static float _npcLoadoutTop;
        private static string NpcSectionTitle(int index)
        {
            switch(index)
            {
                case 0:return Tr("\u0412\u044b\u0431\u043e\u0440 NPC","NPC selection","Elegir PNJ");
                case 1:return Tr("\u041f\u0440\u0435\u0434\u043c\u0435\u0442\u044b \u0434\u043b\u044f NPC","NPC starting items","Objetos del PNJ");
                default:return Tr("\u0418\u043d\u0432\u0435\u043d\u0442\u0430\u0440\u044c NPC","NPC inventory","Inventario de PNJ");
            }
        }
        private static bool NpcHeader(int section,string title)
        {
            bool on=_npcSection==section;var old=GUI.backgroundColor;if(on)GUI.backgroundColor=ThemeButtons.Active();
            if(GUILayout.Button((on?"\u25be  ":"\u25b8  ")+title,GUILayout.Height(30f)))_npcSectionPending=section;
            GUI.backgroundColor=old;
            if(Event.current.type==EventType.Repaint)NpcSectionY[section]=GUILayoutUtility.GetLastRect().yMin;
            return on;
        }
        private static void DrawSharedNpcPresets()
        {
            LoadProfiles();
            if(Event.current!=null && Event.current.type==EventType.Layout){foreach(var apply in NpcCartPending)apply();NpcCartPending.Clear();}
            if(Event.current!=null && Event.current.type==EventType.Repaint)
                _npcLoadoutTop=GUILayoutUtility.GetLastRect().yMax;
            GUILayout.Space(12f);
            GUILayout.BeginVertical("box");
            if(NpcHeader(1,NpcSectionTitle(1))){
            GUILayout.Label(Tr("\u0412\u044b\u0431\u0440\u0430\u043d\u043d\u043e\u0435 \u043f\u043e\u043f\u0430\u0434\u0451\u0442 \u0442\u043e\u043b\u044c\u043a\u043e \u0432 \u043d\u043e\u0432\u044b\u0445 NPC.","Selected items go only to newly spawned NPCs.","Los objetos elegidos solo se entregan a PNJ nuevos."));
            GUILayout.BeginHorizontal();
            var category=_npcGearPage?1:0;
            category=Pick(category,Tr("\u0412\u0441\u0435 \u043f\u0440\u0435\u0434\u043c\u0435\u0442\u044b","All items","Todos los objetos"),0);
            category=Pick(category,Tr("\u0421\u043d\u0430\u0440\u044f\u0436\u0435\u043d\u0438\u0435 Q","Equipment Q","Equipo Q"),1);
            _npcGearPage=category==1;
            GUILayout.EndHorizontal();
            GUILayout.Label(Tr("\u041f\u043e\u0438\u0441\u043a","Search","Buscar"));
            _loadoutSearch=GUILayout.TextField(_loadoutSearch??"",GUILayout.Height(26f));
            GUILayout.BeginHorizontal();
            _loadoutStep=CompactCount(_loadoutStep,ref _loadoutStepText,99,10,50,"npc-cart-step"); GUILayout.FlexibleSpace();
            GUILayout.EndHorizontal();
            if(!_npcGearPage)DrawNpcTiers(NpcCatalogTiers);
            if(_npcGearPage){EnsureGear();var gearFilter=NpcEquipmentFilter.Current;} else EnsureItems();
            var matches=new List<Drop>();
            foreach(var drop in _npcGearPage?Gear:Items)
            {
                var pd=PickupCatalog.GetPickupDef(drop.Pickup);
                if(pd==null) continue;
                if(_npcGearPage)
                {
                    var eq=EquipmentCatalog.GetEquipmentDef(pd.equipmentIndex);
                    if(eq==null||!NpcEquipmentFilter.AllowsEquipment(eq))continue;
                    if(_loadoutSearch.Length>0&&TokenName(eq.nameToken,eq.name).IndexOf(_loadoutSearch,StringComparison.OrdinalIgnoreCase)<0&&eq.name.IndexOf(_loadoutSearch,StringComparison.OrdinalIgnoreCase)<0)continue;
                }
                else
                {
                    if(pd.itemIndex==ItemIndex.None||!NpcTierVisible(drop,NpcCatalogTiers))continue;
                    var it=ItemCatalog.GetItemDef(pd.itemIndex);
                    if(it==null)continue;
                    if(_loadoutSearch.Length>0&&TokenName(it.nameToken,it.name).IndexOf(_loadoutSearch,StringComparison.OrdinalIgnoreCase)<0&&it.name.IndexOf(_loadoutSearch,StringComparison.OrdinalIgnoreCase)<0)continue;
                }
                matches.Add(drop);
            }
            ListFavorites.Metrics(out var cols,out var card);_gridCardWidth=card;int size=cols*4;
            ListFavorites.PageRange(matches.Count,size,NpcItemPages,_loadoutSearch+"|"+_npcGearPage+"|"+TierKey(NpcCatalogTiers)+"|"+NpcEquipmentFilter.Current,out var start,out var end); if(_npcGearPage)NpcEquipmentFilter.DrawEquipment();
            for(int row=start;row<end;row+=cols)
            {
                GUILayout.BeginHorizontal();
                GUILayout.FlexibleSpace();
                for(int i=row;i<Math.Min(row+cols,end);i++) {if(_npcGearPage)DrawNpcGearCard(matches[i]);else DrawNpcCatalogCard(matches[i]);}
                for(int i=Math.Min(row+cols,end);i<row+cols;i++)GUILayout.Space(card+4f);
                GUILayout.FlexibleSpace();
                GUILayout.EndHorizontal();
            }
            ListFavorites.DrawPageControls(matches.Count,size,NpcItemPages,false); }
            GUILayout.Space(10f);
            DrawNpcCart();
            GUILayout.Space(10f);
            GUILayout.Label(Tr("\u041d\u0430\u0437\u0432\u0430\u043d\u0438\u0435 \u043d\u0430\u0431\u043e\u0440\u0430","Preset name","Nombre del equipo"));
            GUILayout.BeginHorizontal();
            _presetName=GUILayout.TextField(_presetName??"",GUILayout.Height(26f),GUILayout.MinWidth(180f));
            var wasEnabled=GUI.enabled;
            GUI.enabled=wasEnabled&&(NpcLoadout.Count>0||_npcEquipment!=EquipmentIndex.None)&&!string.IsNullOrWhiteSpace(_presetName);
            if(GUILayout.Button(Tr("\u0421\u043e\u0445\u0440\u0430\u043d\u0438\u0442\u044c NPC","Save NPC preset","Guardar equipo PNJ"),GUILayout.Height(26f)))
            {
                _edit=new Dictionary<ItemIndex,int>(NpcLoadout);
                if(SaveNamedNpcPreset()){SaveProfiles();_presetName="";Toast(Tr("\u041d\u0430\u0431\u043e\u0440 NPC \u0441\u043e\u0445\u0440\u0430\u043d\u0451\u043d","NPC preset saved","Equipo PNJ guardado"));}
            }
            GUI.enabled=wasEnabled;
            if(GUILayout.Button(Tr("\u0421\u0431\u0440\u043e\u0441\u0438\u0442\u044c","Reset","Vaciar"),GUILayout.Height(26f))) {NpcCartPending.Add(ClearNpcDraft);}
            GUILayout.EndHorizontal();
            RefreshSharedPresets();
            GUILayout.Label(Tr("\u0421\u043e\u0445\u0440\u0430\u043d\u0451\u043d\u043d\u044b\u0435 \u043d\u0430\u0431\u043e\u0440\u044b","Saved presets","Equipos guardados"));
            GUILayout.BeginHorizontal();
            var presetCount=_sharedPresets.Count+1;
            if(GUILayout.Button("<",GUILayout.Width(35f))) _presetIndex=(_presetIndex+presetCount-1)%presetCount;
            GUILayout.Label(_presetIndex==0?EmptyPresetName():DisplayPresetName(PresetName(_sharedPresets[_presetIndex-1])));
            if(GUILayout.Button(">",GUILayout.Width(35f))) _presetIndex=(_presetIndex+1)%presetCount;
            if(GUILayout.Button(Tr("\u0412\u044b\u0431\u0440\u0430\u0442\u044c","Select","Elegir")))
            {
                if(_presetIndex==0)NpcCartPending.Add(ClearNpcDraft);
                else {var preset=_sharedPresets[_presetIndex-1];NpcCartPending.Add(()=>SelectNpcPreset(preset));}
            }
            GUILayout.EndHorizontal();
            GUILayout.BeginHorizontal();
            _spawnWithItems=Toggle(_spawnWithItems,_spawnWithItems?Tr("\u0421 \u043f\u0440\u0435\u0434\u043c\u0435\u0442\u0430\u043c\u0438","With items","Con objetos"):Tr("\u0411\u0435\u0437 \u043f\u0440\u0435\u0434\u043c\u0435\u0442\u043e\u0432","Without items","Sin objetos"));
            _noLoot=Toggle(_noLoot,Tr("\u0411\u0435\u0437 \u0434\u0440\u043e\u043f\u0430 \u043f\u0440\u0438 \u0441\u043c\u0435\u0440\u0442\u0438","No death drops","Sin botin al morir"));
            GUILayout.EndHorizontal();
            GUILayout.EndVertical();
        }

        private static void ChangeNpcCart(ItemIndex index,int delta) { NpcCartPending.Add(()=>ApplyNpcCartChange(index,delta)); }
        private static void ApplyNpcCartChange(ItemIndex index,int delta) {
            NpcLoadout.TryGetValue(index,out var count);

            var next=Mathf.Clamp(count+delta,0,99);
            if(next==count) return;
            if(next==0) NpcLoadout.Remove(index); else NpcLoadout[index]=next;
            _selectedPreset="";
        }

        private static void DrawNpcCatalogCard(Drop drop,bool inventory=false)
        {
            var pd=PickupCatalog.GetPickupDef(drop.Pickup);
            var it=pd!=null?ItemCatalog.GetItemDef(pd.itemIndex):null;
            if(it==null)return;
            NpcLoadout.TryGetValue(it.itemIndex,out var count);
            var tip=DropTip(drop);
            GUILayout.BeginVertical(GUILayout.Width(_gridCardWidth));
            GUILayout.BeginHorizontal();GUILayout.FlexibleSpace();Star(DropKey(drop));GUILayout.EndHorizontal();
            GUILayout.BeginHorizontal();GUILayout.FlexibleSpace();
            DrawPortrait(drop.Tex,drop.Icon,"ITM");
            var icon=GUILayoutUtility.GetLastRect();
            if(GUI.Button(icon,new GUIContent("",tip),GUIStyle.none))ChangeNpcCart(it.itemIndex,_loadoutStep);
            GUILayout.FlexibleSpace();GUILayout.EndHorizontal();
            GUILayout.Label(new GUIContent(TokenName(it.nameToken,it.name),tip),NameStyle(),GUILayout.Width(_gridCardWidth-8f),GUILayout.Height(32f));
            GUILayout.BeginHorizontal();GUILayout.FlexibleSpace();
            if(GUILayout.Button("-",GUILayout.Width(22f),GUILayout.Height(22f)))ChangeNpcCart(it.itemIndex,-_loadoutStep);
            GUILayout.Label("x"+count,GUILayout.Width(29f),GUILayout.Height(22f));
            if(GUILayout.Button("+",GUILayout.Width(22f),GUILayout.Height(22f)))ChangeNpcCart(it.itemIndex,_loadoutStep);
            if(inventory&&GUILayout.Button("x",GUILayout.Width(20f),GUILayout.Height(22f)))ChangeNpcCart(it.itemIndex,-Math.Max(count,99));
            GUILayout.FlexibleSpace();GUILayout.EndHorizontal();GUILayout.EndVertical();Frame(GUILayoutUtility.GetLastRect());
        }

        private static string TierKey(bool[] values)=>string.Concat(Array.ConvertAll(values,x=>x?"1":"0"));
        internal static void DrawNpcTiers(bool[] values)
        {
            var names=new[]{L("tier_white"),L("tier_green"),L("tier_red"),L("tier_lunar"),L("tier_boss"),L("tier_void"),Tr("\u0415\u0434\u0430","Food","Comida"),L("tier_other"),Tr("\u0421\u043a\u0440\u044b\u0442\u044b\u0435","Hidden","Ocultos")};
            GUILayout.BeginHorizontal();
            int per=Mathf.Clamp(Mathf.FloorToInt(PanelResize.ContentWidth/108f),4,9);for(int i=0;i<names.Length;i++){if(i>0&&i%per==0){GUILayout.EndHorizontal();GUILayout.BeginHorizontal();}values[i]=Toggle(values[i],names[i]);}
            GUILayout.EndHorizontal();
        }

        private static bool NpcTierVisible(Drop drop,bool[] filters)
        {
            if(drop.Hidden&&!filters[8])return false;
            var tier=((ItemTier)drop.Tier).ToString();
            int slot=drop.Tier==0?0:drop.Tier==1?1:drop.Tier==2?2:drop.Tier==3?3:drop.Tier==4?4:
                tier.StartsWith("Void",StringComparison.OrdinalIgnoreCase)?5:tier.IndexOf("Food",StringComparison.OrdinalIgnoreCase)>=0?6:7;
            return filters[slot];
        }

        private static void DrawNpcCart()
        {
            GUILayout.Space(10f);
            GUILayout.BeginVertical("box");
            var total=0;foreach(var count in NpcLoadout.Values)total+=count;
            if(!NpcHeader(2,NpcSectionTitle(2)+" ("+NpcLoadout.Count+" / "+total+")")){GUILayout.EndVertical();return;}
            if(_selectedPreset.Length>0)GUILayout.Label(_selectedPreset);
            DrawNpcEquipmentSummary();
            DrawNpcTiers(NpcInventoryTiers);
            EnsureItems();
            var matches=new List<Drop>();
            foreach(var drop in Items)
            {
                var pd=PickupCatalog.GetPickupDef(drop.Pickup);
                if(pd!=null&&NpcLoadout.ContainsKey(pd.itemIndex)&&NpcTierVisible(drop,NpcInventoryTiers))matches.Add(drop);
            }
            ListFavorites.Metrics(out var cols,out var card);_gridCardWidth=card;
            int size=cols*4;
            ListFavorites.PageRange(matches.Count,size,NpcCartPages,TierKey(NpcInventoryTiers),out var start,out var end);
            for(int row=start;row<end;row+=cols)
            {
                GUILayout.BeginHorizontal();GUILayout.FlexibleSpace();
                for(int i=row;i<Math.Min(row+cols,end);i++)DrawNpcCatalogCard(matches[i],true);
                for(int i=Math.Min(row+cols,end);i<row+cols;i++)GUILayout.Space(card+4f);
                GUILayout.FlexibleSpace();GUILayout.EndHorizontal();
            }
            ListFavorites.DrawPageControls(matches.Count,size,NpcCartPages,false);
            GUILayout.EndVertical();
        }

        private static void DrawNpcGearCard(Drop drop)
        {
            var pd=PickupCatalog.GetPickupDef(drop.Pickup);
            var def=pd!=null?EquipmentCatalog.GetEquipmentDef(pd.equipmentIndex):null;
            if(def==null)return;
            var tip=DropTip(drop);
            GUILayout.BeginVertical(GUILayout.Width(_gridCardWidth));
            GUILayout.BeginHorizontal();GUILayout.FlexibleSpace();Star(DropKey(drop));GUILayout.EndHorizontal();
            GUILayout.BeginHorizontal();GUILayout.FlexibleSpace();
            DrawPortrait(drop.Tex,drop.Icon,"Q");GUI.Label(GUILayoutUtility.GetLastRect(),new GUIContent("",tip));
            GUILayout.FlexibleSpace();GUILayout.EndHorizontal();
            GUILayout.Label(new GUIContent(TokenName(def.nameToken,def.name),tip),NameStyle(),GUILayout.Width(_gridCardWidth-8f),GUILayout.Height(32f));
            var previous=GUI.backgroundColor;
            if(_npcEquipment==def.equipmentIndex)GUI.backgroundColor=ThemeButtons.Active();
            if(GUILayout.Button(new GUIContent(_npcEquipment==def.equipmentIndex?Tr("\u0412\u044b\u0431\u0440\u0430\u043d\u043e","Selected","Elegido"):Tr("\u0412\u044b\u0431\u0440\u0430\u0442\u044c","Select","Elegir"),tip),GUILayout.Width(_gridCardWidth-8f),GUILayout.Height(22f)))
            {var index=def.equipmentIndex;NpcCartPending.Add(()=>{_npcEquipment=_npcEquipment==index?EquipmentIndex.None:index;_selectedPreset="";});}
            GUI.backgroundColor=previous;
            GUILayout.EndVertical();Frame(GUILayoutUtility.GetLastRect());
        }

        private static void DrawNpcEquipmentSummary()
        {
            GUILayout.BeginHorizontal();
            var def=EquipmentCatalog.GetEquipmentDef(_npcEquipment);
            if(def!=null)DrawPortrait(def.pickupIconTexture,def.pickupIconSprite,"Q");
            GUILayout.Label("Q: "+(def!=null?TokenName(def.nameToken,def.name):Tr("\u041d\u0435 \u0432\u044b\u0431\u0440\u0430\u043d\u043e","None","Ninguno")));
            var old=GUI.enabled;GUI.enabled=old&&def!=null;
            if(GUILayout.Button("x",GUILayout.Width(28f)))NpcCartPending.Add(()=>{_npcEquipment=EquipmentIndex.None;_selectedPreset="";});
            GUI.enabled=old;GUILayout.EndHorizontal();
        }

        private static string EmptyPresetName()=>Tr("\u041f\u0443\u0441\u0442\u043e\u0439 \u043d\u0430\u0431\u043e\u0440","None (Empty inventory)","Ninguno (Inventario vacio)");
        private static void ClearNpcDraft()
        {
            NpcLoadout.Clear();
            _npcEquipment=EquipmentIndex.None;
            _selectedPreset=EmptyPresetName();
            _presetName="";
            _presetIndex=0;
            SaveProfiles();
        }

        private static void SelectNpcPreset(object obj)
        {
            var items=PresetField(obj,"Items").GetValue(obj) as System.Collections.IEnumerable;if(items==null)return;NpcLoadout.Clear();var resolve=PresetStoreType()?.GetMethod("ResolveItem",BindingFlags.Public|BindingFlags.Static);foreach(var row in items){var id=PresetField(row,"Id").GetValue(row) as string;var def=resolve?.Invoke(null,new object[]{id}) as ItemDef;if(def!=null&&PresetField(row,"Count").GetValue(row) is int n&&n>0)NpcLoadout[def.itemIndex]=n;} var gearId=PresetField(obj,"EquipmentId")?.GetValue(obj) as string; var gear=PresetStoreType()?.GetMethod("ResolveEquipment",BindingFlags.Public|BindingFlags.Static)?.Invoke(null,new object[]{gearId}) as EquipmentDef; _npcEquipment=gear!=null?gear.equipmentIndex:EquipmentIndex.None; _selectedPreset=DisplayPresetName(PresetName(obj));SaveProfiles();
        }
        private static void AddPresetLabel(object __0,ref string __state){__state=PresetName(__0);PresetField(__0,"Name").SetValue(__0,DisplayPresetName(__state));}
        private static void RestorePresetLabel(object __0,string __state){if(__state!=null)PresetField(__0,"Name").SetValue(__0,__state);}

        private static void DrawLoadout()
        {
            LoadProfiles();
            if(GUILayout.Button(Tr("\u041f\u0440\u0435\u0434\u043c\u0435\u0442\u044b \u0434\u043b\u044f NPC","NPC starting items","Objetos del PNJ")+" ("+NpcLoadout.Count+")")) OpenProfile("",Tr("\u041e\u0431\u0449\u0438\u0439 \u043d\u0430\u0431\u043e\u0440","Default loadout","Equipo general"));
        }
        private static void OpenProfile(string key,string name)
        {
            LoadProfiles(); _profile=key; _profileName=name; _presetName="";
            _edit=new Dictionary<ItemIndex,int>(key.Length>0 && NpcProfiles.TryGetValue(key,out var old)?old:NpcLoadout);
            _loadoutSearch=""; _onlyPicked=false; _npcItemScroll=Vector2.zero; _showLoadout=true;
        }
        private static void DrawLoadoutEditor()
        {
            GUILayout.Label(Tr("\u041f\u0440\u0435\u0434\u043c\u0435\u0442\u044b NPC: ","NPC starting items: ","Objetos del PNJ: ")+_profileName);
            GUILayout.BeginHorizontal();
            if(GUILayout.Button(Tr("\u041e\u0442\u043c\u0435\u043d\u0430","Cancel","Cancelar")))_showLoadout=false;
            if(_profile.Length>0 && GUILayout.Button(Tr("\u041e\u0431\u0449\u0438\u0439 \u043d\u0430\u0431\u043e\u0440","Use default","Usar general"))){NpcProfiles.Remove(_profile);SaveProfiles();_showLoadout=false;}
            GUILayout.EndHorizontal();
            GUILayout.BeginHorizontal();var category=Pick(_npcGearPage?1:0,Tr("\u041f\u0440\u0435\u0434\u043c\u0435\u0442\u044b","Items","Objetos"),0);category=Pick(category,Tr("\u0421\u043d\u0430\u0440\u044f\u0436\u0435\u043d\u0438\u0435 Q","Equipment Q","Equipo Q"),1);_npcGearPage=category==1;GUILayout.EndHorizontal();
            GUILayout.Label(Tr("\u041f\u043e\u0438\u0441\u043a","Search","Buscar"));
            _loadoutSearch=GUILayout.TextField(_loadoutSearch??"",GUILayout.Height(26f));
            GUILayout.BeginHorizontal();_onlyPicked=GUILayout.Toggle(_onlyPicked,Tr("\u0422\u043e\u043b\u044c\u043a\u043e \u0432\u044b\u0431\u0440\u0430\u043d\u043d\u044b\u0435","Selected only","Solo elegidos"));
            GUILayout.Label(_edit.Count+"/12");if(GUILayout.Button(Tr("\u041e\u0447\u0438\u0441\u0442\u0438\u0442\u044c","Clear loadout","Vaciar equipo")))_edit.Clear();GUILayout.EndHorizontal();
            EnsureItems(); var matches=new List<Drop>();
            foreach(var drop in Items){var pd=PickupCatalog.GetPickupDef(drop.Pickup);if(pd==null||pd.itemIndex==ItemIndex.None||drop.Hidden)continue;var it=ItemCatalog.GetItemDef(pd.itemIndex);if(it==null||(_onlyPicked&&!_edit.ContainsKey(pd.itemIndex)))continue;
                if(_loadoutSearch.Length>0&&TokenName(it.nameToken,it.name).IndexOf(_loadoutSearch,StringComparison.OrdinalIgnoreCase)<0&&it.name.IndexOf(_loadoutSearch,StringComparison.OrdinalIgnoreCase)<0)continue;matches.Add(drop);}
            _npcItemScroll=GUILayout.BeginScrollView(_npcItemScroll,false,false,GUILayout.Height(FitScroll(ref _npcItemHeight)));
            const int cols=8,size=32;ListFavorites.PageRange(matches.Count,size,NpcItemPages,_loadoutSearch+"|"+_onlyPicked,out var start,out var end);
            for(int row=start;row<end;row+=cols){GUILayout.BeginHorizontal();for(int i=row;i<Math.Min(row+cols,end);i++)DrawNpcItem(matches[i]);GUILayout.EndHorizontal();}
            GUILayout.Space(10f);ListFavorites.DrawPageControls(matches.Count,size,NpcItemPages,false);GUILayout.Label(Tr("\u041d\u0430\u0437\u0432\u0430\u043d\u0438\u0435 \u043d\u0430\u0431\u043e\u0440\u0430","Preset name","Nombre del equipo"));_presetName=GUILayout.TextField(_presetName??"",GUILayout.Height(26f));var wasEnabled=GUI.enabled;GUI.enabled=wasEnabled&&!string.IsNullOrWhiteSpace(_presetName);if(GUILayout.Button(Tr("\u0421\u043e\u0445\u0440\u0430\u043d\u0438\u0442\u044c","Save","Guardar")) && SaveNamedNpcPreset()){NpcLoadout.Clear();foreach(var kv in _edit)NpcLoadout[kv.Key]=kv.Value;SaveProfiles();_showLoadout=false;}GUI.enabled=wasEnabled;GUILayout.EndScrollView();
        }
        private static void DrawNpcItem(Drop drop)
        {
            var it=ItemCatalog.GetItemDef(PickupCatalog.GetPickupDef(drop.Pickup).itemIndex);if(it==null)return;
            _edit.TryGetValue(it.itemIndex,out var qty);GUILayout.BeginVertical(GUILayout.Width(100f));GUILayout.BeginHorizontal();GUILayout.FlexibleSpace();DrawPortrait(drop.Tex,drop.Icon,"ITM");GUILayout.FlexibleSpace();GUILayout.EndHorizontal();
            GUILayout.Label(new GUIContent(TokenName(it.nameToken,it.name),DropTip(drop)),NameStyle(),GUILayout.Width(92f),GUILayout.Height(36f));GUILayout.BeginHorizontal();
            if(GUILayout.Button("-",GUILayout.Width(26f))&&qty>0){if(qty==1)_edit.Remove(it.itemIndex);else _edit[it.itemIndex]=qty-1;}
            GUILayout.Label(qty.ToString(),GUILayout.Width(30f));if(GUILayout.Button("+",GUILayout.Width(26f))&&qty<99&&(qty>0||_edit.Count<12))_edit[it.itemIndex]=qty+1;
            GUILayout.EndHorizontal();GUILayout.EndVertical();Frame(GUILayoutUtility.GetLastRect());
        }
        private static void LoadProfiles()
        {
            if(_profileLoaded||!ItemCatalog.availability.available)return;_profileLoaded=true; _npcEquipment=EquipmentCatalog.FindEquipmentIndex(PlayerPrefs.GetString("RoRCheatPanel.NpcEquipment.v1",""));
            foreach(string line in PlayerPrefs.GetString("RoRCheatPanel.NpcLoadouts.v1","").Split('\n')){var a=line.Split('\t');if(a.Length!=3)continue;Dictionary<ItemIndex,int> items;if(a[0].Length==0)items=NpcLoadout;else if(!NpcProfiles.TryGetValue(a[0],out items))NpcProfiles[a[0]]=items=new Dictionary<ItemIndex,int>();
                if(a[1].Length==0)continue;var index=ItemCatalog.FindItemIndex(a[1]);if(index!=ItemIndex.None&&int.TryParse(a[2],out int n)&&n>0)items[index]=n;}
        }
        private static void SaveProfiles()
        {
            var data=new StringBuilder();Action<string,Dictionary<ItemIndex,int>> write=(key,items)=>{if(items.Count==0)data.Append(key).Append("\t\t0\n");foreach(var kv in items){var it=ItemCatalog.GetItemDef(kv.Key);if(it!=null)data.Append(key).Append('\t').Append(it.name).Append('\t').Append(kv.Value).Append('\n');}};
            write("",NpcLoadout);foreach(var kv in NpcProfiles)write(kv.Key,kv.Value);PlayerPrefs.SetString("RoRCheatPanel.NpcLoadouts.v1",data.ToString());var gear=EquipmentCatalog.GetEquipmentDef(_npcEquipment);PlayerPrefs.SetString("RoRCheatPanel.NpcEquipment.v1",gear!=null?gear.name:"");PlayerPrefs.Save();
        }
        private static Dictionary<ItemIndex,int> LoadoutFor(Entry entry){LoadProfiles();return entry.Master!=null&&NpcProfiles.TryGetValue(entry.Master.name,out var saved)?saved:NpcLoadout;}

        private static void Spawn(Entry entry)
        { LoadProfiles();
            if(!NetworkServer.active){if(entry.Master!=null)DelegatedAccess.RequestSpawn(42,Mathf.Clamp(_npcCount,1,12),_place|(_elite<<2)|(_allies?16:0)|(_noAi?32:0)|(_noLoot?64:0),entry.Master.name);return;}
            if (_npcBatch != null)
            {
                Toast(Tr("Дождитесь конца или отмените очередь.", "Wait for or cancel the active batch.", "Espera o cancela el lote activo."));
                return;
            }
            var body = HostBody();
            if (body == null || entry.Master == null || Run.instance == null)
                return;
            var forward = FlatForward(body);
            var origin = body.footPosition;
            var placement = _place;
            if (placement == 3)
            {
                if (body.inputBank != null && Physics.Raycast(body.inputBank.aimOrigin, body.inputBank.aimDirection,
                    out var hit, 150f, LayerIndex.world.mask, QueryTriggerInteraction.Ignore))
                    origin = hit.point;
                else
                    placement = 0;
            }
            _npcBatch = new NpcBatch
            {
                Entry = entry, Run = Run.instance, SceneHandle = UnityEngine.SceneManagement.SceneManager.GetActiveScene().handle,
                Body = body, DelegateUser = _delegatedUser, Origin = origin, Forward = forward, Count = Mathf.Clamp(_npcCount, 1, 100),
                Placement = placement, NoAi = _noAi, NoLoot = _noLoot, Elite = _elite,
                Team = SpawnTeam(entry), Equipment = _spawnWithItems ? _npcEquipment : EquipmentIndex.None, Loadout = _spawnWithItems ? new List<KeyValuePair<ItemIndex,int>>(NpcLoadout).ToArray() : Array.Empty<KeyValuePair<ItemIndex,int>>()
            };
        }

        private static void TickNpcBatch()
        {
            var batch = _npcBatch;
            if (batch == null)
                return;
            if (!NetworkServer.active || Run.instance == null || Run.instance != batch.Run || batch.Body == null
                || batch.SceneHandle != UnityEngine.SceneManagement.SceneManager.GetActiveScene().handle || (!ReferenceEquals(batch.DelegateUser,null) && !DelegatedAccess.CanSpawn(batch.DelegateUser)))
            {
                _npcBatch = null;
                return;
            }
            // One summon per frame; expensive game spawning is never a 100-summon GUI callback.
            var i = batch.Next++;
            var right = Vector3.Cross(Vector3.up, batch.Forward);
            var width = Math.Min(batch.Count, 8);
            var side = (i % width - (width - 1) * .5f) * 1.5f;
            var row = i / width * 2f;
            var pos = batch.Origin + right * side + batch.Forward * row;
            if (batch.Placement == 0)
                pos += batch.Forward * 8f;
            else if (batch.Placement == 2)
            {
                var angle = i * Mathf.PI * 2f / batch.Count;
                var radius = Mathf.Max(8f, batch.Count / 4f);
                pos = batch.Origin + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * radius;
            }
            if (Physics.Raycast(pos + Vector3.up * 6f, Vector3.down, out var floor, 16f, LayerIndex.world.mask, QueryTriggerInteraction.Ignore))
                pos = floor.point;
            var summon = new MasterSummon
            {
                masterPrefab = batch.Entry.Master,
                position = pos + Vector3.up * .2f,
                rotation = Quaternion.LookRotation(-batch.Forward),
                ignoreTeamMemberLimit = true,
                useAmbientLevel = true,
                teamIndexOverride = batch.Team
            };
            var master = summon.Perform();
            if (master != null)
            {
                if (master.inventory != null)
                {
                    foreach (var item in batch.Loadout) master.inventory.GiveItem(item.Key, item.Value);
                    if(batch.Equipment!=EquipmentIndex.None)
                    {
                        master.inventory.SetEquipmentIndex(batch.Equipment);
                        if(!batch.NoAi)
                            foreach(var driver in master.GetComponents<AISkillDriver>())
                                if(driver!=null) driver.shouldFireEquipment=true;
                    }
                }
                Apply(master, batch.NoAi, batch.NoLoot, batch.Elite);
                Fresh.Add(new Pending { Master = master, Frames = 12, NoAi = batch.NoAi, NoLoot = batch.NoLoot, Elite = batch.Elite });
                Remember(master.gameObject);
                batch.Spawned++;
            }
            if (batch.Next >= batch.Count)
            {
                _npcBatch = null;
                Toast(Tr("Создано: ", "Spawned: ", "Invocados: ") + batch.Spawned);
            }
        }

        public static void RainBosses(int count)
        {
            if (!NetworkServer.active)
            {
                Toast(Tr("Спавн только у хоста", "Only the host can spawn", "Solo el anfitrión puede invocar"));
                return;
            }

            EnsureCatalog();
            var bosses = new List<Entry>();
            for (var i = 0; i < Catalog.Count; i++)
            {
                if (Catalog[i].Kind == NpcKind.Boss && Catalog[i].Master != null)
                    bosses.Add(Catalog[i]);
            }

            var body = HostBody();
            if (body == null)
                return;
            if (bosses.Count == 0)
            {
                Toast(Tr("В каталоге нет чемпионов", "No champions are in the catalog", "No hay campeones en el catálogo"));
                return;
            }

            count = Mathf.Clamp(count, 1, 8);
            var forward = FlatForward(body);
            var spawned = 0;
            for (var i = 0; i < count; i++)
            {
                var entry = bosses[UnityEngine.Random.Range(0, bosses.Count)];
                var angle = i * Mathf.PI * 2f / count;
                var pos = body.footPosition + new Vector3(Mathf.Cos(angle) * 12f, 0.4f, Mathf.Sin(angle) * 12f);
                var summon = new MasterSummon
                {
                    masterPrefab = entry.Master,
                    position = pos,
                    rotation = Quaternion.LookRotation(forward.sqrMagnitude > 0.01f ? -forward : Vector3.forward),
                    ignoreTeamMemberLimit = true,
                    useAmbientLevel = true,
                    teamIndexOverride = TeamIndex.Monster
                };
                var master = summon.Perform();
                if (master == null)
                    continue;
                Apply(master, false, false, 0);
                Fresh.Add(new Pending
                {
                    Master = master,
                    Frames = 12,
                    NoAi = false,
                    NoLoot = false,
                    Elite = 0
                });
                Remember(master.gameObject);
                spawned++;
            }

            Toast(Tr("Дождь боссов: ", "Boss rain: ", "Lluvia de jefes: ") + spawned);
        }

        private static void Apply(CharacterMaster master, bool noAi, bool noLoot, int elite)
        {
            if (master == null)
                return;
            if (noAi)
            {
                var ai = master.GetComponent<BaseAI>();
                if (ai != null)
                    ai.enabled = false;
                var drivers = master.GetComponents<AISkillDriver>();
                for (var i = 0; i < drivers.Length; i++)
                {
                    if (drivers[i] != null)
                        drivers[i].enabled = false;
                }

                SilenceMachines(master.gameObject);
            }

            var body = master.GetBody();
            if (body == null)
                return;
            if (noAi)
            {
                SilenceMachines(body.gameObject);
                var behaviours = body.GetComponents<MonoBehaviour>();
                for (var i = 0; i < behaviours.Length; i++)
                {
                    var behaviour = behaviours[i];
                    if (behaviour == null)
                        continue;
                    var typeName = behaviour.GetType().Name;
                    if (typeName.IndexOf("Detonate", StringComparison.Ordinal) >= 0
                        || typeName.IndexOf("Suicide", StringComparison.Ordinal) >= 0
                        || typeName.IndexOf("Explode", StringComparison.Ordinal) >= 0)
                        behaviour.enabled = false;
                }
            }

            if (elite != 0)
                FunExtras.PaintSpawned(body, elite);
            if (!noLoot)
                return;
            var rewards = body.GetComponent<DeathRewards>();
            if (rewards == null)
                return;
            rewards.goldReward = 0;
            rewards.expReward = 0;
            rewards.bossDropTable = null;
        }

        private static void SilenceMachines(GameObject owner)
        {
            var machines = owner.GetComponents<EntityStateMachine>();
            for (var i = 0; i < machines.Length; i++)
            {
                var machine = machines[i];
                if (machine == null)
                    continue;
                if (machine.customName == "AI" || machine.customName == "Weapon")
                    machine.enabled = false;
            }
        }

        private static NpcKind Classify(CharacterBody body, TeamIndex team)
        {
            if (IsSurvivor(body))
                return NpcKind.Survivor;
            if (body.isChampion)
                return NpcKind.Boss;
            var name = body.name ?? "";
            if (team == TeamIndex.Player
                || name.IndexOf("Drone", StringComparison.OrdinalIgnoreCase) >= 0
                || name.IndexOf("Turret", StringComparison.OrdinalIgnoreCase) >= 0)
                return NpcKind.Drone;
            return NpcKind.Grunt;
        }

        private static bool IsSurvivor(CharacterBody body)
        {
            var defs = SurvivorCatalog.allSurvivorDefs;
            if (defs == null || body == null)
                return false;
            var prefab = BodyCatalog.GetBodyPrefab(body.bodyIndex);
            foreach (var survivor in defs)
            {
                if (survivor != null && survivor.bodyPrefab == prefab)
                    return true;
            }

            return false;
        }

        private static TeamIndex SpawnTeam(Entry entry)
        {
            if (_allies)
                return TeamIndex.Player;
            if (entry.Team == TeamIndex.None || entry.Team == TeamIndex.Player)
                return TeamIndex.Monster;
            return entry.Team;
        }

        private static void EnsureItems()
        {
            if (!ItemCatalog.availability.available)
                return;
            if (_itemCount == ItemCatalog.itemCount && Items.Count > 0)
                return;
            Items.Clear();
            _itemCount = ItemCatalog.itemCount;
            for (var i = 0; i < ItemCatalog.itemCount; i++)
            {
                var def = ItemCatalog.GetItemDef((ItemIndex)i);
                if (def == null)
                    continue;
                var pickup = PickupCatalog.FindPickupIndex(def.itemIndex);
                if (!pickup.isValid)
                    continue;
                Items.Add(new Drop
                {
                    Name = TokenName(def.nameToken, def.name),
                    Icon = def.pickupIconSprite,
                    Tex = def.pickupIconTexture,
                    Pickup = pickup,
                    Hidden = def.hidden,
                    Tier = (int)def.tier
                });
            }

            Items.Sort((a, b) => string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase));
        }

        private static void EnsureGear()
        {
            if (!EquipmentCatalog.availability.available)
                return;
            if (_gearCount == EquipmentCatalog.equipmentCount && Gear.Count > 0)
                return;
            Gear.Clear();
            _gearCount = EquipmentCatalog.equipmentCount;
            for (var i = 0; i < EquipmentCatalog.equipmentCount; i++)
            {
                var def = EquipmentCatalog.GetEquipmentDef((EquipmentIndex)i);
                if (def == null)
                    continue;
                var pickup = PickupCatalog.FindPickupIndex(def.equipmentIndex);
                if (!pickup.isValid)
                    continue;
                Gear.Add(new Drop
                {
                    Name = TokenName(def.nameToken, def.name),
                    Icon = def.pickupIconSprite,
                    Tex = def.pickupIconTexture,
                    Pickup = pickup
                });
            }

            Gear.Sort((a, b) => string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase));
        }

        private static void EnsureProps()
        {
            if (_propsReady && Props.Count > 0)
                return;
            Props.Clear();
            var seen = new HashSet<string>();
            var cards = Resources.FindObjectsOfTypeAll<InteractableSpawnCard>();
            for (var i = 0; i < cards.Length; i++)
            {
                var card = cards[i];
                if (card == null || card.prefab == null)
                    continue;
                var raw = card.name ?? "";
                if (raw.Length == 0 || !seen.Add(raw))
                    continue;
                Props.Add(new Prop
                {
                    Name = PropName(raw),
                    Card = card,
                    Icon = PropIcon(card.prefab)
                });
            }

            Props.Sort((a, b) => string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase));
            _propsReady = Props.Count > 0;
        }

        private static void SpawnDrop(Drop drop)
        {
            if(!NetworkServer.active){var pickup=PickupCatalog.GetPickupDef(drop.Pickup);if(pickup!=null)DelegatedAccess.RequestSpawn(43,Mathf.Clamp(_count,1,5),_place,pickup.internalName);return;}
            var body = HostBody();
            if (body == null)
                return;
            var before = SceneIds<PickupDropletController>();
            var beforePickups = SceneIds<GenericPickupController>();
            var spawned = 0;
            for (var i = 0; i < _count; i++)
            {
                var pos = PlacePoint(body, i, 4f, 3.2f);
                PickupDropletController.CreatePickupDroplet(drop.Pickup, pos, Vector3.up * 6f);
                spawned++;
            }

            RememberFresh<PickupDropletController>(before);
            RememberFresh<GenericPickupController>(beforePickups);
            DropWatches.Add(new DropWatch
            {
                Droplets = before,
                Pickups = beforePickups,
                Frames = 120
            });

            Toast(Tr("Упало: ", "Dropped: ", "Caído: ") + spawned);
        }

        private static void SpawnProp(Prop prop)
        {
            if(!NetworkServer.active){if(prop.Card!=null)DelegatedAccess.RequestSpawn(44,Mathf.Clamp(_count,1,3),_place,prop.Card.name);return;}
            var body = HostBody();
            if (body == null || prop.Card == null)
                return;
            var rng = RoR2Application.rng;
            var spawned = 0;
            for (var i = 0; i < _count; i++)
            {
                var pos = PlacePoint(body, i, 7f, 1f);
                var rule = new DirectorPlacementRule
                {
                    placementMode = DirectorPlacementRule.PlacementMode.Direct,
                    position = pos
                };
                var request = new DirectorSpawnRequest(prop.Card, rule, rng);
                GameObject instance = null;
                if (DirectorCore.instance != null)
                    instance = DirectorCore.instance.TrySpawnObject(request);
                if (instance == null)
                    instance = prop.Card.DoSpawn(pos, Quaternion.identity, request).spawnedInstance;
                if (instance != null)
                {
                    Remember(instance);
                    spawned++;
                }
            }

            Toast(Tr("Поставлено: ", "Placed: ", "Puesto: ") + spawned);
        }

        private static NetworkUser _delegatedUser;
        internal static bool DelegatedSpawn(NetworkUser user,int op,int count,int options,string key)
        {
            if(!NetworkServer.active||!DelegatedAccess.CanSpawn(user)||user.GetCurrentBody()==null||string.IsNullOrEmpty(key)||options<0||options>127||count<1)return false;
            int oldCount=_count,oldNpcs=_npcCount,oldPlace=_place,oldElite=_elite;
            bool oldAllies=_allies,oldAi=_noAi,oldLoot=_noLoot,oldItems=_spawnWithItems;
            var oldUser=_delegatedUser;
            try
            {
                _delegatedUser=user;_place=options&3;_elite=(options>>2)&3;_allies=(options&16)!=0;_noAi=(options&32)!=0;_noLoot=(options&64)!=0;_spawnWithItems=false;
                if(op==42)
                {
                    if(count>12||_npcBatch!=null)return false;
                    EnsureCatalog();foreach(var entry in Catalog)if(entry.Master!=null&&entry.Master.name==key){_npcCount=count;Spawn(entry);return _npcBatch!=null;}return false;
                }
                if(op==43)
                {
                    if(count>5||options>3)return false;EnsureItems();EnsureGear();
                    foreach(var list in new[]{Items,Gear})foreach(var drop in list){var pickup=PickupCatalog.GetPickupDef(drop.Pickup);if(pickup!=null&&pickup.internalName==key){_count=count;SpawnDrop(drop);return true;}}return false;
                }
                if(op==44)
                {
                    if(count>3||options>3)return false;EnsureProps();foreach(var prop in Props)if(prop.Card!=null&&prop.Card.name==key){_count=count;SpawnProp(prop);return true;}return false;
                }
                return false;
            }
            finally{_delegatedUser=oldUser;_count=oldCount;_npcCount=oldNpcs;_place=oldPlace;_elite=oldElite;_allies=oldAllies;_noAi=oldAi;_noLoot=oldLoot;_spawnWithItems=oldItems;}
        }
        private static CharacterBody HostBody()
        {
            if(_delegatedUser!=null && NetworkServer.active)return _delegatedUser.GetCurrentBody();
            if (!NetworkServer.active)
            {
                Toast(Tr("Спавн только у хоста", "Only the host can spawn", "Solo el anfitrión puede invocar"));
                return null;
            }

            var local = LocalUserManager.GetFirstLocalUser();
            var body = local != null ? local.cachedBody : null;
            if (body == null)
                Toast(Tr("Нет тела", "No body", "No hay cuerpo"));
            return body;
        }

        private static Vector3 FlatForward(CharacterBody body)
        {
            var forward = body.inputBank != null ? body.inputBank.aimDirection : body.transform.forward;
            forward.y = 0f;
            if (forward.sqrMagnitude < 0.01f)
                forward = Vector3.forward;
            return forward.normalized;
        }

        private static Vector3 PlacePoint(CharacterBody body, int index, float distance, float lift)
        {
            var forward = FlatForward(body);
            var right = Vector3.Cross(Vector3.up, forward);
            if (_place == 1)
            {
                var side = (index - (_count - 1) * 0.5f) * 1.5f;
                return body.footPosition + right * side + Vector3.up * lift;
            }

            if (_place == 2)
            {
                var angle = _count <= 1 ? 0f : index * Mathf.PI * 2f / _count;
                return body.footPosition + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * distance + Vector3.up * lift;
            }

            if (_place == 3 && body.inputBank != null && Physics.Raycast(body.inputBank.aimOrigin, body.inputBank.aimDirection, out var hit, 150f, LayerIndex.world.mask, QueryTriggerInteraction.Ignore)) return hit.point + right * ((index - (_count - 1) * 0.5f) * 1.5f) + Vector3.up * lift;
            var spread = (index - (_count - 1) * 0.5f) * 2.6f;
            return body.footPosition + forward * distance + right * spread + Vector3.up * lift;
        }

        private static void Remember(GameObject go)
        {
            if (go != null)
                Spawned.Add(go);
        }

        private static HashSet<int> SceneIds<T>() where T : Component
        {
            var ids = new HashSet<int>();
            var found = UnityEngine.Object.FindObjectsOfType<T>();
            for (var i = 0; i < found.Length; i++)
            {
                if (found[i] != null)
                    ids.Add(found[i].GetInstanceID());
            }

            return ids;
        }

        private static void RememberNew<T>(HashSet<int> before) where T : Component
        {
            RememberFresh<T>(before);
        }

        private struct DropWatch
        {
            public HashSet<int> Droplets;
            public HashSet<int> Pickups;
            public int Frames;
        }

        private static void WatchDrops()
        {
            for (var i = DropWatches.Count - 1; i >= 0; i--)
            {
                var watch = DropWatches[i];
                if (watch.Droplets != null)
                    RememberFresh<PickupDropletController>(watch.Droplets);
                if (watch.Pickups != null)
                    RememberFresh<GenericPickupController>(watch.Pickups);
                watch.Frames--;
                if (watch.Frames <= 0)
                    DropWatches.RemoveAt(i);
                else
                    DropWatches[i] = watch;
            }
        }

        private static void RememberFresh<T>(HashSet<int> before) where T : Component
        {
            if (before == null)
                return;
            var found = UnityEngine.Object.FindObjectsOfType<T>();
            for (var i = 0; i < found.Length; i++)
            {
                var item = found[i];
                if (item == null)
                    continue;
                if (!before.Add(item.GetInstanceID()))
                    continue;
                Remember(item.gameObject);
            }
        }

        private static void DestroySpawnedObject(GameObject go)
        {
            if (go == null)
                return;
            var master = go.GetComponent<CharacterMaster>();
            if (master == null)
            {
                var asBody = go.GetComponent<CharacterBody>();
                if (asBody != null)
                    master = asBody.master;
            }

            if (master == null)
            {
                DestroyNet(go);
                return;
            }

            var extras = new List<CharacterMaster>();
            var all = UnityEngine.Object.FindObjectsOfType<CharacterMaster>();
            for (var i = 0; i < all.Length; i++)
            {
                var other = all[i];
                if (other == null || other == master)
                    continue;
                var link = other.minionOwnership;
                if (link != null && link.ownerMaster == master)
                    extras.Add(other);
            }

            for (var i = 0; i < extras.Count; i++)
                DestroyMaster(extras[i]);
            DestroyMaster(master);
        }

        private static void DestroyMaster(CharacterMaster master)
        {
            if (master == null)
                return;
            var body = master.GetBody();
            if (body != null)
                DestroyNet(body.gameObject);
            DestroyNet(master.gameObject);
        }

        private static void DestroyNet(GameObject go)
        {
            if (go == null)
                return;
            var identity = go.GetComponent<NetworkIdentity>();
            if (identity != null && NetworkServer.active)
                NetworkServer.Destroy(go);
            else
                UnityEngine.Object.Destroy(go);
        }

        private static void ClearSpawned()
        {
            if (!NetworkServer.active)
            {
                Toast(Tr("Спавн только у хоста", "Only the host can spawn", "Solo el anfitrión puede invocar"));
                return;
            }

            var removed = 0;
            for (var i = 0; i < Spawned.Count; i++)
            {
                var go = Spawned[i];
                if (go == null)
                    continue;
                removed++;
                DestroySpawnedObject(go);
            }

            Spawned.Clear();
            Fresh.Clear();
            DropWatches.Clear();
            Toast(Tr("Убрано: ", "Removed: ", "Quitado: ") + removed);
        }

        private static bool TierOn(int tier)
        {
            switch (tier)
            {
                case 0:
                    return _tWhite;
                case 1:
                    return _tGreen;
                case 2:
                    return _tRed;
                case 3:
                    return _tLunar;
                case 4:
                    return _tBoss;
                case 6:
                case 7:
                case 8:
                case 9:
                    return _tVoid;
                default:
                    return _tOther;
            }
        }

        private static void Star(string key)
        {
            LoadFavs();
            var on = Favs.Contains(key);
            var prev = GUI.backgroundColor;
            if (on)
                GUI.backgroundColor = new Color(0.9f, 0.72f, 0.25f);
            if (GUILayout.Button(new GUIContent(on ? "★" : "☆",Tr("\u0418\u0437\u0431\u0440\u0430\u043d\u043d\u043e\u0435","Favorite","Favorito")), GUILayout.Width(28f), GUILayout.Height(28f)))
            {
                if (on)
                    Favs.Remove(key);
                else
                    Favs.Add(key);
                SaveFavs();
            }

            GUI.backgroundColor = prev;
        }

        private static bool IsFav(string key)
        {
            LoadFavs();
            return Favs.Contains(key);
        }

        private static void LoadFavs()
        {
            if (_favsLoaded)
                return;
            _favsLoaded = true;
            var raw = PlayerPrefs.GetString("RoRCheatPanel.SpawnFavs", "");
            var parts = raw.Split('\n');
            for (var i = 0; i < parts.Length; i++)
            {
                if (parts[i].Length > 0)
                    Favs.Add(parts[i]);
            }
        }

        private static void SaveFavs()
        {
            var builder = new StringBuilder();
            foreach (var key in Favs)
            {
                if (builder.Length > 0)
                    builder.Append('\n');
                builder.Append(key.Replace('\n', ' '));
            }

            PlayerPrefs.SetString("RoRCheatPanel.SpawnFavs", builder.ToString());
        }

        private static GUIStyle _nameStyle;

        internal static GUIStyle NameStyle()
        {
            if (_nameStyle == null)
            {
                _nameStyle = new GUIStyle(GUI.skin.label)
                {
                    wordWrap = true,
                    alignment = TextAnchor.UpperCenter,
                    fontSize = 11
                };
            }

            return _nameStyle;
        }

        private static string PropName(string raw)
        {
            var rules = new[]
            {
                new[] { "GoldChest", "Золотой сундук", "Gold chest", "Cofre de oro" },
                new[] { "LunarChest", "Лунный сундук", "Lunar chest", "Cofre lunar" },
                new[] { "CategoryChest", "Сундук выбора", "Category chest", "Cofre de categoría" },
                new[] { "Chest2", "Большой сундук", "Large chest", "Cofre grande" },
                new[] { "EquipmentBarrel", "Бочка снаряжения", "Equipment barrel", "Barril de equipo" },
                new[] { "TripleShop", "Тройной магазин", "Triple shop", "Tienda triple" },
                new[] { "Scrapper", "Утилизатор", "Scrapper", "Reciclador" },
                new[] { "ShrineChance", "Святилище удачи", "Shrine of chance", "Santuario del azar" },
                new[] { "ShrineBlood", "Святилище крови", "Shrine of blood", "Santuario de sangre" },
                new[] { "ShrineCombat", "Святилище боя", "Shrine of combat", "Santuario de combate" },
                new[] { "ShrineBoss", "Святилище горы", "Shrine of the mountain", "Santuario de la montaña" },
                new[] { "ShrineRestack", "Святилище порядка", "Shrine of order", "Santuario del orden" },
                new[] { "ShrineCleanse", "Святилище очищения", "Shrine of cleansing", "Santuario de limpieza" },
                new[] { "ShrineHealing", "Святилище лечения", "Shrine of healing", "Santuario de curación" },
                new[] { "Casino", "Казино", "Casino", "Casino" },
                new[] { "Duplicator", "Принтер", "Printer", "Impresora" },
                new[] { "Printer", "Принтер", "Printer", "Impresora" },
                new[] { "Turret", "Турель", "Turret", "Torreta" },
                new[] { "Drone", "Дрон", "Drone", "Dron" },
                new[] { "Chest", "Сундук", "Chest", "Cofre" },
                new[] { "Barrel", "Бочка", "Barrel", "Barril" },
                new[] { "Shrine", "Святилище", "Shrine", "Santuario" }
            };
            for (var i = 0; i < rules.Length; i++)
            {
                if (raw.IndexOf(rules[i][0], StringComparison.OrdinalIgnoreCase) >= 0)
                    return Tr(rules[i][1], rules[i][2], rules[i][3]);
            }

            return CardTitle(raw);
        }

        private static Texture PropIcon(GameObject prefab)
        {
            if (prefab == null)
                return null;
            var body = prefab.GetComponentInChildren<CharacterBody>(true);
            if (body != null && body.portraitIcon != null)
                return body.portraitIcon;
            var renderers = prefab.GetComponentsInChildren<Renderer>(true);
            for (var i = 0; i < renderers.Length; i++)
            {
                var material = renderers[i] != null ? renderers[i].sharedMaterial : null;
                if (material != null && material.mainTexture != null)
                    return material.mainTexture;
            }

            return null;
        }

        private static string TokenName(string token, string fallback)
        {
            var text = Translated(token);
            if (!string.IsNullOrEmpty(text))
                return text;
            return CardTitle(fallback);
        }

        private static string CardTitle(string raw)
        {
            if (string.IsNullOrEmpty(raw))
                return "?";
            if (raw.StartsWith("isc", StringComparison.OrdinalIgnoreCase))
                raw = raw.Substring(3);
            return Spaces(raw.Replace('_', ' ')).Trim();
        }

        private static string[] SubNames(int cat)
        {
            switch (cat)
            {
                case 0:
                    return new[] { L("tab_items"), L("tab_equip"), L("tab_presets") };
                case 1:
                    return new[] { L("tab_chars"), L("tab_skills"), L("tab_ach") };
                case 2:
                    return new[] { L("tab_players"), L("tab_teams"), L("tab_stages"), L("tab_run") };
                default:
                    return null;
            }
        }

        private static void Tab(string name)
        {
            var type = Type.GetType("RoRCheatPanel.UI.Tabs." + name + ", RoRCheatPanel");
            type?.GetMethod("Draw", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static)?.Invoke(null, null);
        }

        private static int Pills(string[] names, int selected, float height)
        {
            var helpers = Type.GetType("RoRCheatPanel.UI.UiHelpers, RoRCheatPanel");
            var method = helpers != null
                ? helpers.GetMethod("DrawPills", BindingFlags.Public | BindingFlags.Static, null, new[] { typeof(string[]), typeof(int), typeof(float) }, null)
                : null;
            var result = method != null ? method.Invoke(null, new object[] { names, selected, height }) : null;
            return result is int value ? value : selected;
        }

        private static Type WindowType()
        {
            return Type.GetType("RoRCheatPanel.UI.CheatWindow, RoRCheatPanel");
        }

        private static int LocGeneration()
        {
            var loc = Type.GetType("RoRCheatPanel.Loc, RoRCheatPanel");
            var field = loc != null ? loc.GetField("Generation", BindingFlags.Public | BindingFlags.Static) : null;
            return field != null && field.GetValue(null) is int value ? value : 0;
        }

        private static string L(string key)
        {
            var loc = Type.GetType("RoRCheatPanel.Loc, RoRCheatPanel");
            var method = loc != null
                ? loc.GetMethod("T", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static, null, new[] { typeof(string) }, null)
                : null;
            var text = method != null ? method.Invoke(null, new object[] { key }) as string : null;
            return string.IsNullOrEmpty(text) ? key : text;
        }

        private static string Pretty(CharacterBody body)
        {
            var token = body.baseNameToken;
            var text = Translated(token);
            if (!Usable(text) || text == token)
                text = Spaces(TrimBody(body.name));
            return text;
        }

        private static string Translated(string token)
        {
            if (string.IsNullOrEmpty(token))
                return "";
            var util = Type.GetType("RoRCheatPanel.GameUtil, RoRCheatPanel");
            var lang = util != null
                ? util.GetMethod("Lang", BindingFlags.Public | BindingFlags.Static, null, new[] { typeof(string) }, null)
                : null;
            var text = lang != null ? lang.Invoke(null, new object[] { token }) as string : null;
            if (Usable(text) && text != token)
                return text;
            text = Language.GetString(token);
            return Usable(text) && text != token ? text : "";
        }

        private static bool Usable(string text)
        {
            if (string.IsNullOrWhiteSpace(text))
                return false;
            if (text == "???")
                return false;
            if (text.IndexOf("BODY_NAME", StringComparison.Ordinal) >= 0)
                return false;
            if (text.IndexOf("_NAME", StringComparison.Ordinal) >= 0)
                return false;
            return true;
        }

        private static string TrimBody(string name)
        {
            if (string.IsNullOrEmpty(name))
                return "";
            if (name.EndsWith("Body", StringComparison.Ordinal))
                name = name.Substring(0, name.Length - 4);
            return name.Replace('_', ' ').Trim();
        }

        private static string Spaces(string raw)
        {
            if (string.IsNullOrEmpty(raw))
                return "";
            var builder = new StringBuilder(raw.Length + 8);
            for (var i = 0; i < raw.Length; i++)
            {
                var letter = raw[i];
                if (i > 0 && char.IsUpper(letter) && char.IsLower(raw[i - 1]))
                    builder.Append(' ');
                builder.Append(letter);
            }

            return builder.ToString();
        }

        private static void Toast(string message)
        {
            var helpers = Type.GetType("RoRCheatPanel.UI.UiHelpers, RoRCheatPanel");
            helpers?.GetMethod("Toast", BindingFlags.Public | BindingFlags.Static)?.Invoke(null, new object[] { message });
        }

        private static string Tr(string ru, string en, string es)
        {
            var loc = Type.GetType("RoRCheatPanel.Loc, RoRCheatPanel");
            var current = loc?.GetField("Current", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static)?.GetValue(null);
            var lang = current != null ? current.ToString() : "Ru";
            if (lang == "En")
                return en;
            if (lang == "Es")
                return es;
            return ru;
        }
    }
}
