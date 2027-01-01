using System;
using System.Collections.Generic;
using System.Reflection;
using BepInEx.Configuration;
using RoR2;
using UnityEngine;
using UnityEngine.Networking;

namespace RoRCheatPanel.Channel
{
    internal static class QuickHotkeys
    {
        internal static readonly string[] Keys={"QuickKillMonsters","QuickNpc","QuickPickup","QuickTeleporter","QuickPauseSpawn","QuickWar","QuickPods","QuickItemRain"};
        private static readonly string[][] Labels={
            new[]{"Убить монстров","Kill monsters","Eliminar monstruos"},
            new[]{"Выбранный NPC в прицел","Selected NPC at aim","Invocar PNJ seleccionado en la mira"},
            new[]{"Выбранный предмет в прицел","Selected pickup at aim","Soltar objeto seleccionado en la mira"},
            new[]{"Следующее действие телепорта","Advance teleporter","Avanzar teletransportador"},
            new[]{"Пауза автоспавна","Toggle auto-spawn","Pausar/reanudar apariciones"},
            new[]{"War вкл/выкл","Toggle War","Alternar guerra"},
            new[]{"Дождь капсул","Pod rain","Lluvia de cápsulas"},
            new[]{"Дождь предметов в прицел","Item rain at aim","Lluvia de objetos en la mira"}
        };
        private static readonly Dictionary<string,ConfigEntry<KeyboardShortcut>> bindings=new Dictionary<string,ConfigEntry<KeyboardShortcut>>();
        private static ConfigEntry<int> rainCount;
        internal static void Bind(ConfigFile config)
        {
            foreach(var key in Keys)bindings[key]=config.Bind("Optional hotkeys",key,new KeyboardShortcut(KeyCode.None),"Optional host-only shortcut; unassigned by default.");
            rainCount=config.Bind("Optional hotkeys","RainCount",12,new ConfigDescription("Number of items per aimed rain.",new AcceptableValueRange<int>(1,40)));
        }
        internal static string Label(int i)=>T(Labels[i][0],Labels[i][1],Labels[i][2]);
        internal static object Entry(string name)=>bindings.TryGetValue(name,out var entry)?entry:null;
        internal static int RainCount=>rainCount==null?12:Mathf.Clamp(rainCount.Value,1,40);
        internal static void DrawSettings()
        {
            if(rainCount==null)return;
            GUILayout.BeginHorizontal();
            GUILayout.Label(T("Предметов за дождь","Items per rain","Objetos por lluvia")+": "+RainCount);
            foreach(int n in new[]{1,5,12,20,40})if(GUILayout.Toggle(RainCount==n,n.ToString(),GUI.skin.button,GUILayout.Width(40)))rainCount.Value=n;
            GUILayout.EndHorizontal();
        }
        private static string T(string ru,string en,string es)=>StageEffects.Tr(ru,en,es);
        internal static void Toast(string s)
        {
            Type.GetType("RoRCheatPanel.UI.UiHelpers, RoRCheatPanel")?.GetMethod("Toast",BindingFlags.Static|BindingFlags.Public|BindingFlags.NonPublic,null,new[]{typeof(string)},null)?.Invoke(null,new object[]{s});
        }
        private static readonly Type Util=Type.GetType("RoRCheatPanel.GameUtil, RoRCheatPanel");
        private static void Call(string name,params object[] args)=>Util?.GetMethod(name,BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Static)?.Invoke(null,args);
        // Suppress when editing text in the Unity UI, including the chat input.
        private static bool Typing()
        {
            var system=Type.GetType("UnityEngine.EventSystems.EventSystem, UnityEngine.UI");
            var current=system?.GetProperty("current",BindingFlags.Public|BindingFlags.Static)?.GetValue(null);
            if(current==null)return false;
            var selected=system?.GetProperty("currentSelectedGameObject")?.GetValue(current) as GameObject;
            return selected && (selected.GetComponent("InputField") || selected.GetComponent("TMP_InputField"));
        }
        private static float next;
        internal static void Tick()
        {
            if(!NetworkServer.active || !Run.instance || ChannelPlugin.WindowOpened() || PanelChrome.Capturing || Time.frameCount<=PanelChrome.LastCaptureFrame+1 || !Application.isFocused || Time.unscaledTime<next || SceneExitController.isRunning)return;
            var local=LocalUserManager.GetFirstLocalUser();var body=local!=null?local.cachedBody:null;
            if(!body||!body.healthComponent||!body.healthComponent.alive||Time.timeScale<=0f)return;
            for(int i=0;i<Keys.Length;i++)
            {
                if(!bindings.TryGetValue(Keys[i],out var e)||e.Value.MainKey==KeyCode.None||!e.Value.IsDown())continue;
                try
                {
                    if(Typing())return;
                    next=Time.unscaledTime+.20f;
                    switch(i)
                    {
                        case 0: Call("KillTeam",TeamIndex.Monster);break;
                        case 1: MonsterSpawn.QuickNpc();break;
                        case 2: MonsterSpawn.QuickPickup();break;
                        case 3: AdvanceTeleporter(body);break;
                        case 4: NoEnemySpawn.QuickToggle();break;
                        case 5: WarMode.QuickToggle();break;
                        case 6: PodRain.QuickStart();break;
                        case 7: MonsterSpawn.QuickRain(RainCount);break;
                    }
                }
                catch(Exception ex){Debug.LogWarning("[RoRQuickHotkeys] "+ex);}
                return;
            }
        }
        private static void AdvanceTeleporter(CharacterBody body)
        {
            var tp=TeleporterInteraction.instance;
            if(!tp){Toast(T("Телепорта нет","No teleporter","Sin teletransportador"));return;}
            if(tp.isIdle){Call("ActivateTeleporter");return;}
            if(tp.isCharging){Call("ChargeTeleporter");return;}
            if(tp.isCharged)
            {
                var interactor=body.GetComponent<Interactor>();
                if(interactor)tp.OnInteractionBegin(interactor);
            }
        }
    }
}