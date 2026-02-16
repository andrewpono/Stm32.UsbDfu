using Anp.Stm32.UsbDfu.Configuration;
using Anp.Stm32.UsbDfu.Dfu;
using Anp.Stm32.UsbDfu.Dfu.Memory;
using Anp.Stm32.UsbDfu.Dfu.Protocol;
using Anp.Stm32.UsbDfu.Discovery;
using Anp.Stm32.UsbDfu.Events;
using Anp.Stm32.UsbDfu.Exceptions;
using Anp.Stm32.UsbDfu.Usb.Descriptors;
using Anp.Stm32.UsbDfu.Usb.Descriptors.Parsing;
using Anp.Stm32.UsbDfu.Usb.Transport;
using Anp.Stm32.UsbDfu.Utilities;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Linq;
using System.Text;


namespace Anp.Stm32.UsbDfu
{
    /// <summary>
    /// Represents a single STM32 DFU-capable USB device and provides high-level memory operations.
    /// </summary>
    /// <remarks>Operations must not overlap, <see cref="DfuDevice"/> is single-consumer.</remarks> 
    public sealed class DfuDevice : IDisposable
    {
        private readonly IUsbTransport transport;
        private DfuProtocolHandler protocol;
        private DfuMemoryOperations memoryOperations;
        private MemoryLayout flashMemoryLayout;

        private TimeSpan massEraseTimeout = TimeSpan.FromMilliseconds(DfuConstants.MaximumOperationTimeoutMs);

        // Cache descriptors to avoid re-reading on Open()
        private DescriptorSet cachedDescriptors;
        // If S/N is not available, use a hash of device path as unique ID
        private readonly uint devicePathHash;

        // Lazy DFUse memory region caches built from DFUse layout strings in cached descriptors.
        // Built on-demand by GetMemoryRegionNames()/GetMemoryRegionLayout()/GetMemoryRegions(). No device I/O.
        private List<string> memoryRegionNames;
        private List<string> memoryRegionLayoutStrings;
        private List<MemoryLayout> memoryRegionLayouts;

        /// <summary>
        /// Default Vendor ID (VID) for STM32 devices
        /// </summary>
        public const ushort DefaultVendorId = 0x0483;

        /// <summary>
        /// Default Product ID (PID) for STM32 devices in DFU mode
        /// </summary>
        public const ushort DefaultProductId = 0xdf11;

        /// <summary>
        /// GUID for WinUSB driver
        /// </summary>
        public static Guid WinUsbGuid => WindowsDriverGuids.WinUsb;

        /// <summary>
        /// GUID for STTub30 driver. Although deprecated for unsafe memory access,
        /// may still be in use on some systems.
        /// <remarks>
        /// WARNING: STTub30 driver has significant limitations:
        /// - Mass erase may fail due to uncontrolled timeouts
        /// - No overlapped I/O support
        /// - Deprecated by ST (NRND status)
        /// - Incompatible with Windows 11+ Memory Integrity
        /// STRONGLY RECOMMENDED: Use WinUSB backend instead for new deployments.
        /// </remarks>
        /// </summary>
        public static Guid StTub30Guid => WindowsDriverGuids.StTub30;

        /// <summary>
        /// Gets or sets whether full flash erases should use a device-wide mass erase operation.
        /// </summary>
        /// <remarks>
        /// Default is <c>true</c>.
        ///
        /// When <c>true</c>, full flash erase uses the DFUse "mass erase" command (usually faster).
        /// When <c>false</c>, the library will attempt block-by-block erase using the parsed DFUse memory layout.
        ///
        /// Important: if the DFUse memory layout cannot be parsed and the library falls back to its
        /// built-in "fallback layout", block boundaries are unknown and selective erase is unsafe.
        /// In that fallback case, the library will perform a mass erase even if this property is <c>false</c>.
        /// </remarks>
        [Browsable(false)]
        public bool PreferMassEraseForFullErase { get; set; } = true;

        /// <summary>
        /// Gets or sets the maximum duration to wait for a mass erase operation to complete.
        /// </summary>
        /// <remarks>
        /// Mass erase operations can take significant time depending on the device.
        /// Adjust this timeout if necessary. Default is 40 seconds.
        /// </remarks>
        /// <exception cref="ArgumentOutOfRangeException">Value must be positive and less than ~24 days.</exception>
        [Browsable(false)]
        public TimeSpan MassEraseTimeout
        {
            get => massEraseTimeout;
            set
            {
                if (value <= TimeSpan.Zero)
                    throw new ArgumentOutOfRangeException(nameof(value), "Timeout must be positive.");
                if (value.TotalMilliseconds > int.MaxValue)
                    throw new ArgumentOutOfRangeException(nameof(value), "Timeout exceeds maximum supported value.");
                massEraseTimeout = value;
            }
        }

