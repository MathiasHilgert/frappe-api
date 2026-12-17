namespace Frappe.Hosting.Defaults;

/// <summary>Every host loads every module; each host activates only its own role.</summary>
public enum HostRole
{
    /// <summary>HTTP: endpoints and webhooks.</summary>
    Api = 0,

    /// <summary>Messages: subscribers, the outbox relays and the dead-letter forwarder.</summary>
    Worker = 1,

    /// <summary>Clock: the clock triggers of jobs.</summary>
    Jobs = 2,

    /// <summary>Schema: applies every module's migrations, then exits.</summary>
    Migrator = 3,
}
