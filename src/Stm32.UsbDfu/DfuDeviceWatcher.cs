using Anp.Stm32.UsbDfu.Discovery;
using Anp.Stm32.UsbDfu.Events;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading;


namespace Anp.Stm32.UsbDfu
{
    /// <summary>
    /// Watches for DFU-capable STM32 devices appearing/disappearing using periodic raw enumeration.
    /// Uses <see cref="DfuDeviceDiscovery"/> shared defaults for filtering/backends.
    /// Events are raised on a ThreadPool thread.
    /// </summary>
    public sealed class DfuDeviceWatcher : IDisposable
    {
        private readonly object gate = new object();
        private Timer timer;
        private HashSet<string> knownPaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private int isRunningInt;
        private readonly TimeSpan pollingInterval;

        /// <summary>
        /// Initializes a new watcher instance.
        /// </summary>
        /// <param name="pollInterval">Watcher polling interval.</param>
        public DfuDeviceWatcher(TimeSpan pollInterval = default)
        {
            pollingInterval = pollInterval <= TimeSpan.Zero ? TimeSpan.FromSeconds(2) : pollInterval;
        }

        /// <summary>
        /// Raised when a device is detected as newly connected.
        /// Raised on background thread.
        /// </summary>
        public event EventHandler<DfuDeviceArrivedEventArgs> DeviceArrived;

        /// <summary>
        /// Raised when a previously detected device is no longer present.
        /// Raised on background thread.
        /// </summary>
        public event EventHandler<DfuDeviceRemovedEventArgs> DeviceRemoved;

        /// <summary>
        /// Whether the watcher is currently running.
        /// </summary>
        public bool IsRunning
        {
            get { lock (gate) return timer != null; }
        }

        /// <summary>
        /// Starts device polling.
        /// </summary>
        public void Start()
        {
            // Enumerate outside our own lock to avoid lock-order issues (discovery gate vs watcher gate).
            var initial = EnumerateSnapshot();

            lock (gate)
            {
                if (timer != null)
                    return;

                knownPaths = initial.PathSet;
                timer = new Timer(Tick, null, pollingInterval, pollingInterval);
            }
        }

        /// <summary>
        /// Stops device polling.
        /// </summary>
        public void Stop()
        {
            Timer timerToDispose = null;

            lock (gate)
            {
                timerToDispose = timer;
                timer = null;
            }

            timerToDispose?.Dispose();
        }

        /// <summary>
        /// Disposes the watcher, stopping polling and releasing resources.
        /// </summary>
        public void Dispose()
        {
            Stop();
        }

        private void Tick(object state)
        {
            // Prevent overlapping timer callbacks.
            if (Interlocked.CompareExchange(ref isRunningInt, 1, 0) != 0)
                return;

            Timer currentTimer;
            lock (gate)
            {
                currentTimer = timer;
            }

            if (currentTimer == null)
            {
                Interlocked.Exchange(ref isRunningInt, 0);
                return;
            }

            try
            {
                // If stopped/disposed, do nothing.
                if (!IsRunning)
                    return;

                var snapshot = EnumerateSnapshot();

                List<string> added;
                List<string> removed;

                lock (gate)
                {
                    added = snapshot.PathSet.Except(knownPaths, StringComparer.OrdinalIgnoreCase).ToList();
                    removed = knownPaths.Except(snapshot.PathSet, StringComparer.OrdinalIgnoreCase).ToList();
                    knownPaths = snapshot.PathSet;
                }

                if (added.Count > 0)
                {
                    foreach (var path in added)
                    {
                        if (!snapshot.ByPath.TryGetValue(path, out DfuDeviceInfo info))
                            continue;

                        // Create device only for newly-added entries.
                        // Probe-on-arrival follows DfuUsbDiscovery shared defaults.
                        var device = new DfuDevice(
                            info.DevicePath,
                            info.Backend,
                            probeDeviceInfo: snapshot.ProbeDeviceInfoOnArrival);

                        var handler = DeviceArrived;
                        handler?.Invoke(this, new DfuDeviceArrivedEventArgs(device));
                    }
                }

                if (removed.Count > 0)
                {
                    foreach (var path in removed)
                    {
                        var handler = DeviceRemoved;
                        handler?.Invoke(this, new DfuDeviceRemovedEventArgs(path));
                    }
                }
            }
            catch (Exception ex)
            {
                // System.Threading.Timer callbacks run on ThreadPool threads.
                // Never allow exceptions to escape.
                Debug.WriteLine("Exception in DfuDeviceWatcher.Tick: " + ex.ToString());
            }
            finally
            {
                Interlocked.Exchange(ref isRunningInt, 0);
            }
        }

        private static Snapshot EnumerateSnapshot()
        {
            var discovered = DfuDeviceDiscovery.EnumerateDiscoveredDevicesSnapshot(out bool probeOnArrival);

            var paths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var byPath = new Dictionary<string, DfuDeviceInfo>(StringComparer.OrdinalIgnoreCase);

            for (int i = 0; i < discovered.Count; i++)
            {
                var info = discovered[i];

                if (string.IsNullOrWhiteSpace(info.DevicePath))
                    continue;

                if (paths.Add(info.DevicePath))
                {
                    byPath[info.DevicePath] = info;
                }
            }

            return new Snapshot(paths, byPath, probeOnArrival);
        }

        private sealed class Snapshot
        {
            public Snapshot(
                HashSet<string> pathSet,
                Dictionary<string, DfuDeviceInfo> byPath,
                bool probeDeviceInfoOnArrival)
            {
                PathSet = pathSet ?? throw new ArgumentNullException(nameof(pathSet));
                ByPath = byPath ?? throw new ArgumentNullException(nameof(byPath));
                ProbeDeviceInfoOnArrival = probeDeviceInfoOnArrival;
            }

            public HashSet<string> PathSet { get; }
            public Dictionary<string, DfuDeviceInfo> ByPath { get; }
            public bool ProbeDeviceInfoOnArrival { get; }
        }
    }
}
