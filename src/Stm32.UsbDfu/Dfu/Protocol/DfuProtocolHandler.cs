using Anp.Stm32.UsbDfu.Exceptions;
using Anp.Stm32.UsbDfu.Usb.Transport;
using Anp.Stm32.UsbDfu.Utilities;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading;


namespace Anp.Stm32.UsbDfu.Dfu.Protocol
{
    /// <summary>
    /// Handles low-level DFU protocol operations (state management, control transfers, etc.)
    /// Naming follows the USB DFU specification for consistency.
    /// </summary>
    internal sealed class DfuProtocolHandler
    {
        private readonly IUsbTransport transport;
        private readonly List<string> descriptorStrings;

        internal DfuProtocolHandler(IUsbTransport transport, IEnumerable<string> descriptorStrings)
        {
            this.transport = transport ?? throw new ArgumentNullException(nameof(transport));
            this.descriptorStrings = descriptorStrings?.ToList() ?? new List<string>();
        }

        #region DFU Class Requests

        internal DfuStatus GetStatus()
        {
            byte[] indata = transport.ControlTransfer(DfuRequest.GetStatus, 0, DfuStatus.Size);

            //Debug.WriteLine($"GetStatus returned data: {BitConverter.ToString(indata)}");

            return indata.ToStruct<DfuStatus>();
        }

        internal void ClrStatus()
        {
            transport.ControlTransfer(DfuRequest.ClrStatus);
        }

        internal void Dnload(ushort blockNumber, byte[] block, int? timeoutMs = null)
        {
            transport.ControlTransfer(DfuRequest.Dnload, blockNumber, block);
            var status = WaitWhileBusy(timeoutMs: timeoutMs);
            if (block.Length == 0)
            {
                // zero-length download triggers manifestation (exit DFU)
                VerifyState(status, DfuState.ManifestSync, DfuState.Manifest);
            }
            else
            {
                // some devices may go to idle directly
                VerifyState(status, DfuState.DnloadIdle, DfuState.Idle);
            }
        }

        internal byte[] Upload(ushort blockNumber, int length)
        {
            return transport.ControlTransfer(DfuRequest.Upload, blockNumber, length);
            // No need to verify state, per spec.
        }

        internal void Abort(bool verifyIdle = true)
        {
            transport.ControlTransfer(DfuRequest.Abort);
            if (verifyIdle)
            {
                DfuStatus status = GetStatus();
                VerifyState(status, DfuState.Idle);
            }
        }

        // not using the detach, the device has to be in dfu mode already
        //internal void Detach()
        //{
        //    UsbDevice.ControlTransfer(Request.Detach);
        //}

        #endregion

        #region DFUse Extension Commands (Introduced by STMicroelectronics)

        /// <summary>
        /// Special commands executed via Dnload with block number 0.
        /// </summary>
        internal enum DfuseCommandCode : byte
        {
            GetCommands = 0x00,
            SetAddress = 0x21,
            Erase = 0x41,
            ReadUnprotect = 0x92,
        }

        /// <summary>
        /// Sets the address pointer for upcoming transfers and verifies idle state.
        /// </summary>
        internal void SetAddressPointer(uint address)
        {
            byte[] data = ComposeAddressedCommand(DfuseCommandCode.SetAddress, address);
            Dnload(0, data);
        }

        /// <summary>
        /// Erases memory block at specified address or entire flash.
        /// </summary>
        internal void Erase(bool massErase, uint address = 0, int? timeoutMs = null)
        {
            byte[] data = ComposeAddressedCommand(DfuseCommandCode.Erase, address);

            if (massErase)
            {
                Array.Resize(ref data, 1);

                int effectiveTimeout = timeoutMs ?? DfuConstants.MaximumOperationTimeoutMs;

                // Set extended timeout once before erase operation:
                // Upon receiving Dnload+GetStatus command, bootloader starts flash erase.
                // Flash erase operations disable interrupts globally, so The USB peripheral
                // cannot respond while flash operations are in progress. This violates the DFU spec.
                // WinUSB and LibUSB default control transfer timeout is 5 sec, mass erase can take longer.
                transport.SetControlTransferTimeout(effectiveTimeout);
                try
                {
                    Dnload(0, data, effectiveTimeout);  // Pass timeout to polling loop
                }
                finally
                {
                    transport.SetControlTransferTimeout(transport.DefaultTransferTimeoutMs);
                }
            }
            else
            {
                Dnload(0, data);  // No extended timeout needed
            }
        }

