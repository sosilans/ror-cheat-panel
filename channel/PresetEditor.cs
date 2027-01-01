using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using Path = System.IO.Path;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using RoR2;
using UnityEngine;
namespace RoRCheatPanel.Channel
{
    internal static class PresetEditor
    {
        private const BindingFlags Flags=BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Static;
        private static readonly Type Store=Type.GetType("RoRCheatPanel.PresetStore, RoRCheatPanel");
        private static readonly Type Preset=Type.GetType("RoRCheatPanel.CheatPreset, RoRCheatPanel");
        private static readonly Type Stack=Type.GetType("RoRCheatPanel.ItemStack, RoRCheatPanel");
        private static readonly Type Helpers=Type.GetType("RoRCheatPanel.UI.UiHelpers, RoRCheatPanel");
        private static readonly Type Util=Type.GetType("RoRCheatPanel.GameUtil, RoRCheatPanel");
        private static readonly Type Tab=Type.GetType("RoRCheatPanel.UI.Tabs.PresetsTab, RoRCheatPanel");
        private static readonly MethodInfo ToastMethod=Helpers?.GetMethod("Toast",Flags,null,new[]{typeof(string)},null);
        private static readonly MethodInfo ConfirmMethod=Helpers?.GetMethod("Confirm",Flags,null,new[]{typeof(string),typeof(Action)},null);
        private static readonly Dictionary<string,int> Draft=new Dictionary<string,int>(StringComparer.Ordinal);
        private static readonly List<Action> Pending=new List<Action>();
        private static readonly ListFavorites.InventoryPages CatalogPages=new ListFavorites.InventoryPages(), InventoryPages=new ListFavorites.InventoryPages();
        private static readonly CatalogFilter EquipmentFilter=new CatalogFilter();
        private static readonly bool[] CatalogTiers={true,true,true,true,true,true,true,true,false}, InventoryTiers={true,true,true,true,true,true,true,true,true};
        private static string _name="",_sourceName="",_sourcePath="",_sourceFingerprint="",_equipment="",_search="",_stepText="1";
        private static bool _npc,_gear,_dirty; private static int _editorSection,_nextEditorSection; private static readonly Dictionary<object,string> Tips=new Dictionary<object,string>();
        private static int _step=1;
        private static string Tr(string ru,string en,string es)
        {
            var t=Type.GetType("RoRCheatPanel.Loc, RoRCheatPanel");var l=t?.GetProperty("Current",Flags)?.GetValue(null)??t?.GetField("Current",Flags)?.GetValue(null);
            return l?.ToString()=="En"?en:l?.ToString()=="Es"?es:ru;
        }
        private static void Toast(string text)=>ToastMethod?.Invoke(null,new object[]{text});
        private static FieldInfo F(object obj,string field)=>obj?.GetType().GetField(field,BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Instance);
        private static string Get(object obj,string field)=>F(obj,field)?.GetValue(obj) as string??"";
        private static readonly List<ItemDef> SortedItems=new List<ItemDef>();
        private static readonly List<EquipmentDef> SortedEquipment=new List<EquipmentDef>();
        private static readonly Dictionary<ItemIndex,string> ItemNames=new Dictionary<ItemIndex,string>();
        private static readonly Dictionary<EquipmentIndex,string> EquipmentNames=new Dictionary<EquipmentIndex,string>();
        private static string _languageKey="";
        private static int _itemCount=-1,_equipmentCount=-1;
        private static string Name(ItemDef item)=>ItemNames.TryGetValue(item.itemIndex,out var s)?s:item.name;
        private static string Name(EquipmentDef item)=>EquipmentNames.TryGetValue(item.equipmentIndex,out var s)?s:item.name;
        private static string Localized(object def,string fallback)
        {
            var name=Util?.GetMethod("DisplayName",Flags,null,new[]{def.GetType()},null)?.Invoke(null,new[]{def}) as string;
            return string.IsNullOrEmpty(name)?fallback:name;
        }
        private static void EnsureCatalog()
        {
            var lang=Tr("ru","en","es");
            if(lang==_languageKey&&_itemCount==ItemCatalog.itemCount&&_equipmentCount==EquipmentCatalog.equipmentCount)return;
            _languageKey=lang;_itemCount=ItemCatalog.itemCount;_equipmentCount=EquipmentCatalog.equipmentCount;
            SortedItems.Clear();SortedEquipment.Clear();ItemNames.Clear();EquipmentNames.Clear();Tips.Clear();
            for(int i=0;i<_itemCount;i++)
            {
                var def=ItemCatalog.GetItemDef((ItemIndex)i);if(def==null)continue;
                ItemNames[def.itemIndex]=Localized(def,def.name);SortedItems.Add(def);
            }
            for(int i=0;i<_equipmentCount;i++)
            {
                var def=EquipmentCatalog.GetEquipmentDef((EquipmentIndex)i);if(def==null)continue;
                EquipmentNames[def.equipmentIndex]=Localized(def,def.name);SortedEquipment.Add(def);
            }
            SortedItems.Sort((a,b)=>string.Compare(Name(a),Name(b),StringComparison.OrdinalIgnoreCase));
            SortedEquipment.Sort((a,b)=>string.Compare(Name(a),Name(b),StringComparison.OrdinalIgnoreCase));
        }

