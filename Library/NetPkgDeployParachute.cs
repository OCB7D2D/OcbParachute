using UnityEngine;

public class NetPkgDeployParachute : NetPackageVehicleSpawn
{

    private int requestId;

    public NetPkgDeployParachute Setup(int type, Vector3 position, Vector3 rotation, ItemValue item, int playerId, int id)
    {
        base.Setup(type, position, rotation, item, playerId);
        requestId = id;
        return this;
    }

    public override void read(PooledBinaryReader reader)
    {
        base.read(reader);
        requestId = reader.ReadInt32();
    }

    public override void write(PooledBinaryWriter writer)
    {
        base.write(writer);
        writer.Write(requestId);
    }

    public override NetPackageDirection PackageDirection => NetPackageDirection.ToServer;

    private void Reply(bool accepted, int entityId = -1)
    {
        Sender.SendPackage(NetPackageManager.GetPackage<NetPkgParachuteResult>().Setup(requestId, accepted, entityId));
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
        var player = _world.GetEntity(entityThatPlaced) as EntityPlayer;
        var expectedItem = ItemClass.GetItem("OcbParachutePlaceable");
        if (player == null || player.AttachedToEntity != null ||
            entityType != EntityClass.FromString("OcbParachute") ||
            expectedItem == null || itemValue == null || itemValue.type != expectedItem.type)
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
