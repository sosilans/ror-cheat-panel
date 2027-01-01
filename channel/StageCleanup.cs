using System;
using System.Collections.Generic;
using RoR2;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.SceneManagement;
namespace RoRCheatPanel.Channel
{
    internal static class StageCleanup
    {
        private enum Kind { Chest, Shrine, Shop, Barrel, Drone, Other, Tomb, Pod, Teleport, Unknown }
        private static readonly HashSet<GameObject> Original = new HashSet<GameObject>();
        private static readonly List<GameObject> Preview = new List<GameObject>();
        private static readonly bool[] Selected = { true, true, true, true, true, true, true, true };
        private static readonly BepInEx.Logging.ManualLogSource Log = BepInEx.Logging.Logger.CreateLogSource("RoRStageCleanup");
        private static SceneDirector Director;
        private static bool Populating, Ready, Previewed, Teleports, ConfirmTeleports;
        private static int Scene = -1, Removed, Unknown, PreviewTeleportCount;
        internal static void Install()
        {
            SceneDirector.onPrePopulateSceneServer += Begin;
            SceneDirector.onSpawnInteractableServer += Spawned;
            SceneDirector.onPostPopulateSceneServer += End;
        }
        private static void Begin(SceneDirector director)
        {
            Original.Clear(); Invalidate(); Removed=0; Unknown=0;
            ResetTeleports();
            Director=director; Scene=director.gameObject.scene.handle;
            Ready=false; Populating=true;
        }
        private static void Spawned(SceneDirector director, GameObject obj, DirectorCard card)
        {
            if(Populating && director==Director && obj && obj.scene.handle==Scene) Original.Add(obj);
        }
        private static void End(SceneDirector director)
        {
            if(director!=Director) return;
            Populating=false; Ready=true;
            Log.LogInfo("Stage populated: " + Original.Count + " director interactables");
        }
        private static bool IsLive(GameObject go)
        {
            if(!go || go.scene.handle!=Scene) return false;
            return IsNetworked(go);
        }
        private static bool IsNetworked(GameObject go)
        {
            if(!go) return false;
            var id=go.GetComponent<NetworkIdentity>();
            return id && NetworkServer.FindLocalObject(id.netId)==go;
        }
        private static bool CoreProtected(GameObject go)
        {
            return !go || go.GetComponentInChildren<CharacterBody>(true)
                || go.GetComponentInChildren<CharacterMaster>(true)
                || go.GetComponentInChildren<GenericPickupController>(true)
                || go.GetComponentInChildren<PickupDropletController>(true);
        }
        private static bool Protected(GameObject go)
        {
            return CoreProtected(go) || go.GetComponentInChildren<TeleporterInteraction>(true)
                || go.GetComponentInChildren<SceneExitController>(true)
                || go.GetComponentInChildren<HoldoutZoneController>(true);
        }
        // Only actual spawned networked teleporters/portals, not arbitrary map roots with exit logic.
        private static bool IsTeleport(GameObject go)
        {
            if(!IsLive(go)||CoreProtected(go)) return false;
            var tele=go.GetComponent<TeleporterInteraction>();
            if(tele) return tele.isIdle && !SceneExitController.isRunning;
            var exit=go.GetComponent<SceneExitController>();
            return exit && !SceneExitController.isRunning && go.name.IndexOf("portal",StringComparison.OrdinalIgnoreCase)>=0
                && go.GetComponentInChildren<GenericInteraction>(true);
        }
        private static bool IsTomb(GameObject go)
        {
            if(!IsLive(go) || go.GetComponent<CharacterBody>() || go.GetComponent<CharacterMaster>()
                || go.GetComponentInChildren<TeleporterInteraction>(true)
                || go.GetComponentInChildren<SceneExitController>(true)) return false;
            // WakeAltar contains its own collectible and holdout zone. They are part of
            // the altar itself. Only delete the precise, idle controller before the event starts.
            var wake=go.GetComponent<WakeController>();
            if(wake) return WakeAvailable(wake);
            if(CoreProtected(go)) return false;
            var grave=go.GetComponentInChildren<WakeGraveSummonBehaviour>(true);
            var interaction=go.GetComponentInChildren<GenericInteraction>(true);
            var purchase=go.GetComponentInChildren<PurchaseInteraction>(true);
            return grave && (interaction && interaction.interactability==Interactability.Available || purchase && purchase.available)
                && (!WakeController.instance || WakeAvailable(WakeController.instance));
        }
        private static bool WakeAvailable(WakeController wake)
        {
            return wake && wake.missionStatus==WakeController.MissionStatus.Idle && !wake.hasEventBegun;
        }
        private static bool TryUnownedRepairBody(GameObject go, out CharacterMaster master)
        {
            master=null;
            if(!IsLive(go) || !go.GetComponent<DronePurchaseRepair>()) return false;
            var purchase=go.GetComponent<PurchaseInteraction>();
            var body=go.GetComponent<CharacterBody>();
            if(!purchase || !purchase.available || !body || body.isPlayerControlled
               || !body.master || body.master.GetBody()!=body) return false;
            var m=body.master; var repair=m.GetComponent<DroneRepairMaster>();
            var owner=m.GetComponent<MinionOwnership>();
            if(!repair || !repair.HaveRepairBody || repair.ownerMaster || (owner && owner.ownerMaster)
               || !IsNetworked(m.gameObject)) return false;
            master=m; return true;
        }
        private static bool DronePurchase(PurchaseInteraction p)
        {
            if(!p) return false;
            var token=p.displayNameToken??"";
            return p.isDrone || token=="TURRET1_INTERACTABLE_NAME" ||
                (token.IndexOf("DRONE",StringComparison.OrdinalIgnoreCase)>=0 &&
                 token.EndsWith("_INTERACTABLE_NAME",StringComparison.OrdinalIgnoreCase));
        }
        private static bool IsBrokenDroneProp(GameObject go)
        {
            if(!IsLive(go) || go.GetComponentInChildren<CharacterBody>(true)
                || go.GetComponentInChildren<CharacterMaster>(true)
                || go.GetComponentInChildren<TeleporterInteraction>(true)
                || go.GetComponentInChildren<SceneExitController>(true)) return false;
            var p=go.GetComponentInChildren<PurchaseInteraction>(true);
            return DronePurchase(p) && (p.available || !p.lastActivator)
                && go.GetComponentInChildren<SummonMasterBehavior>(true);
        }
        private static bool IsScrapper(GameObject go)
        {
            if(!IsLive(go) || Protected(go)) return false;
            var scrap=go.GetComponentInChildren<ScrapperController>(true);
            if(scrap) return scrap.pickupPickerController && scrap.pickupPickerController.available;
            var drone=go.GetComponentInChildren<DroneScrapperController>(true);
            return drone && drone.pickupPickerController && drone.pickupPickerController.available;
        }
        internal static bool IsEmptyPod(GameObject go)
        {
            // This exact prefab can contain integral battery/pickup pieces.
            // Protect people, not the decorative pickup descendants of an empty pod.
            if(!IsLive(go) || go.GetComponent<CharacterBody>() || go.GetComponent<CharacterMaster>()) return false;
            var pod=go.GetComponent<SurvivorPodController>();
            var seat=go.GetComponent<VehicleSeat>();
            var machine=go.GetComponent<EntityStateMachine>();
            if(!pod || !seat || seat.hasPassenger || seat.currentPassengerBody || !machine) return false;
            return machine.state is EntityStates.SurvivorPod.Landed
                || machine.state is EntityStates.SurvivorPod.ReleaseFinished
                || machine.state is EntityStates.VoidSurvivorPod.Landed
                || (pod.exitAllowed && !(machine.state is EntityStates.SurvivorPod.Descent)
                    && !(machine.state is EntityStates.VoidSurvivorPod.Descent));
        }
        private static GameObject NetRoot(Component component)
        {
            if(!component) return null;
            var identity=component.GetComponentInParent<NetworkIdentity>();
            return identity && IsLive(identity.gameObject) ? identity.gameObject : null;
        }
        private static void AddExact<T>(HashSet<GameObject> candidates) where T:Component
        {
            foreach(var comp in UnityEngine.Object.FindObjectsOfType<T>())
            {
                var go=NetRoot(comp);
                if(go) candidates.Add(go);
            }
        }
        private static Kind Classify(GameObject go)
        {
            if(!IsLive(go)) return Kind.Unknown;
            if(IsTeleport(go)) return Kind.Teleport;
            if(IsTomb(go)) return Kind.Tomb;
            if(IsEmptyPod(go)) return Kind.Pod;
            if(TryUnownedRepairBody(go,out var repairMaster)) return Kind.Drone;
            if(IsBrokenDroneProp(go)) return Kind.Drone;
            if(IsScrapper(go)) return Kind.Other;
            if(Protected(go)) return Kind.Unknown;
            var purchase=go.GetComponentInChildren<PurchaseInteraction>(true);
            if((purchase && purchase.isShrine) || go.GetComponent<PortalStatueBehavior>()) return Kind.Shrine;
            if(go.GetComponentInChildren<ChestBehavior>(true) || go.GetComponent("OptionChestBehavior")) return Kind.Chest;
            if(go.GetComponentInChildren<BarrelInteraction>(true)) return Kind.Barrel;
            if(purchase && purchase.isDrone) return Kind.Drone;
            if(go.GetComponent<MultiShopController>() || go.GetComponent<ShopTerminalBehavior>() || go.GetComponent<DroneVendorMultiShopController>() || go.GetComponent<DroneVendorTerminalBehavior>() || (purchase && go.GetComponent<PickupDistributorBehavior>())) return Kind.Shop;
            if(go.GetComponent("LunarRecycler")) return Kind.Other;
            return Kind.Unknown;
        }
        private static void Invalidate() { Preview.Clear(); Previewed=false; PreviewTeleportCount=0; }
        private static void ResetTeleports(){Teleports=false;ConfirmTeleports=false;}
        private static bool Active => NetworkServer.active && Run.instance && Ready && !Populating
            && Director && SceneManager.GetActiveScene().handle==Scene;
        private static bool Allowed(Kind kind) => kind==Kind.Teleport ? Teleports&&ConfirmTeleports
            : kind!=Kind.Unknown && Selected[(int)kind];
        private static void Refresh()
        {
            Invalidate(); Unknown=0;
            var candidates=new HashSet<GameObject>(Original);
            AddExact<ScrapperController>(candidates);
            AddExact<DroneScrapperController>(candidates);
            AddExact<SurvivorPodController>(candidates);
            foreach(var repair in UnityEngine.Object.FindObjectsOfType<DronePurchaseRepair>())
            {
                var go=NetRoot(repair);
                if(go && TryUnownedRepairBody(go,out var master)) candidates.Add(go);
            }
            foreach(var purchase in UnityEngine.Object.FindObjectsOfType<PurchaseInteraction>())
            {
                if(!DronePurchase(purchase)) continue;
                var go=NetRoot(purchase);
                if(go && IsBrokenDroneProp(go)) candidates.Add(go);
            }
            // Tombs and exit portals may be placed through separate scene systems rather than SceneDirector.
            // Only these exact types are scanned, just once per explicit preview.
            foreach(var wake in UnityEngine.Object.FindObjectsOfType<WakeController>())
                {var go=NetRoot(wake);if(go)candidates.Add(go);}
            foreach(var grave in UnityEngine.Object.FindObjectsOfType<WakeGraveSummonBehaviour>())
                {var go=NetRoot(grave);if(go)candidates.Add(go);}
            foreach(var altar in UnityEngine.Object.FindObjectsOfType<PortalStatueBehavior>())
                if(altar && IsLive(altar.gameObject) && !Protected(altar.gameObject))candidates.Add(altar.gameObject);
            foreach(var tele in UnityEngine.Object.FindObjectsOfType<TeleporterInteraction>())
                if(tele && IsTeleport(tele.gameObject))candidates.Add(tele.gameObject);
            foreach(var portal in UnityEngine.Object.FindObjectsOfType<SceneExitController>())
                if(portal && IsTeleport(portal.gameObject))candidates.Add(portal.gameObject);

            foreach(var go in candidates)
            {
                if(!IsLive(go)) continue;
                var kind=Classify(go);
                if(kind==Kind.Unknown) {Unknown++; var pod=go.GetComponent<SurvivorPodController>(); var seat=go.GetComponent<VehicleSeat>(); var machine=go.GetComponent<EntityStateMachine>(); Log.LogInfo("Protected/unknown: "+go.name+" ["+string.Join(",",Array.ConvertAll(go.GetComponents<Component>(),c=>c?c.GetType().Name:"null"))+"]"+(pod?" seat="+(seat&&seat.hasPassenger)+" state="+machine?.state?.GetType().FullName+" exitAllowed="+pod.exitAllowed:""));continue;}
                if(Allowed(kind)) {Preview.Add(go);if(kind==Kind.Teleport)PreviewTeleportCount++;}
            }
            Previewed=true;
            Log.LogInfo("Cleanup preview: " + Preview.Count + " selected, including " + PreviewTeleportCount + " teleporters, " + Unknown + " protected/unknown");
        }
        private static void Delete()
        {
            if(!Active || !Previewed) return;
            Removed=0;
            foreach(var go in Preview)
            {
                var kind=Classify(go);
                if(!Allowed(kind)) continue;
                // Refuse active teleporters and Wake events even if they were eligible at preview.
                try
                {
                                        if(kind==Kind.Drone && TryUnownedRepairBody(go,out var repairMaster))
                    {
                        Log.LogInfo("Removing unowned broken repair body: "+go.name);
                        repairMaster.DestroyBody();
                        if(IsNetworked(repairMaster.gameObject)) NetworkServer.Destroy(repairMaster.gameObject);
                        Removed++; continue;
                    }
                                        var vendor=go.GetComponent<DroneVendorMultiShopController>();
                    if(vendor)
                    {
                        foreach(var terminal in UnityEngine.Object.FindObjectsOfType<DroneVendorTerminalBehavior>())
                        {
                            if(terminal && terminal.serverMultiShopController==vendor && IsLive(terminal.gameObject) && !Protected(terminal.gameObject))
                                NetworkServer.Destroy(terminal.gameObject);
                        }
                    }
                    var shop=go.GetComponent<MultiShopController>();
                    if(shop)
                    {
                        foreach(var terminal in new List<GameObject>(shop.terminalGameObjectsList))
                        {
                            if(!IsLive(terminal) || Protected(terminal)) continue;
                            var behavior=terminal.GetComponent<ShopTerminalBehavior>();
                            if(behavior && behavior.serverMultiShopController==shop)
                                NetworkServer.Destroy(terminal);
                        }
                    }
                    if(IsLive(go))
                    {
                        Log.LogInfo("Removing "+kind+": "+go.name);
                        NetworkServer.Destroy(go);Removed++;
                    }
                }
                catch(Exception e) {Log.LogWarning("Cleanup skipped object: " + e.Message);}
            }
            Log.LogInfo("Cleanup complete: " + Removed + " stage objects removed");
            ResetTeleports();Invalidate();
        }
        internal static void Draw(Func<string,string,string,string> tr)
        {
            if(!PanelSections.Header("StageCleanup",tr("Очистка объектов карты","Clear interactables","Limpiar objetos interactivos")))
            {
                if(Teleports||ConfirmTeleports){ResetTeleports();Invalidate();}
                return;
            }
            GUILayout.BeginVertical(GUI.skin.box);
            try
            {
                GUILayout.Label(tr("Удаляет выбранные интерактивные объекты текущей карты.","Removes selected interactables on the current stage.","Elimina los objetos interactivos seleccionados de la etapa."));
                if(!Active){GUILayout.Label(tr("Доступно хосту после генерации карты.","Available to the host after stage generation.","Disponible para el anfitrión después de generar el mapa."));return;}
                string[] names={tr("Сундуки","Chests","Cofres"),tr("Алтари","Shrines","Santuarios"),tr("Магазины и принтеры","Shops and printers","Tiendas e impresoras"),tr("Бочки","Barrels","Barriles"),tr("\u0421\u043b\u043e\u043c\u0430\u043d\u043d\u044b\u0435 \u0434\u0440\u043e\u043d\u044b \u0438 \u0442\u0443\u0440\u0435\u043b\u0438","Broken drones / turrets","Drones y torretas averiados"),tr("Прочие известные","Other known","Otros conocidos"),tr("Древняя усыпальница","Ancient tomb","Tumba antigua"),tr("\u041f\u0443\u0441\u0442\u044b\u0435 \u043a\u0430\u043f\u0441\u0443\u043b\u044b","Empty survivor pods","Cápsulas vacías")};
                GUILayout.BeginHorizontal();
                if(GUILayout.Button(tr("Все обычные","Select all ordinary","Seleccionar todos excepto teletransportes"))){for(int i=0;i<Selected.Length;i++)Selected[i]=true;ResetTeleports();Invalidate();}
                if(GUILayout.Button(tr("Снять выбор","Select none","Desmarcar todos"))){for(int i=0;i<Selected.Length;i++)Selected[i]=false;ResetTeleports();Invalidate();}
                GUILayout.EndHorizontal();
                for(int i=0;i<Selected.Length;i++){var b=GUILayout.Toggle(Selected[i],names[i]);if(b!=Selected[i]){Selected[i]=b;Invalidate();}}
                GUILayout.BeginVertical(GUI.skin.box);
                var color=GUI.color; GUI.color=new Color(1f,.64f,.42f,1f);
                GUILayout.Label(tr("Опасно: удаление телепорта лишает обычного выхода с этапа. Используй выбор этапа в «Мир».","Warning: deleting a teleporter removes the usual stage exit. Use stage selection in World.","Aviso: borrar el teletransportador elimina la salida normal. Selecciona una etapa en Mundo."));
                var first=GUILayout.Toggle(Teleports,tr("Удалять телепорты / порталы","Include teleporters / portals","Incluir teletransportes / portales"));
                if(first!=Teleports){Teleports=first;ConfirmTeleports=false;Invalidate();}
                var enabled=GUI.enabled; GUI.enabled=enabled&&Teleports;
                var second=GUILayout.Toggle(ConfirmTeleports,tr("Подтверждаю удаление телепортов","Confirm teleporter deletion","Confirmar eliminación de teletransportes"));
                if(second!=ConfirmTeleports){ConfirmTeleports=second&&Teleports;Invalidate();}
                GUI.enabled=enabled; GUI.color=color;
                GUILayout.EndVertical();
                GUILayout.Label(tr("Активные события, сюжетные выходы, лут и неизвестные объекты защищены.","Active events, story exits, loot and unknown objects are protected.","Los eventos activos, salidas de historia, botín y objetos desconocidos están protegidos."));
                if(GUILayout.Button(tr("Предпросмотр","Preview","Vista previa"),GUILayout.Height(28f)))Refresh();
                GUILayout.Label(tr("К удалению: ","To remove: ","A eliminar: ")+(Previewed?Preview.Count.ToString():"—")+" | "+tr("Телепортов: ","Teleporters: ","Teletransportes: ")+(Previewed?PreviewTeleportCount.ToString():"—")+" | "+tr("\u0417\u0430\u0449\u0438\u0449\u0435\u043d\u043e / \u043d\u0435\u0438\u0437\u0432.: ","Protected / unknown: ","Protegidos / desconocidos: ")+(Previewed?Unknown.ToString():"—"));
                GUI.enabled=enabled&&Previewed&&Preview.Count>0;
                if(GUILayout.Button(tr("Удалить выбранное","Delete selected","Eliminar seleccionados"),GUILayout.Height(30f)))Delete();
                GUI.enabled=enabled;
                GUILayout.Label(tr("Удалено: ","Removed: ","Eliminados: ")+Removed);
            }
            finally{GUILayout.EndVertical();}
        }
    }
}