        #region Constructors

        /// <summary>
        /// Creates a DFU device instance from a device path.
        /// </summary>
        /// <param name="devicePath">Device interface path (symbolic link).</param>
        /// <param name="backend">Optional USB driver type,
        /// inferred from device path if Auto or omitted.</param>
        /// <param name="probeDeviceInfo">If true, briefly opens the device to read 
        /// descriptors and populate properties. This allows ProductName/SerialNumber
        /// to be available immediately but adds enumeration time.</param>
        /// <remarks>
        /// When probeDeviceInfo=true, the constructor will:
        /// - Open the USB device
        /// - Read all descriptors (including strings)
        /// - Populate ProductName, SerialNumber, VID/PID
        /// - Cache descriptors for later use
        /// - Close the USB device
        /// When probeDeviceInfo=false (default):
        /// - Only path is validated
        /// - VID/PID parsed from path if possible
        /// - ProductName/SerialNumber remain empty until Open() is called
        /// </remarks>
        public DfuDevice(string devicePath, UsbBackends backend = UsbBackends.Auto, bool probeDeviceInfo = false)
        {
            if (string.IsNullOrEmpty(devicePath))
                throw new ArgumentNullException(nameof(devicePath));

            DevicePath = devicePath;
            BackendUsed = UsbBackendResolver.ChooseSingleForDeviceOpen(devicePath, backend);
            transport = UsbTransportFactory.Create(devicePath, BackendUsed);

            // Always infer from path first (fast, no I/O)
            var (vid, pid) = DevicePathParser.GetVidPidOrNull(devicePath);
            VendorId = vid;
            ProductId = pid;

            // Optionally probe device (may override with actual values from descriptor)
            if (probeDeviceInfo)
            {
                try
                {
                    ProbeDeviceDescriptors();
                }
                catch (Exception ex)
                {
                    // Already have VID/PID from path inference (if available)
                    Debug.WriteLine($"Warning: Device probe failed for '{devicePath}': {ex.Message}");
                }
            }

            devicePathHash = Crc32.Compute(DevicePath);
        }

        #endregion

        #region Device Properties

        /// <summary>
        /// Unique identifier for UI display.
        /// </summary>
        [DisplayName("Display Name")]
        [Description("Name and unique ID of the device (S/N or path hash)")]
        public string DisplayName
        {
            get
            {
                string productName = string.IsNullOrEmpty(ProductName)
                    ? "Unknown Device"
                    : ProductName;

                string id = string.IsNullOrEmpty(SerialNumber)
                    ? $"ID: {devicePathHash:X8}"
                    : $"SN: {SerialNumber}";

                return $"{productName}, {id}";
            }
        }

        /// <summary>
        /// Windows device interface path (symbolic link).
        /// </summary>
        [DisplayName("Device Path")]
        [Description("Hardware device address (symbolic link)")]
        public string DevicePath { get; }

        /// <summary>
        /// USB backend/driver being used.
        /// </summary>
        [DisplayName("Backend Used")]
        [Description("USB backend used")]
        public UsbBackends BackendUsed { get; }

        /// <summary>
        /// Vendor ID (parsed from path or read from descriptor after opening).
        /// Null if unknown.
        /// </summary>
        [DisplayName("Vendor ID")]
        [Description("Vendor ID")]
        public ushort? VendorId { get; private set; }

        /// <summary>
        /// Product ID (parsed from path or read from descriptor after opening).
        /// Null if unknown.
        /// </summary>
        [DisplayName("Product ID")]
        [Description("Product ID")]
        public ushort? ProductId { get; private set; }

        /// <summary>
        /// Product name (only available after opening or if probed during discovery).
        /// </summary>
        [DisplayName("Product name")]
        [Description("Product name")]
        public string ProductName { get; private set; } = string.Empty;

        /// <summary>
        /// Serial number (only available after opening or if probed during discovery).
        /// </summary>
        [DisplayName("Serial Number")]
        [Description("Serial Number")]
        public string SerialNumber { get; private set; } = string.Empty;

        /// <summary>
        /// Gets a value indicating whether the device is currently open.
        /// </summary>
        [DisplayName("Is Open")]
        [Description("Indicates if this device is open for communication")]
        public bool IsOpen => transport.IsOpen; // transport is never null

