public class NetPkgDespawnParachute : NetPackage
{
    private int entityId;
    private int cancellationRequestId;

    public NetPkgDespawnParachute Setup(int _entityId, int _cancellationRequestId = 0)
    {
        entityId = _entityId;
        cancellationRequestId = _cancellationRequestId;
        return this;
    }

    public override void read(PooledBinaryReader _br)
    {
        entityId = _br.ReadInt32();
        cancellationRequestId = _br.ReadInt32();
    }

    public override void write(PooledBinaryWriter _bw)
    {
        base.write(_bw);
        _bw.Write(entityId);
        _bw.Write(cancellationRequestId);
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
        if (cancellationRequestId != 0)
        {
            if (!NetPkgDeployParachute.TryCancel(Sender, cancellationRequestId, entityId, out var alreadyCancelled))
            {
                Log.Warning("Rejected unmatched parachute cancellation from {0}", Sender);
                return;
            }
            if (alreadyCancelled)
            {
                NetPkgDeployParachute.ConfirmCancellation(Sender);
                return;
            }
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
        if (cancellationRequestId != 0)
            NetPkgDeployParachute.ConfirmCancellation(Sender);
    }
}
