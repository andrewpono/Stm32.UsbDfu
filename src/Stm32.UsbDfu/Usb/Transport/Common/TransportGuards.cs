using Anp.Stm32.UsbDfu.Configuration;
using Anp.Stm32.UsbDfu.Exceptions;
using System;
using System.ComponentModel;
using System.Runtime.InteropServices;


namespace Anp.Stm32.UsbDfu.Usb.Transport.Common
{
    /// <summary>
    /// Small guard helpers that throw <see cref="DfuTransportException"/> with consistent context.
    /// Intended to reduce boilerplate in transport implementations.
    /// </summary>
    internal static class TransportGuards
    {
        /// <summary>
        /// Throws a <see cref="DfuTransportException"/> if <paramref name="success"/> is false.
        /// Uses <see cref="Marshal.GetLastWin32Error"/> and wraps it in <see cref="Win32Exception"/>.
        /// </summary>
        internal static void ThrowIfFalse(
            bool success,
            UsbBackends backend,
            string devicePath,
            string operation,
            string message,
            Action cleanup = null)
        {
            if (success)
                return;

            // Capture error before cleanup (cleanup may call P/Invokes and overwrite LastError).
            int err = Marshal.GetLastWin32Error();

            try { cleanup?.Invoke(); } catch { }

            throw new DfuTransportException(
                backend,
                devicePath,
                operation,
                message,
                new Win32Exception(err),
                err);
        }

        /// <summary>
        /// Throws a <see cref="DfuTransportException"/> if <paramref name="success"/> is false.
        /// Uses provided <paramref name="innerException"/> and <paramref name="errorCode"/>.
        /// </summary>
        internal static void ThrowIfFalse(
            bool success,
            UsbBackends backend,
            string devicePath,
            string operation,
            string message,
            Exception innerException,
            int? errorCode,
            Action cleanup = null)
        {
            if (success)
                return;

            try { cleanup?.Invoke(); } catch { }

            throw new DfuTransportException(
                backend,
                devicePath,
                operation,
                message,
                innerException,
                errorCode);
        }

        /// <summary>
        /// Throws a <see cref="DfuTransportException"/> if <paramref name="result"/> is negative.
        /// Intended for native APIs that return negative error codes (e.g., libusb).
        /// </summary>
        internal static void ThrowIfNegative(
            int result,
            UsbBackends backend,
            string devicePath,
            string operation,
            string message,
            Exception innerException = null,
            Action cleanup = null)
        {
            if (result >= 0)
                return;

            try { cleanup?.Invoke(); } catch { }

            throw new DfuTransportException(
                backend,
                devicePath,
                operation,
                message,
                innerException,
                result);
        }
    }
}
