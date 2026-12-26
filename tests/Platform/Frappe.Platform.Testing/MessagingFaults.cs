using Frappe.Platform.Application.Abstractions.Tenancy;
using Frappe.Platform.Messaging.Nats.Internal;

namespace Frappe.Platform.Testing;

/// <summary>
/// The two crashes that leave the database and the stream disagreeing, armed for one tenant's messages so tests
/// that share the app do not trip each other's faults.
/// </summary>
public sealed class MessagingFaults
{
    private readonly RuntimeFaults _faults;

    internal MessagingFaults(RuntimeFaults faults) => _faults = faults;

    /// <summary>
    /// The relay fails after the stream acknowledged a message and before it knows, as when the connection is lost. It is
    /// not a kill: it still gives its rows back.
    /// </summary>
    public void CrashRelayAfterStreamAck(TenantId tenant, int times = 1) =>
        _faults.Arm(FaultPoint.RelayAfterStreamAck, tenant.ToString(), times);

    /// <summary>A consumer dies after its unit of work committed and before the message is acknowledged.</summary>
    public void CrashConsumerAfterCommit(TenantId tenant, int times = 1) =>
        _faults.Arm(FaultPoint.ConsumerAfterCommit, tenant.ToString(), times);

    /// <summary>
    /// A consumer stops after its unit of work committed and before the message is acknowledged, and stays there
    /// until <see cref="ReleaseConsumer"/>: a message in flight while the host shuts down.
    /// </summary>
    public void HoldConsumerAfterCommit(TenantId tenant) =>
        _faults.Hold(FaultPoint.ConsumerAfterCommit, tenant.ToString());

    /// <summary>Completes once a consumer is waiting where <see cref="HoldConsumerAfterCommit"/> put it.</summary>
    public Task ConsumerHeld(TenantId tenant) => _faults.Reached(FaultPoint.ConsumerAfterCommit, tenant.ToString());

    public void ReleaseConsumer(TenantId tenant) => _faults.Release(FaultPoint.ConsumerAfterCommit, tenant.ToString());

    /// <summary>
    /// The answer of the stream to a tenant's messages does not reach the relay until <see cref="ReleaseRelay"/>, or
    /// until the relay waits no longer: a stream that is slow to answer.
    /// </summary>
    public void HoldRelayAfterStreamAck(TenantId tenant) =>
        _faults.Hold(FaultPoint.RelayAfterStreamAck, tenant.ToString());

    /// <summary>Completes once the relay is waiting where <see cref="HoldRelayAfterStreamAck"/> put it.</summary>
    public Task RelayHeld(TenantId tenant) => _faults.Reached(FaultPoint.RelayAfterStreamAck, tenant.ToString());

    public void ReleaseRelay(TenantId tenant) => _faults.Release(FaultPoint.RelayAfterStreamAck, tenant.ToString());

    /// <summary>How many times the stream took a message of the tenant from the relay.</summary>
    public int TakenByStream(TenantId tenant) => _faults.Arrived(FaultPoint.RelayAfterStreamAck, tenant.ToString());

    public int RelayCrashes(TenantId tenant) => _faults.Fired(FaultPoint.RelayAfterStreamAck, tenant.ToString());

    public int ConsumerCrashes(TenantId tenant) => _faults.Fired(FaultPoint.ConsumerAfterCommit, tenant.ToString());
}
