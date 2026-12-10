using Audio;
using HarmonyLib;
using Platform;
using System.Reflection;
using UnityEngine;

public class OcbParachute : IModApi
{

    static public KeyCode ParachuteHotKey = KeyCode.LeftControl;

    private static int nextRequestId;
    private static int pendingRequestId;
    private static EntityPlayerLocal pendingPlayer;
    private static ItemValue pendingItem;
    private static bool pendingFromItem;
    private static float pendingSince;
    private static float pendingLastRetry;
    private static bool pendingWarningShown;
    private static bool pendingAccepted;
    private static int pendingEntityId;
    private static int pendingAttachedEntityId;
    private static int pendingFailedEntityId;
    private static bool pendingCancellation;
    public static bool DeploymentPending => pendingRequestId != 0;

    public void InitMod(Mod mod)
    {
        Log.Out("OCB Harmony Patch: " + GetType().ToString());
        Harmony harmony = new Harmony(GetType().ToString());
        harmony.PatchAll(Assembly.GetExecutingAssembly());
    }

    [HarmonyPatch(typeof(EntityPlayerLocal))]
    [HarmonyPatch("OnEntityUnload")]
    public class EntityPlayerLocal_OnEntityUnload
    {
        static void Prefix(EntityPlayerLocal __instance)
        {
            if (pendingPlayer == __instance)
            {
                Log.Warning("Parachute deployment outcome unknown: player unloaded before server response");
                pendingRequestId = 0;
                pendingPlayer = null;
                pendingItem = null;
            }
            if (EntityVParachute.Deployer == __instance) EntityVParachute.Deployer = null;
        }
    }

    [HarmonyPatch(typeof(EntityPlayerLocal))]
    [HarmonyPatch("FallImpact")]
    public class EntityPlayerLocal_FallImpact
    {
        static void Prefix(EntityPlayerLocal __instance)
        {
            if (__instance.AttachedToEntity is EntityVParachute parachute)
            {
                if (!ConnectionManager.Instance.IsServer)
                {
                    ConnectionManager.Instance.SendToServer(
                        NetPackageManager.GetPackage<NetPkgDespawnParachute>()
                            .Setup(parachute.entityId));
                }
                else
                {
                    EntityVParachute.Deployer = null;
                    __instance.Detach();
                    // parachute.Detach();
                }
            }
        }
    }

    // Ensure to call methods to check for ground collision
    // Triggers the same code that was active before v2.5
    [HarmonyPatch(typeof(vp_FPController))]
    [HarmonyPatch("FixedUpdate")]
    public class vp_FPController_FixedUpdate
    {
        static void Prefix(vp_FPController __instance)
        {
            if ((double)Time.timeScale == 0.0) return;
            if (!__instance.Player.Driving.Active) return;
            if (__instance.localPlayer.AttachedToEntity is EntityVParachute)
            {
                __instance.FixedMove();
                __instance.UpdateCollisions();
            }
        }
    }

    // Fix bug with vanilla when we remove parachute
    // Game wants to save waypoints for all vehicles
    // But the parachute already instantly despawned
    [HarmonyPatch(typeof(XUiC_MapArea))]
    [HarmonyPatch("RefreshVehiclePositionWaypoint")]
    public class XUiC_MapArea_RefreshVehiclePositionWaypoint
    {
        static bool Prefix(EntityVehicle _vehicle, bool _unloaded)
        {
            // Skip this for the parachute vehicle
            return !(_vehicle is EntityVParachute);
        }
    }

    // Hide some stuff from UI for parachutes
    [HarmonyPatch(typeof(XUiC_HUDStatBar))]
    [HarmonyPatch("GetBindingValueInternal")]
    public class XUiC_HUDStatBar_GetBindingValueInternal
    {
        static bool Prefix(
            ref string _value,
            string _bindingName,
            XUiC_HUDStatBar __instance,
            HUDStatTypes ___statType,
            ref bool __result)
        {
            if (_bindingName == "statvisible")
            {
                if (___statType != HUDStatTypes.VehicleFuel)
                {
                    if (__instance.vehicle is EntityVParachute)
                    {
                        _value = "false";
                        __result = true;
                        return false;
                    }
                }
            }
            return true;
        }
    }

    static bool IsPressed = false;
    static bool WasPressed = false;
    static bool HasKeyPress = false;

