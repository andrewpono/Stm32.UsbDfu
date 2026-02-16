using System;
#if NETFRAMEWORK
using System.Runtime.Serialization;
#endif


namespace Anp.Stm32.UsbDfu.Exceptions
{
    /// <summary>
    /// DFU operation attempted on a device that is not opened.
    /// </summary>
#if NETFRAMEWORK
    [Serializable]
#endif
    public sealed class DfuDeviceNotOpenException : DfuException
    {
        /// <summary>
        /// Initializes a new instance of the <see cref="DfuDeviceNotOpenException"/> class.
        /// </summary>
        internal DfuDeviceNotOpenException(string operationLabel = "DFU")
            : base($"Device is not opened. Call Open() before {operationLabel} operation.") { }

#if NETFRAMEWORK
        private DfuDeviceNotOpenException(SerializationInfo info, StreamingContext context)
            : base(info, context) { }
#endif
    }
}