        /// <summary>
        /// Disables read protection, allowing memory readout and reprogramming.
        /// Erases the entire flash and resets the device in HW.
        /// </summary>
        internal void ReadUnprotect(int? timeoutMs = null)
        {
            //byte[] data = ComposeAddressedCommand(DfuseCommandCode.ReadUnprotect, 0);
            byte[] data = new byte[] { (byte)DfuseCommandCode.ReadUnprotect };

            int effectiveTimeout = timeoutMs ?? DfuConstants.MaximumOperationTimeoutMs;

            // This performs mass erase, increase timeout.
            transport.SetControlTransferTimeout(effectiveTimeout);
            try
            {
                Dnload(0, data, effectiveTimeout);  // Pass timeout to polling loop
            }
            finally
            {
                transport.SetControlTransferTimeout(transport.DefaultTransferTimeoutMs);
            }
        }

        private static byte[] ComposeAddressedCommand(DfuseCommandCode cmd, uint address)
        {
            byte[] data = new byte[5];
            data[0] = (byte)cmd;
            data[1] = (byte)address;
            data[2] = (byte)(address >> 8);
            data[3] = (byte)(address >> 16);
            data[4] = (byte)(address >> 24);
            return data;
        }

        /// <summary>
        /// Exits DFU mode and jumps to application code at specified address
        /// </summary>
        /// <param name="address">Application entry point address</param>
        /// <remarks>
        /// This performs the DFU manifestation sequence:
        /// 1. Reset to idle state
        /// 2. Set address pointer to application entry
        /// 3. Send zero-length download to trigger manifestation
        /// 4. Device will reset and jump to application
        /// </remarks>
        internal void ExitDfuMode(uint address)
        {
            ResetToIdle();

            // Set address pointer to application entry point
            SetAddressPointer(address);

            // Zero-length download triggers manifestation
            Dnload(0, Array.Empty<byte>());
        }

        #endregion

        #region State Management

        /// <summary>
        /// Check for error status, and perform ClrStatus when in error state.
        /// AN3156 explicitly says host should clear errors 
        /// and keep getting status until device returns to dfuIDLE.
        /// </summary>
        internal DfuStatus ClearErrors()
        {
            var sw = Stopwatch.StartNew();
            DfuStatus status = GetStatus();

            while (status.State == DfuState.Error)
            {
                // if requested poll interval exceeds timeout, something is wrong anyway.
                if (sw.ElapsedMilliseconds > DfuConstants.StatusPollTimeoutMs)
                    throw new TimeoutException($"DFU Clear Status operation timed out");

                int sleep = status.PollTimeout <= 0
                    ? DfuConstants.MinimumPollIntervalMs
                    : status.PollTimeout;

                Thread.Sleep(sleep);

                ClrStatus();
                status = GetStatus();
            }

            return status;
        }

        /// <summary>
        /// Reset the DFU interface to initial idle status.
        /// </summary>
        internal void ResetToIdle()
        {
            var status = ClearErrors();

            if (status.State.IsAbortable())
            {
                Abort(false);
                status = GetStatus();
            }

            VerifyState(status, DfuState.Idle);
        }