    [HarmonyPatch(typeof(vp_FPController))]
    [HarmonyPatch("Update")]
    public class vp_FPController_Update
    {
        static void Prefix(vp_FPController __instance)
        {
            if (DeploymentPending && Time.unscaledTime - pendingLastRetry >= 3f)
            {
                pendingLastRetry = Time.unscaledTime;
                if (pendingCancellation) SendPendingCancellation();
                else if (!pendingAccepted) SendPendingDeployment();
            }
            if (DeploymentPending && !pendingWarningShown && Time.unscaledTime - pendingSince >= 10f)
            {
                pendingWarningShown = true;
                Log.Warning("Parachute deployment is awaiting confirmation");
                GameManager.ShowTooltip(pendingPlayer, Localization.Get("ttParachuteDeploymentPending"));
            }
            if (ParachuteHotKey == KeyCode.None) return;
            // Register KeyPress on every frame update
            HasKeyPress |= Input.GetKeyDown(ParachuteHotKey);
        }
    }

    [HarmonyPatch(typeof(vp_FPController))]
    [HarmonyPatch("UpdateForces")]
    public class vp_FPController_UpdateForces
    {

        static bool TooltipShown = false;

        public static void Postfix(vp_FPController __instance)
        {

            // Skip if HotKey was disabled from item action
            if (ParachuteHotKey == KeyCode.None) return;

            var player = __instance.localPlayer;

            // Reset flag when grounded
            if (__instance.Grounded)
            {
                TooltipShown = false;
            }
            // Check if Tooltip should be shown when falling too fast
            else if (EntityVParachute.Deployer == null)
            {
                if (__instance.m_FallSpeed < -0.25f && TooltipShown == false)
                {
                    GameManager.ShowTooltip(
                        XUiM_Player.GetPlayer() as EntityPlayerLocal,
                        Localization.Get("ttDeployParachute"));
                    TooltipShown = true;
                }
            }

            if (HasKeyPress)
            {
                HasKeyPress = false;
                WasPressed = IsPressed;
                IsPressed = true;
            }
            else
            {
                WasPressed = IsPressed;
                IsPressed = false;
            }
            // Check if parachute was toggled mid air
            if (__instance.Grounded)
            {
                if (EntityVParachute.Deployer != null)
                {
                    TooltipShown = false;
                }
            }
            else if (EntityVParachute.Deployer == null)
            {
                if (IsPressed && !WasPressed && __instance.m_FallSpeed < -0.15f)
                {
                    DeployParachute(player);
                }
            }
        }

    }

    public static void DeployParachute(EntityPlayerLocal player, ItemValue consumedItem = null, bool fromItem = false)
    {
        // Load the parachute vehicle only once
        if (EntityVParachute.Deployer == null && !DeploymentPending && player.AttachedToEntity == null)
        {
            EntityVParachute.Deployer = player;
            int id = EntityClass.FromString("OcbParachute");
            var item = ItemClass.GetItem("OcbParachutePlaceable");
            if (!SingletonMonoBehaviour<ConnectionManager>.Instance.IsServer)
            {
                if (++nextRequestId == 0) ++nextRequestId;
                pendingRequestId = nextRequestId;
                pendingPlayer = player;
                pendingItem = consumedItem;
                pendingFromItem = fromItem;
                pendingSince = Time.unscaledTime;
                pendingLastRetry = pendingSince;
                pendingWarningShown = false;
                pendingAccepted = false;
                pendingEntityId = -1;
                pendingAttachedEntityId = -1;
                pendingFailedEntityId = -1;
                pendingCancellation = false;
                if (fromItem && player.bPlayerEquipmentChanged)
                {
                    SingletonMonoBehaviour<ConnectionManager>.Instance.SendToServer(
                        NetPackageManager.GetPackage<NetPackagePlayerEquipment>().Setup(player));
                    player.bPlayerEquipmentChanged = false;
                }
                SendPendingDeployment();
            }
            else
            {
                if (!(EntityFactory.CreateEntity(id, player.position + Vector3.up,
                    new Vector3(0f, player.rotation.y, 0f)) is EntityVParachute vehicle))
                {
                    Log.Error("Failed to create parachute entity for local player");
                    EntityVParachute.Deployer = null;
                    RefundItem(player, consumedItem);
                    GameManager.ShowTooltip(player, Localization.Get("ttParachuteDeploymentFailed"));
                    return;
                }
                vehicle.SetSpawnerSource(EnumSpawnerSource.StaticSpawner);
                vehicle.SetOwner(PlatformManager.InternalLocalUserIdentifier);
                vehicle.GetVehicle().SetItemValue(item);
                GameManager.Instance.World.SpawnEntityInWorld(vehicle);
                player.StartAttachToEntity(vehicle, 0);
                if (player.AttachedToEntity != vehicle)
                {
                    GameManager.Instance.World.RemoveEntity(vehicle.entityId, EnumRemoveEntityReason.Despawned);
                    EntityVParachute.Deployer = null;
                    RefundItem(player, consumedItem);
                    Log.Warning("Failed to attach local player to parachute");
                    GameManager.ShowTooltip(player, Localization.Get("ttParachuteDeploymentFailed"));
                }
                else
                {
                    Manager.Play(vehicle, vehicle.SoundOpen);
                    Manager.Play(vehicle, vehicle.SoundFlutter);
                }
            }
        }
    }

