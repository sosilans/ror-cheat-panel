using System;
using System.Collections;
using System.Collections.Generic;
using RoR2;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.SceneManagement;

namespace RoRCheatPanel.Channel
{
    internal static class PodRain
    {
        private const int Limit=20;
        private static readonly List<GameObject> Pods=new List<GameObject>();
        private static readonly BepInEx.Logging.ManualLogSource Log=BepInEx.Logging.Logger.CreateLogSource("RoRPodRain");
        private static bool busy, limited=true;
        private static int count=3,scene=-1;
        private static Run activeRun;
        private static float nextTrim;
        private static void Sync()
        {
            int next=SceneManager.GetActiveScene().handle;
            if(activeRun!=Run.instance){limited=true;activeRun=Run.instance;nextTrim=0;}
            if(scene!=next || !Run.instance){scene=next;busy=false;Pods.Clear();}
            Pods.RemoveAll(p=>!p);
        }
        // Touch only the oldest pods that this action created, never the starting pod or a passenger.
        private static int TrimTo(int target)
        {
            int removed=0;
            for(int i=0;Pods.Count>target && i<Pods.Count;)
            {
                var pod=Pods[i];
                if(!StageCleanup.IsEmptyPod(pod)){i++;continue;}
                NetworkServer.Destroy(pod);
                Pods.RemoveAt(i);removed++;
            }
            if(removed>0)Log.LogInfo("Recycled "+removed+" empty pods; remaining "+Pods.Count);
            return removed;
        }
        internal static void Tick()
        {
            if(!NetworkServer.active || !Run.instance)return;
            if(Time.unscaledTime<nextTrim)return;
            nextTrim=Time.unscaledTime+.5f;
            Sync();
            if(limited&&Pods.Count>Limit)TrimTo(Limit);
        }
        internal static void Draw(Func<string,string,string,string> tr,Action<string> toast)
        {
            Sync();
            GUILayout.BeginVertical(GUI.skin.box);
            GUILayout.Label(tr("Дождь капсул","Pod rain","Lluvia de cápsulas"));
            GUILayout.Label(tr("Пустые капсулы приземляются в точке прицела.","Empty pods land where you aim.","Las cápsulas vacías aterrizan donde apuntas."));
            bool enabled=GUI.enabled;
            GUI.enabled=enabled&&NetworkServer.active&&Run.instance;
            bool option=GUILayout.Toggle(limited,tr("Лимит 20 (старые капсулы заменяются)","Limit 20 (replace oldest pods)","Límite de 20 (reemplazar las más antiguas)"));
            if(option!=limited)
            {
                limited=option;
                if(limited)
                {
                    int n=TrimTo(Limit);
                    toast(tr("Лимит капсул включён. Удалено: ","Pod limit enabled. Removed: ","Límite activado. Eliminadas: ")+n);
                }
                else toast(tr("Лимит капсул выключен","Pod limit disabled","Límite de cápsulas desactivado"));
            }
            if(!limited)GUILayout.Label(tr("Без лимита: большое число капсул может снизить FPS.","Unlimited: many pods may reduce FPS.","Sin límite: demasiadas cápsulas pueden reducir los FPS."));
            GUILayout.BeginHorizontal();
            foreach(int n in new[]{1,2,3,5})
                if(GUILayout.Toggle(count==n,n.ToString(),GUI.skin.button,GUILayout.Width(46)))count=n;
            GUI.enabled=enabled && NetworkServer.active && Run.instance && !busy;
            if(GUILayout.Button(tr("Вызвать капсулы","Call pods","Invocar cápsulas"),GUILayout.Height(28)))Start(tr,toast);
            GUI.enabled=enabled;
            GUILayout.EndHorizontal();
            GUILayout.Label(tr("Капсулы: ","Pods: ","Cápsulas: ")+Pods.Count+(limited?"/"+Limit:" / ∞")+(busy?" ...":""));
            GUILayout.EndVertical();
        }
        internal static void QuickStart(){Sync();Start(StageEffects.Tr,QuickHotkeys.Toast);}
        private static bool TerrainHit(Ray ray,float distance,out RaycastHit hit)
        {
            var hits=Physics.RaycastAll(ray,distance,LayerIndex.world.mask,QueryTriggerInteraction.Ignore);
            Array.Sort(hits,(a,b)=>a.distance.CompareTo(b.distance));
            foreach(var h in hits)
            {
                if(!h.collider||h.collider.GetComponentInParent<SurvivorPodController>())continue;
                hit=h;return true;
            }
            hit=default;return false;
        }
        private static bool TryGround(Vector3 point,List<Vector3> positions,SurvivorPodController[] present,out Vector3 spot)
        {
            spot=Vector3.zero;
            if(!TerrainHit(new Ray(point+Vector3.up*8f,Vector3.down),20f,out var ground)||ground.normal.y<=.5f)return false;
            spot=ground.point+Vector3.up*.05f;
            foreach(var p in positions)if((p-spot).sqrMagnitude<9f)return false;
            foreach(var p in present)if(p&&(p.transform.position-spot).sqrMagnitude<9f)return false;
            return true;
        }
        private static void Start(Func<string,string,string,string> tr,Action<string> toast)
        {
            var local=LocalUserManager.GetFirstLocalUser();var body=local!=null?local.cachedBody:null;
            if(!NetworkServer.active || !Run.instance || !body || !body.inputBank)return;
            if(busy){toast(tr("Дождь капсул уже идёт","Pod rain already in progress","Ya están llegando cápsulas"));return;}
            if(limited&&Pods.Count>=Limit&&!Pods.Exists(StageCleanup.IsEmptyPod))
            {toast(tr("Лимит: дождись посадки капсул или освободи занятые","Limit reached: wait for landing or free occupied pods","Límite alcanzado: espera el aterrizaje o libera las cápsulas ocupadas"));return;}
            var ray=body.inputBank.GetAimRay();
            if(!TerrainHit(ray,150f,out var hit))
            {toast(tr("Наведи прицел на землю","Aim at the ground","Apunta al suelo"));return;}
            var commando=BodyCatalog.GetBodyPrefab(BodyCatalog.FindBodyIndex("CommandoBody"));
            var prefab=commando?commando.GetComponent<CharacterBody>()?.preferredPodPrefab:null;
            if(!prefab || !prefab.GetComponent<SurvivorPodController>() || !prefab.GetComponent<NetworkIdentity>() || !prefab.GetComponent<VehicleSeat>())
            {toast(tr("Капсула недоступна","Pod prefab unavailable","Cápsula no disponible"));return;}
            var positions=new List<Vector3>();
            var present=UnityEngine.Object.FindObjectsOfType<SurvivorPodController>();
            int amount=count;
            if(amount==1&&TryGround(hit.point,positions,present,out var center))positions.Add(center);
            // Search outward for ground around the aim point, without stacking into previously landed pods.
            for(int ring=1;ring<=5&&positions.Count<amount;ring++)
            {
                int samples=Math.Max(8,ring*8);
                for(int i=0;i<samples&&positions.Count<amount;i++)
                {
                    float angle=i*2f*Mathf.PI/samples;
                    var point=hit.point+new Vector3(Mathf.Cos(angle),0f,Mathf.Sin(angle))*ring*3.5f;
                    if(TryGround(point,positions,present,out var spot))positions.Add(spot);
                }
            }
            if(positions.Count==0){toast(tr("Нет свободной подходящей поверхности","No suitable free landing surface","No hay superficie libre adecuada"));return;}
            busy=true;var run=Run.instance;int stage=scene;
            run.StartCoroutine(Spawn(run,stage,prefab,positions,tr,toast));
            toast(tr("Капсулы в пути: ","Pods inbound: ","Cápsulas en camino: ")+positions.Count);
        }
        private static IEnumerator Spawn(Run run,int stage,GameObject prefab,List<Vector3> positions,Func<string,string,string,string> tr,Action<string> toast)
        {
            try
            {
                foreach(var point in positions)
                {
                    if(!NetworkServer.active || Run.instance!=run || SceneManager.GetActiveScene().handle!=stage) yield break;
                    Pods.RemoveAll(p=>!p);
                    if(limited&&Pods.Count>=Limit)
                    {
                        TrimTo(Limit-1);
                        if(Pods.Count>=Limit)
                        {toast(tr("Лимит: нет пустых приземлившихся капсул для замены","Limit reached: no landed empty pods to replace","Límite alcanzado: no hay cápsulas vacías aterrizadas para reemplazar"));yield break;}
                    }
                    GameObject pod=null;
                    try
                    {
                        pod=UnityEngine.Object.Instantiate(prefab,point,Quaternion.identity);
                        NetworkServer.Spawn(pod);
                        Pods.Add(pod);
                        Log.LogInfo("Empty pod spawned at "+point+"; live "+Pods.Count+(limited?"/20":" unlimited"));
                    }
                    catch(Exception e)
                    {
                        if(pod) UnityEngine.Object.Destroy(pod);
                        Log.LogWarning("Pod spawn failed: "+e.Message);
                    }
                    yield return new WaitForSeconds(.35f);
                }
            }
            finally {if(activeRun==run && scene==stage)busy=false;}
        }
    }
}