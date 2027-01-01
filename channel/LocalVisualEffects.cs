using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using RoR2;
using UnityEngine;

namespace RoRCheatPanel.Channel
{
    internal static class LocalVisualEffects
    {
        private static readonly BindingFlags Flags=BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Static;
        private static readonly Type Runtime=Type.GetType("RoRCheatPanel.CheatRuntime, RoRCheatPanel");
        private static readonly FieldInfo BodyScale=Runtime?.GetField("BodyScale",Flags);
        private static readonly FieldInfo LowGravity=Runtime?.GetField("LowGravity",Flags);
        private static readonly FieldInfo Noclip=Runtime?.GetField("Noclip",Flags);
        private static readonly MethodInfo TargetMethod=Type.GetType("RoRCheatPanel.GameUtil, RoRCheatPanel")?.GetMethod("Targets",Flags);
        private static readonly Dictionary<NetworkUser,float> Scales=new Dictionary<NetworkUser,float>();
        private static Run _scaleRun;
        private static readonly Dictionary<Transform,Vector3> Saved=new Dictionary<Transform,Vector3>();
        private static readonly HashSet<Transform> Current=new HashSet<Transform>();
        private static readonly List<Transform> Stale=new List<Transform>();
        private static CharacterMotor _motor;
        private static float _oldGravity;

        internal static void Install(Harmony harmony)
        {
            var scale=Runtime?.GetMethod("ApplyBodyScale",Flags);
            var gravity=Runtime?.GetMethod("ApplyLowGravity",Flags);
            if(scale!=null) harmony.Patch(scale,prefix:new HarmonyMethod(typeof(LocalVisualEffects),nameof(Scale)));
            if(gravity!=null) harmony.Patch(gravity,prefix:new HarmonyMethod(typeof(LocalVisualEffects),nameof(Gravity)));
        }

        private static void EnsureScaleRun()
        {
            if(!ReferenceEquals(_scaleRun, Run.instance))
            {
                Scales.Clear();
                _scaleRun=Run.instance;
            }
        }

        internal static float SelectedScale()
        {
            EnsureScaleRun();
            var users=PlayerEffects.Selected();
            return users.Count>0&&Scales.TryGetValue(users[0],out var scale)?scale:1f;
        }

        internal static void SetSelectedScale(float scale)
        {
            EnsureScaleRun();
            foreach(var u in PlayerEffects.Selected())
            {
                if(Mathf.Abs(scale-1f)<0.001f) Scales.Remove(u);
                else Scales[u]=Mathf.Clamp(scale,0.2f,8f);
            }
        }

        private static bool Scale()
        {
            EnsureScaleRun();
            Current.Clear();
            foreach(var pair in Scales)
            {
                var body=pair.Key!=null?pair.Key.GetCurrentBody():null;
                var model=body!=null&&body.modelLocator!=null?body.modelLocator.modelTransform:null;
                if(model==null||!Current.Add(model)) continue;
                if(!Saved.TryGetValue(model,out var original)) Saved[model]=original=model.localScale;
                model.localScale=original*pair.Value;
            }
            Stale.Clear();
            foreach(var pair in Saved)
                if(pair.Key==null || !Current.Contains(pair.Key)) Stale.Add(pair.Key);
            foreach(var key in Stale)
            {
                if(key!=null) key.localScale=Saved[key];
                Saved.Remove(key);
            }
            return false;
        }

        private static bool Gravity()
        {
            var on=LowGravity?.GetValue(null) is bool l&&l;
            var noclip=Noclip?.GetValue(null) is bool n&&n;
            var local=LocalUserManager.GetFirstLocalUser();
            var body=local!=null?local.cachedBody:null;
            if(body==null && local?.currentNetworkUser!=null) body=local.currentNetworkUser.GetCurrentBody();
            var motor=on&&!noclip&&body!=null?body.characterMotor:null;
            if(motor!=_motor)
            {
                if(_motor!=null) _motor.gravityScale=_oldGravity;
                _motor=motor;
                if(motor!=null) _oldGravity=motor.gravityScale;
            }
            if(_motor!=null) _motor.gravityScale=0.60f*Mathf.Max(0.05f,_oldGravity);
            return false;
        }
    }
}