        #endregion

        #region DFUse Memory Map

        /// <summary>
        /// Lists DFUse memory region names exposed by the device (as reported via USB string descriptors).
        /// I.e "Internal Flash", "Option Bytes", etc.
        /// </summary>
        /// <remarks>
        /// This method does not open the device or perform I/O. It only inspects cached USB descriptors.
        /// Call <see cref="Open"/> (or construct the device with <c>probeDeviceInfo=true</c>) before calling this.
        /// Returned list may contain duplicates if the device reports duplicate region names.
        /// </remarks>
        /// <returns>List of memory region names (may contain duplicates).</returns>
        /// <exception cref="InvalidOperationException">Thrown if device descriptors have not been cached yet.</exception>
        public IReadOnlyList<string> GetMemoryRegionNames()
        {
            EnsureMemoryRegionCacheInitialized();
            return new List<string>(memoryRegionNames);
        }

        /// <summary>
        /// Gets the parsed DFUse memory layout for the first memory region matching the given name.
        /// </summary>
        /// <remarks>
        /// If the device reports multiple regions with the same name, this method returns the first match.
        /// Use <see cref="GetMemoryRegions"/> to inspect all regions.
        /// </remarks>
        /// <param name="regionName">A name from <see cref="GetMemoryRegionNames"/>.</param>
        /// <returns>Parsed <see cref="MemoryLayout"/>.</returns>
        /// <exception cref="ArgumentNullException">Thrown if <paramref name="regionName"/> is null.</exception>
        /// <exception cref="ArgumentException">Thrown if <paramref name="regionName"/> is empty or not a known memory region name.</exception>
        /// <exception cref="InvalidOperationException">Thrown if device descriptors have not been cached yet.</exception>
        /// <exception cref="DfuException">Thrown if the underlying DFUse layout string cannot be parsed.</exception>
        public MemoryLayout GetMemoryRegionLayout(string regionName)
        {
            if (regionName == null)
                throw new ArgumentNullException(nameof(regionName));

            string key = regionName.Trim();

            if (key.Length == 0)
                throw new ArgumentException("Memory region name must not be empty.", nameof(regionName));

            EnsureMemoryRegionCacheInitialized();

            for (int i = 0; i < memoryRegionNames.Count; i++)
            {
                if (string.Equals(memoryRegionNames[i], key, StringComparison.OrdinalIgnoreCase))
                    return GetMemoryRegionLayoutAt(i);
            }

            throw new ArgumentException(
                $"Unknown memory region '{regionName}'. Call {nameof(GetMemoryRegionNames)}() to list available regions.",
                nameof(regionName));
        }

        /// <summary>
        /// Gets all parsed DFUse memory layouts (the device's full DFUse memory map).
        /// </summary>
        /// <remarks>
        /// The returned list preserves device enumeration order and may contain multiple layouts with the same
        /// <see cref="MemoryLayout.Name"/>.
        /// </remarks>
        /// <returns>List of memory layouts.</returns>
        /// <exception cref="InvalidOperationException">Thrown if device descriptors have not been cached yet.</exception>
        /// <exception cref="DfuException">Thrown if any underlying DFUse layout string cannot be parsed.</exception>
        public IReadOnlyList<MemoryLayout> GetMemoryRegions()
        {
            EnsureMemoryRegionCacheInitialized();

            var result = new List<MemoryLayout>(memoryRegionNames.Count);

            for (int i = 0; i < memoryRegionNames.Count; i++)
                result.Add(GetMemoryRegionLayoutAt(i));

            return result;
        }

        #endregion

        #region Events

        /// <summary>
        /// Fires on operation progress change.
        /// </summary>
        public event EventHandler<DfuProgressEventArgs> ProgressChanged;

        #endregion

        #region Device Lifecycle

        /// <summary>
        /// Opens the device's DFU interface and reads device descriptors.
        /// </summary>
        public void Open()
        {
            if (transport.IsOpen)
                return;

            transport.Open();

            try
            {
                InitializeDevice();
            }
            catch
            {
                Close();
                throw;
            }
        }

        /// <summary>
        /// Closes the device's DFU interface.
        /// </summary>
        public void Close()
        {
            transport?.Close();

            // Clear references to allow GC
            protocol = null;
            memoryOperations = null;
            flashMemoryLayout = null;
        }

        #endregion

        #region High-Level Operations