        private static string Tip(object obj)
        {
            if(obj==null)return "";if(Tips.TryGetValue(obj,out var cached))return cached;
            var method=Util?.GetMethod("Description",Flags,null,new[]{obj.GetType()},null);
            return Tips[obj]=method?.Invoke(null,new[]{obj}) as string??"";
        }
        internal static void Install(Harmony h)
        {
            var draw=Tab?.GetMethod("Draw",Flags);var row=Tab?.GetMethod("DrawPreset",Flags);
            if(draw==null||row==null||Store==null)throw new InvalidOperationException("Preset editor hooks unavailable");
            h.Patch(draw,transpiler:new HarmonyMethod(typeof(PresetEditor),nameof(InsertEditor)));
            h.Patch(row,transpiler:new HarmonyMethod(typeof(PresetEditor),nameof(InsertEdit)));
        }
        private static IEnumerable<CodeInstruction> InsertEditor(IEnumerable<CodeInstruction> instructions)
        {
            var target=AccessTools.Method(typeof(GUILayout),"EndScrollView",Type.EmptyTypes);
            var call=AccessTools.Method(typeof(PresetEditor),nameof(Draw));bool create=false; foreach(var ins in instructions){if(ins.opcode==OpCodes.Ldstr&&Equals(ins.operand,"create_preset"))create=true; if(create&&ins.operand is MethodInfo m&&m.DeclaringType==typeof(GUILayout)&&m.Name=="Button"&&m.GetParameters().Length==2&&m.GetParameters()[0].ParameterType==typeof(string)){ins.operand=AccessTools.Method(typeof(PresetEditor),nameof(SafeCreateButton));create=false;} RewriteLayout(ins);
                if(ins.Calls(target)){var add=new CodeInstruction(OpCodes.Call,call);add.labels.AddRange(ins.labels);ins.labels.Clear();yield return add;}
                yield return ins;
            }
        }
        private static bool SafeCreateButton(string label,GUILayoutOption[] options)
        {
            if(!GUILayout.Button(label,options))return false;
            try
            {
                var name=Tab?.GetField("_name",Flags)?.GetValue(null) as string??"";
                var folder=Store?.GetProperty("Folder",Flags)?.GetValue(null) as string;
                var clean=Store?.GetMethod("Sanitize",Flags)?.Invoke(null,new object[]{name}) as string;
                if(string.IsNullOrWhiteSpace(name)||folder==null||clean==null||File.Exists(Path.Combine(folder,clean+".xml")))
                {Toast(Tr("\u0418\u043c\u044f \u0437\u0430\u043d\u044f\u0442\u043e \u0438\u043b\u0438 \u043f\u0443\u0441\u0442\u043e. \u0412\u044b\u0431\u0435\u0440\u0438 \u0434\u0440\u0443\u0433\u043e\u0435 \u0438\u043b\u0438 Edit.","Name already exists or is empty. Choose a new name or Edit.","Nombre existente o vacio. Usa otro nombre o Edit."));return false;}
                return true;
            }catch(Exception ex){Debug.LogWarning("Preset create validation: "+ex.Message);return false;}
        }
        private static IEnumerable<CodeInstruction> InsertEdit(IEnumerable<CodeInstruction> instructions)
        {
            var target=AccessTools.Method(typeof(GUILayout),"EndHorizontal",Type.EmptyTypes);var call=AccessTools.Method(typeof(PresetEditor),nameof(EditButton));
            bool done=false;
            foreach(var ins in instructions)
            {
                RewriteLayout(ins);
                if(!done&&ins.Calls(target))
                {
                    var load=new CodeInstruction(OpCodes.Ldarg_0);load.labels.AddRange(ins.labels);ins.labels.Clear();yield return load;yield return new CodeInstruction(OpCodes.Call,call);done=true;
                }
                yield return ins;
            }
        }
        private static void RewriteLayout(CodeInstruction ins)
        {
            if(!(ins.operand is MethodInfo m)||m.DeclaringType!=typeof(GUILayout))return;
            var p=m.GetParameters();
            if(m.Name=="Label"&&p.Length==2&&p[0].ParameterType==typeof(string)&&p[1].ParameterType==typeof(GUILayoutOption[]))
                ins.operand=AccessTools.Method(typeof(PanelResize),nameof(PanelResize.WrappedLabel));
            if(m.Name=="BeginScrollView"&&p.Length==2&&p[0].ParameterType==typeof(Vector2)&&p[1].ParameterType==typeof(GUILayoutOption[]))
                ins.operand=AccessTools.Method(typeof(PanelResize),nameof(PanelResize.VerticalScroll));
        }
        private static void EditButton(object obj)
        {
            var path=Get(obj,"FilePath");var old=GUI.backgroundColor;
            if(path.Length>0&&string.Equals(path,_sourcePath,StringComparison.OrdinalIgnoreCase))GUI.backgroundColor=ThemeButtons.Active();
            if(GUILayout.Button(Tr("\u0420\u0435\u0434\u0430\u043a\u0442\u0438\u0440\u043e\u0432\u0430\u0442\u044c","Edit","Editar"),GUILayout.Width(115f),GUILayout.Height(26f)))
                Choose(()=>{Load(path);PanelSections.Open("loot-preset-editor");});
            GUI.backgroundColor=old;
        }
        private static void Choose(Action action)
        {
            if(_dirty)
            {
                if(ConfirmMethod==null){Toast(Tr("\u0421\u043d\u0430\u0447\u0430\u043b\u0430 \u0441\u043e\u0445\u0440\u0430\u043d\u0438 \u0447\u0435\u0440\u043d\u043e\u0432\u0438\u043a","Save your draft first","Guarda el borrador primero"));return;}
                ConfirmMethod.Invoke(null,new object[]{Tr("\u0421\u0431\u0440\u043e\u0441\u0438\u0442\u044c \u043d\u0435\u0441\u043e\u0445\u0440\u0430\u043d\u0451\u043d\u043d\u044b\u0435 \u043f\u0440\u0430\u0432\u043a\u0438?","Discard unsaved changes?","Descartar cambios sin guardar?"),(Action)(()=>Pending.Add(action))});
            }
            else Pending.Add(action);
        }
        private static string Fingerprint(string path)=>File.Exists(path)?File.ReadAllText(path):"";
        private static IEnumerable All()=>Store?.GetMethod("LoadAll",Flags)?.Invoke(null,null) as IEnumerable??Array.Empty<object>();
        private static void New()
        {
            Draft.Clear();_sourceName="";_sourcePath="";_sourceFingerprint="";_name="";_equipment="";_npc=false;_dirty=false;_search="";
        }
        private static void Load(string path)
        {
            foreach(var p in All())
            {
                if(!string.Equals(Get(p,"FilePath"),path,StringComparison.OrdinalIgnoreCase))continue;
                New();_sourcePath=path;_sourceName=Get(p,"Name");_sourceFingerprint=Fingerprint(path);_npc=_sourceName.StartsWith("[NPC] ",StringComparison.Ordinal);
                _name=_npc?_sourceName.Substring(6):_sourceName;_equipment=Get(p,"EquipmentId");
                foreach(var row in (IEnumerable)F(p,"Items").GetValue(p))
                {
                    var id=Get(row,"Id");if(id.Length==0||!(F(row,"Count").GetValue(row) is int n)||n<1)continue;
                    var def=Store.GetMethod("ResolveItem",Flags)?.Invoke(null,new object[]{id}) as ItemDef;
                    var key=def!=null?def.name:id;
                    Draft.TryGetValue(key,out var old);Draft[key]=old+n;
                }
                return;
            }
            Toast(Tr("\u041d\u0430\u0431\u043e\u0440 \u043d\u0435 \u043d\u0430\u0439\u0434\u0435\u043d","Preset not found","Equipo no encontrado"));
        }
        private static void Change(string key,int delta)
        {
            Pending.Add(()=>{Draft.TryGetValue(key,out var old);var n=Mathf.Clamp(old+delta,0,Math.Max(999,old));if(n==old)return;if(n==0)Draft.Remove(key);else Draft[key]=n;_dirty=true;});
        }
        private static bool Allows(ItemDef item,bool[] tiers)
        {
            if(item.hidden&&!tiers[8])return false;
            int tier=(int)item.tier;var name=item.tier.ToString();
            int slot=tier==0?0:tier==1?1:tier==2?2:tier==3?3:tier==4?4:name.StartsWith("Void",StringComparison.OrdinalIgnoreCase)?5:name.IndexOf("Food",StringComparison.OrdinalIgnoreCase)>=0?6:7;
            return tiers[slot];
        }
        private static string TierKey(bool[] tiers)=>string.Concat(Array.ConvertAll(tiers,x=>x?"1":"0"));
        private static bool Search(string title,string id)=>string.IsNullOrWhiteSpace(_search)||title.IndexOf(_search,StringComparison.OrdinalIgnoreCase)>=0||id.IndexOf(_search,StringComparison.OrdinalIgnoreCase)>=0;
        private static string SafeName(string raw)=>raw.Trim();
        private static void Save(bool update)
        {
            try
            {
                var name=SafeName(_name);if(name.Length==0||name.IndexOfAny(Path.GetInvalidFileNameChars())>=0||name.EndsWith(".")||name.StartsWith("[NPC]",StringComparison.OrdinalIgnoreCase)) {Toast(Tr("\u0412\u0432\u0435\u0434\u0438 \u043a\u043e\u0440\u0440\u0435\u043a\u0442\u043d\u043e\u0435 \u0438\u043c\u044f","Enter a valid preset name","Escribe un nombre valido"));return;}
                var stored=_npc?"[NPC] "+name:name;
                var folder=Store.GetProperty("Folder",Flags)?.GetValue(null) as string;
                var path=Path.GetFullPath(Path.Combine(folder,stored+".xml"));
                if(update)
                {
                    if(!string.Equals(path,_sourcePath,StringComparison.OrdinalIgnoreCase)||!File.Exists(path)||Fingerprint(path)!=_sourceFingerprint){Toast(Tr("\u0418\u0441\u0445\u043e\u0434\u043d\u044b\u0439 \u043d\u0430\u0431\u043e\u0440 \u0438\u0437\u043c\u0435\u043d\u0438\u043b\u0441\u044f. \u0421\u043e\u0445\u0440\u0430\u043d\u0438 \u043a\u0430\u043a \u043d\u043e\u0432\u044b\u0439.","Source changed. Save as a new preset.","El original cambio. Guarda una copia."));return;}
                    File.Copy(path,path+".pre-edit-"+DateTime.Now.ToString("yyyyMMdd-HHmmssfff")+".bak",false);
                }
                else if(File.Exists(path)){Toast(Tr("\u0418\u043c\u044f \u0443\u0436\u0435 \u0437\u0430\u043d\u044f\u0442\u043e","Name already exists","Nombre existente"));return;}
                var obj=Activator.CreateInstance(Preset,true);F(obj,"Name").SetValue(obj,stored);F(obj,"EquipmentId").SetValue(obj,_equipment);
                var list=(IList)F(obj,"Items").GetValue(obj);
                foreach(var kv in Draft){var row=Activator.CreateInstance(Stack,true);F(row,"Id").SetValue(row,kv.Key);F(row,"Count").SetValue(row,kv.Value);list.Add(row);}
                Store.GetMethod("Save",Flags).Invoke(null,new[]{obj});
                _sourcePath=Get(obj,"FilePath");_sourceName=stored;_sourceFingerprint=Fingerprint(_sourcePath);_dirty=false;
                Tab?.GetMethod("Reload",Flags)?.Invoke(null,null);
                Toast(Tr("\u041d\u0430\u0431\u043e\u0440 \u0441\u043e\u0445\u0440\u0430\u043d\u0451\u043d","Preset saved","Equipo guardado"));
            }
            catch(Exception e){Debug.LogWarning("Preset editor save: "+e.Message);Toast(Tr("\u041d\u0435 \u0443\u0434\u0430\u043b\u043e\u0441\u044c \u0441\u043e\u0445\u0440\u0430\u043d\u0438\u0442\u044c","Preset save failed","No se pudo guardar"));}
        }
        private static void Draw()
        {
            if(Event.current.type==EventType.Layout){foreach(var work in Pending)work();Pending.Clear();_editorSection=_nextEditorSection;}
            GUILayout.Space(12f);GUILayout.BeginVertical("box",GUILayout.MaxWidth(PanelResize.ContentWidth)); if(!PanelSections.Header("loot-preset-editor",Tr("\u0420\u0435\u0434\u0430\u043a\u0442\u043e\u0440 \u043d\u0430\u0431\u043e\u0440\u043e\u0432","Preset editor","Editor de equipos")+(_dirty?" *":""))){GUILayout.EndVertical();return;} EnsureCatalog();
            GUILayout.BeginHorizontal();
            GUILayout.FlexibleSpace();if(GUILayout.Button(Tr("\u041f\u0443\u0441\u0442\u043e\u0439 \u043d\u0430\u0431\u043e\u0440","New empty preset","Nuevo equipo vacio"),GUILayout.Width(180f)))Choose(New);
            GUILayout.EndHorizontal();
            if(_sourceName.Length>0)PanelResize.WrappedLabel(_sourceName);
            GUILayout.BeginHorizontal();
            _npc=GUILayout.Toggle(_npc,Tr("\u041d\u0430\u0431\u043e\u0440 NPC","NPC preset","Equipo PNJ"));
            var theme=GUI.backgroundColor;
            GUI.backgroundColor=_editorSection==0?ThemeButtons.Active():theme;
            if(GUILayout.Button(Tr("\u0412\u044b\u0431\u043e\u0440 \u043f\u0440\u0435\u0434\u043c\u0435\u0442\u043e\u0432","Item catalog","Catalogo"),GUILayout.Height(28f)))_nextEditorSection=0;
            GUI.backgroundColor=_editorSection==1?ThemeButtons.Active():theme;
            if(GUILayout.Button("Equipment Q",GUILayout.Height(28f)))_nextEditorSection=1;
            GUI.backgroundColor=_editorSection==2?ThemeButtons.Active():theme;
            if(GUILayout.Button(Tr("\u0421\u043e\u0441\u0442\u0430\u0432 \u043d\u0430\u0431\u043e\u0440\u0430","Preset inventory","Inventario del equipo")+" ("+Draft.Count+")",GUILayout.Height(28f)))_nextEditorSection=2;
            GUI.backgroundColor=theme;GUILayout.EndHorizontal();
            if(_editorSection!=2)_search=GUILayout.TextField(_search??"",GUILayout.Height(26f));
            GUILayout.BeginHorizontal();GUILayout.FlexibleSpace();
            _step=MonsterSpawn.CompactCount(_step,ref _stepText,999,10,50,"preset-editor-qty");GUILayout.EndHorizontal();
            if(_editorSection==0){MonsterSpawn.DrawNpcTiers(CatalogTiers);DrawItems(false);}
            else if(_editorSection==1)DrawEquipment();
            else
            {
                GUILayout.BeginHorizontal();PanelResize.WrappedLabel("Q: "+(_equipment.Length==0?"None":_equipment),GUILayout.Width(Mathf.Max(200,PanelResize.ContentWidth-70)));GUILayout.FlexibleSpace();
                if(GUILayout.Button("x",GUILayout.Width(28f)))Pending.Add(()=>{_equipment="";_dirty=true;});GUILayout.EndHorizontal();
                MonsterSpawn.DrawNpcTiers(InventoryTiers);DrawItems(true);
            }
            GUILayout.Space(10f);
            GUILayout.Label(Tr("\u041d\u0430\u0437\u0432\u0430\u043d\u0438\u0435 \u043d\u0430\u0431\u043e\u0440\u0430","Preset name","Nombre del equipo"));
            GUILayout.BeginHorizontal();_name=GUILayout.TextField(_name??"",GUILayout.Height(26f));
            var was=GUI.enabled;GUI.enabled=was&&_sourcePath.Length>0&&string.Equals(_sourceName,_npc?"[NPC] "+_name:_name,StringComparison.Ordinal);
            if(GUILayout.Button(Tr("\u0421\u043e\u0445\u0440\u0430\u043d\u0438\u0442\u044c \u043f\u0440\u0430\u0432\u043a\u0438","Save changes","Guardar cambios")))Pending.Add(()=>Save(true));
            GUI.enabled=was&&!string.IsNullOrWhiteSpace(_name);
            if(GUILayout.Button(Tr("\u0421\u043e\u0445\u0440\u0430\u043d\u0438\u0442\u044c \u043a\u0430\u043a \u043d\u043e\u0432\u044b\u0439","Save as new","Guardar como nuevo")))Pending.Add(()=>Save(false));
            GUI.enabled=was;
            if(GUILayout.Button(Tr("\u0421\u0431\u0440\u043e\u0441","Reset","Vaciar")))Pending.Add(()=>{Draft.Clear();_equipment="";_dirty=true;});
            GUILayout.EndHorizontal();GUILayout.EndVertical();
        }
        private static void DrawItems(bool inventory)
        {
            var rows=new List<ItemDef>();var filter=inventory?InventoryTiers:CatalogTiers;
            foreach(var def in SortedItems){if(def==null||!Allows(def,filter)||(inventory?!Draft.ContainsKey(def.name):!Search(Name(def),def.name)))continue;
                rows.Add(def);
            }

            var page=inventory?InventoryPages:CatalogPages;
            ListFavorites.Metrics(out int cols,out float width);cols=Mathf.Clamp(Mathf.FloorToInt(PanelResize.ContentWidth/112f),3,14);width=Mathf.Floor(PanelResize.ContentWidth/cols)-10;int size=cols*4;
            ListFavorites.PageRange(rows.Count,size,page,(inventory?"":_search)+"|"+TierKey(filter),out var start,out var end);
            for(int row=start;row<end;row+=cols)
            {
                GUILayout.BeginHorizontal();GUILayout.FlexibleSpace();
                for(int i=row;i<Math.Min(row+cols,end);i++)
                {
                    var def=rows[i];Draft.TryGetValue(def.name,out var qty);var tip=Tip(def);
                    GUILayout.BeginVertical(GUILayout.Width(width));
                    GUILayout.BeginHorizontal();GUILayout.FlexibleSpace();
                    MonsterSpawn.DrawPortrait(def.pickupIconTexture,def.pickupIconSprite,"ITM");GUI.Label(GUILayoutUtility.GetLastRect(),new GUIContent("",tip));
                    GUILayout.FlexibleSpace();GUILayout.EndHorizontal();
                    GUILayout.Label(new GUIContent(Name(def),tip),MonsterSpawn.NameStyle(),GUILayout.Width(width-8f),GUILayout.Height(32f));
                    GUILayout.BeginHorizontal();GUILayout.FlexibleSpace();
                    if(GUILayout.Button("-",GUILayout.Width(22f),GUILayout.Height(22f)))Change(def.name,-_step);
                    GUILayout.Label("x"+qty,GUILayout.Width(29f),GUILayout.Height(22f));
                    if(GUILayout.Button("+",GUILayout.Width(22f),GUILayout.Height(22f)))Change(def.name,_step);
                    GUILayout.FlexibleSpace();GUILayout.EndHorizontal();GUILayout.EndVertical();MonsterSpawn.Frame(GUILayoutUtility.GetLastRect());
                }
                for(int i=Math.Min(row+cols,end);i<row+cols;i++)GUILayout.Space(width+4f);
                GUILayout.FlexibleSpace();GUILayout.EndHorizontal();
            }
            ListFavorites.DrawPageControls(rows.Count,size,page,false);
        }
        private static void DrawEquipment()
        {
            var filter=EquipmentFilter.Current;var rows=new List<EquipmentDef>();
            foreach(var def in SortedEquipment){if(def!=null&&EquipmentFilter.AllowsEquipment(def)&&Search(Name(def),def.name))rows.Add(def);}

            ListFavorites.Metrics(out int cols,out float width);cols=Mathf.Clamp(Mathf.FloorToInt(PanelResize.ContentWidth/112f),3,14);width=Mathf.Floor(PanelResize.ContentWidth/cols)-10;int size=cols*4;
            ListFavorites.PageRange(rows.Count,size,CatalogPages,_search+"|eq|"+filter,out var start,out var end);EquipmentFilter.DrawEquipment();
            for(int row=start;row<end;row+=cols)
            {
                GUILayout.BeginHorizontal();GUILayout.FlexibleSpace();
                for(int i=row;i<Math.Min(row+cols,end);i++)
                {
                    var def=rows[i];var tip=Tip(def);
                    GUILayout.BeginVertical(GUILayout.Width(width));GUILayout.BeginHorizontal();GUILayout.FlexibleSpace();
                    MonsterSpawn.DrawPortrait(def.pickupIconTexture,def.pickupIconSprite,"Q");GUI.Label(GUILayoutUtility.GetLastRect(),new GUIContent("",tip));GUILayout.FlexibleSpace();GUILayout.EndHorizontal();
                    GUILayout.Label(new GUIContent(Name(def),tip),MonsterSpawn.NameStyle(),GUILayout.Width(width-8f),GUILayout.Height(32f));
                    var old=GUI.backgroundColor;if(_equipment==def.name)GUI.backgroundColor=ThemeButtons.Active();
                    if(GUILayout.Button(_equipment==def.name?Tr("\u0412\u044b\u0431\u0440\u0430\u043d\u043e","Selected","Elegido"):Tr("\u0412\u044b\u0431\u0440\u0430\u0442\u044c","Select","Elegir"),GUILayout.Width(width-8f),GUILayout.Height(22f)))Pending.Add(()=>{_equipment=_equipment==def.name?"":def.name;_dirty=true;});
                    GUI.backgroundColor=old;GUILayout.EndVertical();MonsterSpawn.Frame(GUILayoutUtility.GetLastRect());
                }
                for(int i=Math.Min(row+cols,end);i<row+cols;i++)GUILayout.Space(width+4f);
                GUILayout.FlexibleSpace();GUILayout.EndHorizontal();
            }
            ListFavorites.DrawPageControls(rows.Count,size,CatalogPages,false);
        }
    }
}