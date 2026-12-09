using UnityEngine;

public class NetPkgDeployParachute : NetPackageVehicleSpawn
{

    public override NetPackageDirection PackageDirection => NetPackageDirection.ToServer;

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
            return;
        }

        if (!(EntityFactory.CreateEntity(entityType, player.position + Vector3.up,
            new Vector3(0f, player.rotation.y, 0f)) is EntityVParachute entity))
        {
            Log.Error("Failed to create parachute entity for {0}", Sender);
            return;
        }
        entity.SetSpawnerSource(EnumSpawnerSource.StaticSpawner);
        entity.GetVehicle().SetItemValue(itemValue.Clone());
        entity.Spawned = true;
        entity.SetOwner(Sender.InternalId);
        _world.SpawnEntityInWorld(entity);
        entity.bPlayerStatsChanged = true;
        player.StartAttachToEntity(entity, 0);
        ConnectionManager.Instance.SendPackage(NetPackageManager.GetPackage<NetPackageVehicleCount>().Setup());
    }
}