        /// <summary>
        /// Exit DFU mode and jump to application.
        /// </summary>
        /// <param name="address">Jump to this memory address. 
        /// Uses flash start address if null or omitted.</param>
        public void ExitDfuMode(uint? address = null)
        {
            ValidateOpen();
            protocol.ExitDfuMode(address ?? flashMemoryLayout.StartAddress);
        }

        /// <summary>
        /// Reads memory (Flash, RAM, Option Bytes etc.).
        /// </summary>
        /// <param name="startAddress">Start address</param>
        /// <param name="numBytes">Number of bytes to read</param>
        /// <returns>An array of bytes read</returns>
        /// <exception cref="DfuDeviceNotOpenException">Raised if device is not open</exception>
        public byte[] ReadMemory(uint startAddress, int numBytes)
        {
            ValidateOpen();
            return memoryOperations.Read(startAddress, numBytes);
        }

        /// <summary>
        /// Writes data to memory (flash memory must be erased first).
        /// </summary>
        /// <param name="data">Data to write</param>
        /// <param name="startAddress">Start address</param>
        /// <exception cref="DfuDeviceNotOpenException">Raised if device is not open</exception>
        public void WriteMemory(byte[] data, uint startAddress)
        {
            ValidateOpen();
            memoryOperations.Write(data, startAddress);
        }

        /// <summary>
        /// Erases all flash memory on the device, using a mass erase operation if specified.
        /// </summary>
        /// <exception cref="DfuDeviceNotOpenException">Raised if device is not open</exception>"
        public void EraseAllFlash()
        {
            ValidateOpen();
            memoryOperations.EraseFlash(flashMemoryLayout, PreferMassEraseForFullErase,
                timeoutMs: (int)MassEraseTimeout.TotalMilliseconds);
        }

        /// <summary>
        /// Erases flash memory blocks covering specified range.
        /// Addresses will be block-aligned as needed.
        /// </summary>
        /// <param name="startAddress">Start address for selective erase</param>
        /// <param name="endAddress">End address for selective erase</param>
        /// <exception cref="DfuDeviceNotOpenException">Raised if device is not open</exception>
        public void EraseFlashBlocks(uint startAddress, uint endAddress)
        {
            ValidateOpen();
            memoryOperations.EraseFlash(flashMemoryLayout, false, startAddress, endAddress);
        }

        /// <summary>
        /// Updates firmware (erase + write + optional verify)
        /// </summary>
        /// <remarks>Read-Modify-Write is not implemented, Erase is performed on whole blocks 
        /// as defined by the DFUse memory layout. If the layout cannot be parsed, mass erases 
        /// regardless of the eraseAllFlash parameter.</remarks>
        /// <param name="data">Firmware image</param>
        /// <param name="eraseAllFlash">True to erase entire flash before writing</param>
        /// <param name="verify">True to verify after writing</param>
        /// <param name="startAddress">Start address (null or omit for layout default)</param>
        /// <exception cref="ArgumentNullException">Raised if image is invalid</exception>
        /// <exception cref="DfuDeviceNotOpenException">Raised if device is not open</exception>
        /// <exception cref="ArgumentOutOfRangeException">Raised if address is invalid</exception>
        /// <exception cref="DfuVerificationException">Thrown when verification fails.</exception>
        public void UpdateFirmware(byte[] data, bool eraseAllFlash = false, bool verify = true, uint? startAddress = null)
        {
            if (data == null)
                throw new ArgumentNullException(nameof(data));

            if (data.Length == 0)
            {
                Debug.WriteLine("Warning: No data provided for firmware update.");
                return;
            }

            ValidateOpen();

            if (!startAddress.HasValue)
                startAddress = flashMemoryLayout.StartAddress;

            uint startU = startAddress.Value;
            ulong maxLen = (ulong)uint.MaxValue - startU + 1UL;

            if ((ulong)data.Length > maxLen)
                throw new ArgumentOutOfRangeException(nameof(data),
                    "Data length exceeds maximum supported range from start address.");

            uint endU = checked(startU + (uint)data.Length - 1);

            flashMemoryLayout.ValidateAddressRange(startU, endU);

            protocol.ResetToIdle();

            bool completed = false;

            try
            {
                if (eraseAllFlash)
                {
                    memoryOperations.EraseFlash(flashMemoryLayout, PreferMassEraseForFullErase,
                        timeoutMs: (int)MassEraseTimeout.TotalMilliseconds);
                }
                else
                {
                    memoryOperations.EraseFlash(flashMemoryLayout, false, startU, endU);
                }

                memoryOperations.Write(data, startU);

                if (verify)
                {
                    memoryOperations.Verify(data, startU);
                }

                completed = true;
            }
            finally
            {
                if (!completed && transport != null && transport.IsOpen)
                {
                    try
                    {
                        DfuStatus st = protocol.GetStatus();

                        if (st.State == DfuState.Error)
                        {
                            try { protocol.ClrStatus(); } catch { /* best-effort */ }
                            try { st = protocol.GetStatus(); } catch { /* best-effort */ }
                        }
                        if (st.State.IsAbortable())
                        {
                            try { protocol.Abort(false); } catch { /* best-effort */ }
                        }
                    }
                    catch { /* best-effort */ }
                }
            }
        }

