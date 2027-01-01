using System;
using RoR2;
using UnityEngine;
namespace RoRCheatPanel.Channel
{
    internal sealed class CatalogFilter
    {
        private int _current;
        private int _pending;
        internal int Current {get {if(Event.current!=null&&Event.current.type==EventType.Layout)_current=_pending;return _current;}}
        internal void Draw(string[] labels)
        {
            GUILayout.BeginHorizontal();
            for(int i=0;i<labels.Length;i++)
            {
                var old=GUI.backgroundColor;
                if(_current==i)GUI.backgroundColor=ThemeButtons.Active();
                if(GUILayout.Button(labels[i],GUILayout.Height(26f)))_pending=i;
                GUI.backgroundColor=old;
            }
            GUILayout.EndHorizontal();
        }
        private static string Tr(string ru,string en,string es)
        {
            var type=Type.GetType("RoRCheatPanel.Loc, RoRCheatPanel");
            var flags=System.Reflection.BindingFlags.Public|System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Static;
            var value=type?.GetProperty("Current",flags)?.GetValue(null)??type?.GetField("Current",flags)?.GetValue(null);
            return value?.ToString()=="En"?en:value?.ToString()=="Es"?es:ru;
        }
        internal void DrawEquipment()=>Draw(new[]{Tr("\u0412\u0441\u0435","All","Todo"),Tr("\u041e\u0431\u044b\u0447\u043d\u043e\u0435","Normal","Normal"),Tr("\u041b\u0443\u043d\u043d\u043e\u0435","Lunar","Lunar"),Tr("\u041e\u0441\u043e\u0431\u043e\u0435","Special","Especial"),Tr("\u0411\u0435\u0437 \u0438\u043a\u043e\u043d\u043a\u0438","No icon","Sin icono")});
        internal bool AllowsEquipment(EquipmentDef def)
        {
            if(def==null)return false;
            switch(_current)
            {
                case 1:return def.canDrop&&!def.isLunar;
                case 2:return def.isLunar;
                case 3:return !def.canDrop&&!def.isLunar;
                case 4:return def.pickupIconSprite==null&&def.pickupIconTexture==null;
                default:return true;
            }
        }
        internal void DrawObjects()=>Draw(new[]{Tr("\u0412\u0441\u0435","All","Todo"),Tr("\u041b\u0443\u0442","Loot","Botin"),Tr("\u0414\u0440\u043e\u043d\u044b","Drones","Drones"),Tr("\u0421\u0432\u044f\u0442\u0438\u043b\u0438\u0449\u0430","Shrines","Altares"),Tr("\u041f\u043e\u0440\u0442\u0430\u043b\u044b / \u0441\u043f\u0430\u0443\u043d","Portals / spawn","Portales / aparicion"),Tr("\u0414\u0440\u0443\u0433\u043e\u0435","Other","Otros"),Tr("\u0411\u0435\u0437 \u0438\u043a\u043e\u043d\u043a\u0438","No icon","Sin icono")});
        internal bool AllowsObject(string raw,bool noIcon)
        {
            if(_current==0)return true;
            if(_current==6)return noIcon;
            var name=(raw??"").ToLowerInvariant();
            bool Has(params string[] tokens){foreach(var token in tokens)if(name.Contains(token))return true;return false;}
            int group=Has("drone","turret","robot")?2:Has("shrine","altar")?3:Has("chest","barrel","lockbox","printer","duplicator","scrapper","shop","multishop","cauldron","sale","cache","terminal")?1:Has("portal","teleporter","spawn","exit","gateway","stage")?4:5;
            return _current==group;
        }
    }
}