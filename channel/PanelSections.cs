using System.Collections.Generic;
using UnityEngine;
namespace RoRCheatPanel.Channel
{
    internal static class PanelSections
    {
        private static readonly Dictionary<string,bool> Values=new Dictionary<string,bool>(),Pending=new Dictionary<string,bool>();
        internal static bool Header(string key,string title,bool defaultOpen=false)
        {
            if(Event.current.type==EventType.Layout&&Pending.TryGetValue(key,out var next)){Values[key]=next;Pending.Remove(key);}
            if(!Values.TryGetValue(key,out var open))Values[key]=open=defaultOpen;
            var old=GUI.backgroundColor;if(open)GUI.backgroundColor=ThemeButtons.Active();
            if(GUILayout.Button((open?"\u25be  ":"\u25b8  ")+title,GUILayout.Height(30f)))Pending[key]=!open;
            GUI.backgroundColor=old;return open;
        }
        internal static void Open(string key){if(Event.current!=null&&Event.current.type==EventType.Layout){Values[key]=true;Pending.Remove(key);}else Pending[key]=true;}
    }
}