        /// <summary>
        /// Removes read memory protection from the device, erases all flash, and resets the device.
        /// </summary>
        /// <remarks>Due to a device reset, a transport exception is expected after this operation.</remarks>
        /// <exception cref="DfuTransportException" >Raised when the device resets and becomes unresponsive, 
        /// which is expected behavior after removing read protection.</exception>
        public void RemoveReadProtection()
        {
            ValidateOpen();
            protocol.ResetToIdle();
            memoryOperations.ReadUnprotect();
        }

        #endregion

        #region Private Implementation

        private void ValidateOpen()
        {
            if (!IsOpen)
                throw new DfuDeviceNotOpenException();
        }

        // Probes device by opening, reading descriptors, and closing.
        private void ProbeDeviceDescriptors()
        {
            bool wasOpen = transport.IsOpen;

            try
            {
                if (!wasOpen)
                    transport.Open();

                //transport.Close(); //DEBUGGING

                // Read and cache descriptors
                cachedDescriptors = DescriptorReader.ReadDescriptors(transport);

                // Invalidate caches derived from descriptors.
                memoryRegionNames = null;
                memoryRegionLayoutStrings = null;
                memoryRegionLayouts = null;

                // Extract and populate basic info
                var deviceDescr = cachedDescriptors.DeviceDescriptor;
                VendorId = deviceDescr.IdVendor;
                ProductId = deviceDescr.IdProduct;
                SerialNumber = GetString(cachedDescriptors.DescriptorStrings, deviceDescr.ISerialNumber).TrimEnd('\0');
                ProductName = GetString(cachedDescriptors.DescriptorStrings, deviceDescr.IProduct).TrimEnd('\0');
            }
            finally
            {
                // Close if we opened it
                if (!wasOpen && transport.IsOpen)
                {
                    transport.Close();
                }
            }
        }

        // Initializes device by reading descriptors and setting up protocol/operations
        private void InitializeDevice()
        {
            // Use cached descriptors if available
            if (cachedDescriptors == null)
            {
                ProbeDeviceDescriptors();
            }

            DescriptorSet descriptors = cachedDescriptors;

            try 
            {
                // this will enumerate and cache memory regions, takes only a few ms.
                var flashLayoutName = GetMemoryRegionNames().FirstOrDefault(
                    name => name.IndexOf("Flash", StringComparison.OrdinalIgnoreCase) >= 0);

                flashMemoryLayout = GetMemoryRegionLayout(flashLayoutName);
            }
            catch (Exception)
            {
                // If the device doesn't provide a DFUse layout string, fall back to "fallback layout".
                ProgressChanged?.Invoke(this, new DfuProgressEventArgs(0, 1,
                    "WARNING: Flash memory layout parsing failed; using fallback layout. " +
                    "Full erase will use mass erase."));
                flashMemoryLayout = MemoryLayoutProvider.CreateFallbackFlashLayout();
            }

            // initialize protocol handler
            protocol = new DfuProtocolHandler(transport, descriptors.DescriptorStrings);

            // initialize flash operations
            memoryOperations = new DfuMemoryOperations(protocol, descriptors.DfuDescriptor);
            memoryOperations.ProgressChanged += (s, e) => ProgressChanged?.Invoke(this, e);
        }

        private static string GetString(IReadOnlyList<string> strings, int idx)
        {
            if (strings == null
                || idx <= 0
                || (uint)idx >= (uint)strings.Count)
                return string.Empty;

            return strings[idx] ?? string.Empty;
        }

