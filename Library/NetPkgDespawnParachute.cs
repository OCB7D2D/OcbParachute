public class NetPkgDespawnParachute : NetPackage
{
    private int entityId;

    public NetPkgDespawnParachute Setup(int _entityId)
    {
        entityId = _entityId;
        return this;
    }

    public override void read(PooledBinaryReader _br)
    {
        entityId = _br.ReadInt32();
    }

    public override void write(PooledBinaryWriter _bw)
    {
        base.write(_bw);
        _bw.Write(entityId);
    }

    public override NetPackageDirection PackageDirection => NetPackageDirection.ToServer;

    public override void ProcessPackage(World _world, GameManager _callbacks)
    {
        if (_world == null) return;
        if (Sender == null)
        {
            Log.Warning("Rejected parachute despawn without a sender");
            return;
        }
        if (!ValidEntityIdForSender(entityId, true)) return;
        if (!(_world.GetEntity(entityId) is EntityVParachute parachute) ||
            parachute.AttachedMainEntity == null ||
            parachute.AttachedMainEntity.entityId != Sender.entityId)
        {
            Log.Warning("Rejected invalid parachute despawn from {0}", Sender);
            return;
        }
        _world.RemoveEntity(entityId, EnumRemoveEntityReason.Despawned);
    }
}
