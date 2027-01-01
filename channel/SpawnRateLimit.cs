using System.Collections.Generic;
using UnityEngine;
namespace RoRCheatPanel.Channel
{
    internal sealed class SpawnRateLimit
    {
        private readonly Queue<float> times=new Queue<float>();
        internal void Clear()=>times.Clear();
        internal int Count
        {
            get{float cutoff=Time.unscaledTime-10f;while(times.Count>0&&times.Peek()<=cutoff)times.Dequeue();return times.Count;}
        }
        internal bool Allows(int max)=>Count<max;
        internal void Record()=>times.Enqueue(Time.unscaledTime);
        internal static int DrawNumber(string label,int value,ref string input)
        {
            GUILayout.BeginHorizontal();GUILayout.Label(label,GUILayout.MinWidth(165f));
            string next=GUILayout.TextField(input??value.ToString(),3,GUILayout.Width(64f),GUILayout.Height(26f));
            if(next!=input){input=next;if(int.TryParse(input,out int n)){value=Mathf.Clamp(n,1,100);if(n!=value)input=value.ToString();}}
            if(GUILayout.Button("-",GUILayout.Width(34),GUILayout.Height(26))){value=Mathf.Max(1,value-5);input=value.ToString();}
            if(GUILayout.Button("+",GUILayout.Width(34),GUILayout.Height(26))){value=Mathf.Min(100,value+5);input=value.ToString();}
            GUILayout.FlexibleSpace();GUILayout.EndHorizontal();return value;
        }
    }
}