        private void EnsureMemoryRegionCacheInitialized()
        {
            if (memoryRegionNames != null && memoryRegionLayoutStrings != null)
                return;

            if (cachedDescriptors == null)
                throw new InvalidOperationException(
                    "Device descriptors are not cached. Call Open() first " +
                    "or construct the device with probeDeviceInfo=true.");

            var strings = cachedDescriptors.DescriptorStrings;

            var names = new List<string>();
            var layouts = new List<string>();

            if (strings != null)
            {
                for (int i = 0; i < strings.Count; i++)
                {
                    string raw = strings[i];
                    if (string.IsNullOrEmpty(raw))
                        continue;

                    string s = raw.TrimEnd('\0').Trim();
                    if (s.Length == 0)
                        continue;

                    // DFUse memory map strings start with '@' (e.g., "@Internal Flash  /0x08000000/...")
                    if (s[0] != '@')
                        continue;

                    int firstSlash = s.IndexOf('/');
                    if (firstSlash <= 1)
                        continue;

                    string name = s.Substring(1, firstSlash - 1).Trim();                    

                    // Do not attempt to make names unique (unlikely duplicates are returned as-is).
                    names.Add(name);
                    layouts.Add(s);
                }
            }

            memoryRegionNames = names;
            memoryRegionLayoutStrings = layouts;
            memoryRegionLayouts = null;
        }

        private void EnsureMemoryRegionLayoutsCacheInitialized()
        {
            if (memoryRegionLayouts != null)
                return;

            EnsureMemoryRegionCacheInitialized();

            memoryRegionLayouts = new List<MemoryLayout>(memoryRegionLayoutStrings.Count);
            for (int i = 0; i < memoryRegionLayoutStrings.Count; i++)
                memoryRegionLayouts.Add(null);
        }

        private MemoryLayout GetMemoryRegionLayoutAt(int index)
        {
            EnsureMemoryRegionLayoutsCacheInitialized();

            if ((uint)index >= (uint)memoryRegionLayoutStrings.Count)
                throw new ArgumentOutOfRangeException(nameof(index));

            MemoryLayout layout = memoryRegionLayouts[index];
            if (layout != null)
                return layout;

            string layoutDescr = memoryRegionLayoutStrings[index];

            try
            {
                layout = DfuseLayoutStringParser.ParseLayout(layoutDescr);
            }
            catch (Exception ex)
            {
                string name = (memoryRegionNames != null && (uint)index < (uint)memoryRegionNames.Count)
                    ? memoryRegionNames[index]
                    : "Unknown";

                throw new DfuException($"Failed to parse DFUse memory region '{name}': {ex.Message}", ex);
            }

            memoryRegionLayouts[index] = layout;
            return layout;
        }

        #endregion

        #region ToString

        /// <inheritdoc />
        public override string ToString() => ToString("", ": ", Environment.NewLine);

        /// <summary>
        /// Returns a string representation of the object with customizable separators between property names and
        /// values.
        /// </summary>
        /// <remarks>This method formats the object's properties as key-value pairs, allowing
        /// customization of the output format by specifying separators. The method is useful for generating readable or
        /// machine-parsable representations of the object's state.</remarks>
        /// <param name="prefixSeparator">The string to insert before each property name in the output.</param>
        /// <param name="keyValueSeparator">The string to insert between each property name and its value.</param>
        /// <param name="suffixSeparator">The string to append after each property-value pair.</param>
        /// <returns>A string that contains the object's properties and their values, formatted using the specified separators.</returns>
        public string ToString(string prefixSeparator, string keyValueSeparator, string suffixSeparator)
        {
            StringBuilder sb = new StringBuilder();

            void Append(string name, object value)
            {
                var formattedValue = value is ushort us ? $"0x{us:X4}" : value?.ToString() ?? string.Empty;
                sb.Append(prefixSeparator).Append(name)
                  .Append(keyValueSeparator).Append(formattedValue)
                  .Append(suffixSeparator);
            }

            Append(nameof(ProductName), ProductName);
            Append(nameof(DisplayName), DisplayName);
            Append(nameof(SerialNumber), SerialNumber);
            Append(nameof(VendorId), VendorId);
            Append(nameof(ProductId), ProductId);
            // Since UsbBackends is a [Flags] enum, use Enum.GetName to get single name
            Append(nameof(BackendUsed), Enum.GetName(typeof(UsbBackends), BackendUsed));
            Append(nameof(DevicePath), DevicePath);

            return sb.ToString().Trim();
        }

        #endregion

        #region IDisposable

        /// <summary>
        /// Disposes the device and releases resources.
        /// </summary>
        public void Dispose()
        {
            Dispose(true);
            GC.SuppressFinalize(this);
        }

        private void Dispose(bool disposing)
        {
            if (disposing)
            {
                Close();
                transport?.Dispose();
            }
        }

        #endregion
    }
}

