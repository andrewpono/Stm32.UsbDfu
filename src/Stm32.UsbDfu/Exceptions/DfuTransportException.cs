using Anp.Stm32.UsbDfu.Configuration;
using System;
#if NETFRAMEWORK
using System.Runtime.Serialization;
#endif


namespace Anp.Stm32.UsbDfu.Exceptions
{
    /// <summary>
    /// Represents failures in the USB transport layer (driver, device handle, control transfer, descriptor read).
    /// </summary>
#if NETFRAMEWORK
    [Serializable]
#endif
    public sealed class DfuTransportException : DfuException
    {
        /// <summary>
        /// Gets the USB backend implementation used by this instance.
        /// </summary>
        public UsbBackends Backend { get; }

        /// <summary>
        /// Gets the system path that uniquely identifies the device.
        /// </summary>
        public string DevicePath { get; }

        /// <summary>
        /// Gets the name of the operation associated with this instance.
        /// </summary>
        public string Operation { get; }

        /// <summary>
        /// Optional error code. On Windows this can be Win32 error; on libusb this is often a negative rc.
        /// </summary>
        public int? NativeErrorCode { get; }

        internal DfuTransportException(
            UsbBackends backend,
            string devicePath,
            string operation,
            string message,
            Exception innerException = null,
            int? nativeErrorCode = null)
            : base(FormatMessage(backend, devicePath, operation, message, nativeErrorCode), innerException)
        {
            Backend = backend;
            DevicePath = devicePath ?? string.Empty;
            Operation = operation ?? string.Empty;
            NativeErrorCode = nativeErrorCode;
        }

        private static string FormatMessage(
            UsbBackends backend,
            string devicePath,
            string operation,
            string message,
            int? nativeErrorCode)
        {
            string path = string.IsNullOrEmpty(devicePath) ? "<unknown>" : devicePath;
            string op = string.IsNullOrEmpty(operation) ? "<operation>" : operation;
            string msg = string.IsNullOrEmpty(message) ? "Transport operation failed." : message;
            string code = nativeErrorCode.HasValue ? $" (code={nativeErrorCode.Value})" : string.Empty;

            return $"{backend} transport error during {op}{code}. Path: '{path}'. {msg}";
        }

#if NETFRAMEWORK
        private DfuTransportException(SerializationInfo info, StreamingContext context)
            : base(info, context)
        {
            Backend = (UsbBackends)info.GetInt32(nameof(Backend));
            DevicePath = info.GetString(nameof(DevicePath)) ?? string.Empty;
            Operation = info.GetString(nameof(Operation)) ?? string.Empty;
            NativeErrorCode = (int?)info.GetValue(nameof(NativeErrorCode), typeof(int?));
        }

        /// <inheritdoc/>
        public override void GetObjectData(SerializationInfo info, StreamingContext context)
        {
            if (info == null)
                throw new ArgumentNullException(nameof(info));

            base.GetObjectData(info, context);

            info.AddValue(nameof(Backend), (int)Backend);
            info.AddValue(nameof(DevicePath), DevicePath);
            info.AddValue(nameof(Operation), Operation);
            info.AddValue(nameof(NativeErrorCode), NativeErrorCode, typeof(int?));
        }
#endif
    }
}

