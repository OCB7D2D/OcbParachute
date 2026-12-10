using System.Runtime.CompilerServices;
using UnityEngine;

public class NetPkgDeployParachute : NetPackageVehicleSpawn
{
    private class DeploymentResult
    {
        public int RequestId;
        public bool Accepted;
        public int EntityId;
        public bool Cancelled;
    }

    private static readonly ConditionalWeakTable<ClientInfo, DeploymentResult> results =
        new ConditionalWeakTable<ClientInfo, DeploymentResult>();

    private int requestId;
    private bool fromItem;

    public NetPkgDeployParachute Setup(int type, Vector3 position, Vector3 rotation, ItemValue item, int playerId, int id, bool itemAction)
    {
        base.Setup(type, position, rotation, item, playerId);
        requestId = id;
        fromItem = itemAction;
        return this;
    }

    public override void read(PooledBinaryReader reader)
    {
        base.read(reader);
        requestId = reader.ReadInt32();
        fromItem = reader.ReadBoolean();
    }

    public override void write(PooledBinaryWriter writer)
    {
        base.write(writer);
        writer.Write(requestId);
        writer.Write(fromItem);
    }

    public override NetPackageDirection PackageDirection => NetPackageDirection.ToServer;

    public override bool ShouldProcess(World world, GameManager callbacks)
    {
        return Sender == null || Sender.entityId != entityThatPlaced || world == null ||
            world.netEntityPackageQueue == null || world.entityAsyncManager == null ||
            (!world.netEntityPackageQueue.HasPackagesForEntity(entityThatPlaced) &&
             !world.entityAsyncManager.IsEntityPending(entityThatPlaced));
    }

    public override void HandleSkipped(World world, GameManager callbacks)
    {
        world.netEntityPackageQueue.EnqueueNetPackageForEntity(entityThatPlaced, this);
    }

    private static void SendResult(ClientInfo client, DeploymentResult result)
    {
        client.SendPackage(NetPackageManager.GetPackage<NetPkgParachuteResult>()
            .Setup(result.RequestId, result.Accepted, result.Accepted ? result.EntityId : -1, result.Cancelled));
    }

    private void Reply(bool accepted, int entityId = -1)
    {
        var result = new DeploymentResult { RequestId = requestId, Accepted = accepted, EntityId = entityId };
        results.Remove(Sender);
        results.Add(Sender, result);
        SendResult(Sender, result);
    }

    internal static bool TryCancel(ClientInfo client, int id, int entityId, out bool alreadyCancelled)
    {
        alreadyCancelled = false;
        if (!results.TryGetValue(client, out var result) || result.RequestId != id ||
            result.EntityId != entityId || (!result.Accepted && !result.Cancelled)) return false;
        alreadyCancelled = result.Cancelled;
        return true;
    }

    internal static void ConfirmCancellation(ClientInfo client)
    {
        if (!results.TryGetValue(client, out var result)) return;
        result.Accepted = false;
        result.Cancelled = true;
        SendResult(client, result);
    }

    private static bool HasParachuteBackpack(EntityPlayer player)
    {
        var expected = ItemClass.GetItem("modOcbArmorParachute");
        var chest = player.equipment.GetSlotItem((int)EquipmentSlots.Chest);
        if (expected == null || chest == null || chest.IsEmpty()) return false;
        for (int i = 0; i < chest.ModificationCount; i++)
        {
            var modification = chest.GetModification(i);
            if (modification != null && !modification.IsEmpty() && modification.type == expected.type) return true;
        }
        return false;
    }

    public override void ProcessPackage(World _world, GameManager _callbacks)
    {
        if (_world == null) return;
        if (Sender == null)
        {
            Log.Warning("Rejected parachute deployment without a sender");
            return;
        }
        if (!ValidEntityIdForSender(entityThatPlaced)) return;
        if (requestId == 0)
        {
            Log.Warning("Rejected parachute deployment with invalid request ID from {0}", Sender);
            return;
        }
        if (results.TryGetValue(Sender, out var previous))
        {
            if (requestId == previous.RequestId)
            {
                SendResult(Sender, previous);
                return;
            }
            // Request IDs wrap around; old retries must never create another parachute.
            if (unchecked((uint)(requestId - previous.RequestId)) >= 0x80000000u)
            {
                Log.Warning("Ignored stale parachute deployment request from {0}", Sender);
                return;
            }
        }
        var player = _world.GetEntity(entityThatPlaced) as EntityPlayer;
        var expectedItem = ItemClass.GetItem("OcbParachutePlaceable");
        if (player == null || player.AttachedToEntity != null ||
            entityType != EntityClass.FromString("OcbParachute") ||
            expectedItem == null || itemValue == null || itemValue.type != expectedItem.type ||
            (!fromItem && OcbParachute.ParachuteHotKey == KeyCode.None) ||
            (fromItem && !HasParachuteBackpack(player)))
        {
            Log.Warning("Rejected invalid parachute deployment from {0}", Sender);
            Reply(false);
            return;
        }

        if (!(EntityFactory.CreateEntity(entityType, player.position + Vector3.up,
            new Vector3(0f, player.rotation.y, 0f)) is EntityVParachute entity))
        {
            Log.Error("Failed to create parachute entity for {0}", Sender);
            Reply(false);
            return;
        }
        entity.SetSpawnerSource(EnumSpawnerSource.StaticSpawner);
        entity.GetVehicle().SetItemValue(itemValue.Clone());
        entity.Spawned = true;
        entity.SetOwner(Sender.InternalId);
        _world.SpawnEntityInWorld(entity);
        entity.bPlayerStatsChanged = true;
        player.StartAttachToEntity(entity, 0);
        if (player.AttachedToEntity != entity)
        {
            Log.Warning("Failed to attach player to parachute for {0}", Sender);
            _world.RemoveEntity(entity.entityId, EnumRemoveEntityReason.Despawned);
            Reply(false);
            return;
        }
        Reply(true, entity.entityId);
        ConnectionManager.Instance.SendPackage(NetPackageManager.GetPackage<NetPackageVehicleCount>().Setup());
    }
}

public class NetPkgParachuteResult : NetPackage
{
    private int requestId;
    private bool accepted;
    private int entityId;
    private bool cancelled;

    public NetPkgParachuteResult Setup(int id, bool result, int parachuteId = -1, bool wasCancelled = false)
    {
        requestId = id;
        accepted = result;
        entityId = parachuteId;
        cancelled = wasCancelled;
        return this;
    }

    public override void read(PooledBinaryReader reader)
    {
        requestId = reader.ReadInt32();
        accepted = reader.ReadBoolean();
        entityId = reader.ReadInt32();
        cancelled = reader.ReadBoolean();
    }

    public override void write(PooledBinaryWriter writer)
    {
        base.write(writer);
        writer.Write(requestId);
        writer.Write(accepted);
        writer.Write(entityId);
        writer.Write(cancelled);
    }

    public override NetPackageDirection PackageDirection => NetPackageDirection.ToClient;

    public override void ProcessPackage(World world, GameManager callbacks)
    {
        if (world != null) OcbParachute.CompleteDeployment(requestId, accepted, entityId, cancelled, world);
    }
}