        /// <summary>
        /// Waits while device is in busy state up to the specified timeout.
        /// </summary>
        internal DfuStatus WaitWhileBusy(DfuState busyState = DfuState.DnloadBusy, int? timeoutMs = null)
        {
            int effectiveTimeoutMs = timeoutMs ?? DfuConstants.StatusPollTimeoutMs;

            if (effectiveTimeoutMs <= 0)
                effectiveTimeoutMs = DfuConstants.StatusPollTimeoutMs;

            var sw = Stopwatch.StartNew();
            DfuStatus status = GetStatus();

            //Debug.WriteLine($"First status read state: {status.State}");

            bool IsStillBusy(DfuState state)
            {
                if (state == busyState)
                    return true;

                // DFU nuance:
                // SYNC states are reached immediately on request receipt, and the first GETSTATUS
                // should return BUSY/IDLE (because bState is the post-response state).
                // If bootloader still reports SYNC via GETSTATUS; treat it as "busy" so we keep polling.
                if (busyState == DfuState.DnloadBusy && state == DfuState.DnloadSync)
                    return true;

                // Symmetry for manifestation WaitWhileBusy(DfuState.Manifest):
                if (busyState == DfuState.Manifest && state == DfuState.ManifestSync)
                    return true;

                return false;
            }

            while (IsStillBusy(status.State))
            {
                // Never sleep less than minimum poll interval, avoid busy looping.
                var sleep = Math.Max(DfuConstants.MinimumPollIntervalMs, status.PollTimeout);

                //Debug.WriteLine($"Poll Timeout: {sleep}");

                Thread.Sleep(sleep);

                if (sw.ElapsedMilliseconds > effectiveTimeoutMs)
                    throw new TimeoutException($"DFU operation timed out while waiting for state {busyState}.");

                // This may block on long bootloader operations and time out,
                // throwing before the main timeout kicks in, even if timeouts are the same.
                try
                {
                    status = GetStatus();
                }
                catch (DfuTransportException)
                {
                    // Preserve transport-layer failures (don't hide the type).
                    throw;
                }
                catch (Exception ex)
                {
                    // Device likely reset or disconnected
                    throw new DfuException("Device may have disconnected while busy.", ex);
                }
            }

            return status;
        }

        /// <summary>
        /// Verifies that the device is in the expected state.
        /// </summary>
        internal void VerifyState(DfuStatus status, DfuState expectedState) =>
            VerifyState(status, expectedState, expectedState);

        /// <summary>
        /// Verifies that the device is in one of the expected states.
        /// </summary>
        internal void VerifyState(DfuStatus status, DfuState expectedState, DfuState expectedStateAlt)
        {
            if (status.State == expectedState || status.State == expectedStateAlt)
                return;

            if (status.State == DfuState.Error)
            {
                throw new InvalidDfuStateException(expectedState, status.State, GetErrorString(status));
            }
            else
            {
                throw new InvalidDfuStateException(expectedState, status.State);
            }
        }

        #endregion

        #region Helper Methods

        private string GetErrorString(DfuStatus status)
        {
            // Per DFU spec, only the vendor-specific error code may have an
            // associated string descriptor, other errors are just enums.
            if (status.Error == DfuError.Vendor)
            {
                // DFU spec allows vendor-specific error codes to be
                // accompanied by a string descriptor for more details.
                string vendorErrorString = GetStringAtIndex(status.iString);

                // ST does not seem to provide a string descriptor for vendor errors.
                // Instead, some scenarios are detailed in the spec.
                return string.IsNullOrEmpty(vendorErrorString)
                    // AN3156 mentions "device protection enabled" as the only vendor-specific error scenario.
                    ? "Vendor error: Flash memory read protection may be enabled"
                    : $"Vendor error: {vendorErrorString}";
            }
            else if (status.Error == DfuError.Target)
            {
                // AN3156 mentions wrong address as the only reason for Target error.
                return "Target error: Memory address may be wrong or unsupported";
            }
            else
            {
                return status.Error.ToString();
            }
        }

        private string GetStringAtIndex(int idx)
        {
            // Per USB spec, string index 0 is reserved for language ID table.
            if (idx <= 0 || idx >= descriptorStrings.Count)
                return string.Empty;

            return descriptorStrings[idx] ?? string.Empty;
        }

        #endregion
    }
}

