namespace Anp.Stm32.UsbDfu.Discovery
{
    /// <summary>
    /// Cross-cutting synchronization for discovery/enumeration.
    ///
    /// Reason:
    /// - Enumeration can involve native API calls (CfgMgr32, libusb) and optional probing that opens devices.
    /// - Some stacks/drivers behave poorly when enumerated/probed concurrently.
    /// - Callers may legitimately trigger enumeration from multiple places (e.g. UI refresh + watcher).
    ///
    /// Intentionally serialize discovery operations to avoid reentrancy.
    /// </summary>
    internal static class DiscoverySynchronization
    {
        /// <summary>
        /// Global gate for discovery/enumeration operations.
        /// Uses Monitor/lock (re-entrant per-thread).
        /// </summary>
        internal static readonly object EnumerationGate = new object();
    }
}