    private static void SendPendingDeployment()
    {
        var player = pendingPlayer;
        ConnectionManager.Instance.SendToServer(
            NetPackageManager.GetPackage<NetPkgDeployParachute>()
                .Setup(EntityClass.FromString("OcbParachute"), player.position + Vector3.up,
                    new Vector3(0f, player.rotation.y, 0f), ItemClass.GetItem("OcbParachutePlaceable"),
                    player.entityId, pendingRequestId, pendingFromItem), true);
    }

    private static void SendPendingCancellation()
    {
        ConnectionManager.Instance.SendToServer(
            NetPackageManager.GetPackage<NetPkgDespawnParachute>().Setup(pendingEntityId, pendingRequestId), true);
    }

    public static void CompleteDeployment(int requestId, bool accepted, int entityId, bool cancelled, World world)
    {
        if (requestId == 0 || requestId != pendingRequestId || pendingPlayer == null ||
            world.GetEntity(pendingPlayer.entityId) != pendingPlayer) return;
        if (accepted)
        {
            pendingAccepted = true;
            pendingEntityId = entityId;
            if (pendingAttachedEntityId == entityId) ClearPending();
            else if (pendingFailedEntityId == entityId) CancelPendingAttachment();
            return;
        }
        if ((pendingAccepted && !cancelled) || (cancelled && !pendingCancellation))
        {
            Log.Warning("Ignoring unexpected parachute deployment response");
            return;
        }
        var player = pendingPlayer;
        var item = pendingItem;
        ClearPending();
        if (EntityVParachute.Deployer == player) EntityVParachute.Deployer = null;
        Log.Warning("Server rejected or cancelled parachute deployment for player {0}", player.entityId);
        RefundItem(player, item);
        GameManager.ShowTooltip(player, Localization.Get("ttParachuteDeploymentFailed"));
    }

    public static void LocalAttachmentResult(EntityPlayerLocal player, EntityVParachute parachute, bool attached)
    {
        if (!DeploymentPending || pendingPlayer != player || pendingCancellation) return;
        if (attached)
        {
            pendingAttachedEntityId = parachute.entityId;
            if (pendingAccepted && pendingEntityId == parachute.entityId) ClearPending();
        }
        else
        {
            pendingFailedEntityId = parachute.entityId;
            if (pendingAccepted && pendingEntityId == parachute.entityId) CancelPendingAttachment();
        }
    }

    private static void CancelPendingAttachment()
    {
        if (pendingCancellation) return;
        pendingCancellation = true;
        pendingLastRetry = Time.unscaledTime;
        Log.Warning("Local parachute attachment failed; requesting server cancellation");
        SendPendingCancellation();
    }

    private static void ClearPending()
    {
        pendingRequestId = 0;
        pendingPlayer = null;
        pendingItem = null;
    }

    private static void RefundItem(EntityPlayerLocal player, ItemValue item)
    {
        if (item == null) return;
        var stack = new ItemStack(item, 1);
        var inventory = player.PlayerUI?.xui?.PlayerInventory;
        if (inventory == null)
        {
            Log.Warning("Parachute refund inventory unavailable; dropping the item");
            GameManager.Instance.ItemDropServer(stack, player.GetDropPosition(), Vector3.zero, player.entityId, 60f, false);
        }
        else if (!inventory.AddItem(stack, false)) inventory.DropItem(stack);
    }

}
