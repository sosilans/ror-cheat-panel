using System;
using System.IO;
using System.Runtime.InteropServices;
using UnityEngine;
namespace RoRCheatPanel.Channel
{
    internal static class PanelClick
    {
        private const string Pref="SilansRoR.PanelClicks";
        private static int _enabled=-1;
        private static float _last=-100;
        private static AudioSource _source;
        private static AudioClip _clip;
        private static GCHandle _wave;
        private static bool _failed;
        [DllImport("winmm.dll",EntryPoint="PlaySoundW",SetLastError=false)]
        private static extern bool PlaySound(IntPtr sound,IntPtr module,uint flags);
        internal static bool Enabled {get{if(_enabled<0)_enabled=PlayerPrefs.GetInt(Pref,1);return _enabled!=0;}}
        internal static void Toggle(){_enabled=Enabled?0:1;PlayerPrefs.SetInt(Pref,_enabled);PlayerPrefs.Save();}
        private static float[] Samples()
        {
            const int rate=44100;var a=new float[(int)(rate*.072)];var rng=new System.Random(83);
            float low=0,prior=0;
            for(int i=0;i<a.Length;i++)
            {
                double t=i/(double)rate;
                float n=(float)(rng.NextDouble()*2-1);
                low=.65f*low+.35f*n;float click=low-prior;prior=low;
                double hit=Math.Min(1,t/.0005)*Math.Exp(-t*580);
                double rebound=t<.018?0:Math.Min(1,(t-.018)/.0007)*Math.Exp(-(t-.018)*620);
                double thock=Math.Min(1,t/.0012)*Math.Exp(-t*200);
                double body=(.16*Math.Sin(2*Math.PI*165*t)+.10*Math.Sin(2*Math.PI*305*t))*thock;
                a[i]=(float)(.62*click*hit+.37*n*hit+body+.18*click*rebound);
            }
            return a;
        }
        internal static void Play()
        {
            if(!Enabled||_failed||Time.unscaledTime-_last<.045f)return;
            _last=Time.unscaledTime;
            try
            {
                // Unity audio when available. A quiet in-memory one-shot on Windows
                // also works for installations using only the game's Wwise listener.
                if(Environment.OSVersion.Platform!=PlatformID.Win32NT && UnityEngine.Object.FindObjectOfType<AudioListener>()!=null)
                {
                    if(_source==null){var g=new GameObject("Silans Panel Click");UnityEngine.Object.DontDestroyOnLoad(g);_source=g.AddComponent<AudioSource>();_source.playOnAwake=false;_source.spatialBlend=0;_source.volume=.42f;}
                    if(_clip==null){var a=Samples();_clip=AudioClip.Create("Silans soft click",a.Length,1,44100,false);_clip.SetData(a,0);}
                    _source.PlayOneShot(_clip);return;
                }
                if(Environment.OSVersion.Platform!=PlatformID.Win32NT)return;
                if(!_wave.IsAllocated)
                {
                    var a=Samples();
                    using(var ms=new MemoryStream())using(var w=new BinaryWriter(ms))
                    {
                        w.Write(new byte[]{82,73,70,70});w.Write(36+a.Length*2);w.Write(new byte[]{87,65,86,69,102,109,116,32});w.Write(16);w.Write((short)1);w.Write((short)1);w.Write(44100);w.Write(88200);w.Write((short)2);w.Write((short)16);w.Write(new byte[]{100,97,116,97});w.Write(a.Length*2);
                        foreach(var sample in a)w.Write((short)(Mathf.Clamp(sample*.9f,-1,1)*32767));
                        _wave=GCHandle.Alloc(ms.ToArray(),GCHandleType.Pinned);
                    }
                }
                if(!PlaySound(_wave.AddrOfPinnedObject(),IntPtr.Zero,0x0004|0x0001|0x0002)) Debug.LogWarning("[RoRCheatPanel.Channel] button sound playback unavailable");
            }
            catch(Exception ex){_failed=true;Debug.LogWarning("[RoRCheatPanel.Channel] button sound: "+ex.Message);}
        }
        internal static void DrawSetting()
        {
            var loc=Type.GetType("RoRCheatPanel.Loc, RoRCheatPanel");
            var flags=System.Reflection.BindingFlags.Static|System.Reflection.BindingFlags.Public|System.Reflection.BindingFlags.NonPublic;
            var lang=(loc?.GetProperty("Current",flags)?.GetValue(null)??loc?.GetField("Current",flags)?.GetValue(null))?.ToString();
            var label=lang=="En"?"Button sounds":lang=="Es"?"Sonido de botones":"\u0417\u0432\u0443\u043a \u043a\u043d\u043e\u043f\u043e\u043a";
            var previous=GUI.backgroundColor;if(Enabled)GUI.backgroundColor=ThemeButtons.Active();
            if(GUILayout.Button(label,GUILayout.Width(180f),GUILayout.Height(28f)))Toggle();
            GUI.backgroundColor=previous;
        }
    }
}