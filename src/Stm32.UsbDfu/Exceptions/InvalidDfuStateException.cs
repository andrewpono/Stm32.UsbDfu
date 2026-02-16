using Anp.Stm32.UsbDfu.Dfu.Protocol;
using System;
#if NETFRAMEWORK
using System.Runtime.Serialization;
#endif


namespace Anp.Stm32.UsbDfu.Exceptions
{
    /// <summary>
    /// Exception thrown when the device reports a DFU state different 
    /// from the one required to continue an operation.
    /// </summary>
#if NETFRAMEWORK
    [Serializable]
#endif
    public sealed class InvalidDfuStateException : DfuException
    {
        /// <summary>
        /// Initializes a new instance of the <see cref="InvalidDfuStateException"/> class.
        /// </summary>
        /// <remarks><see cref="DfuState"/> is internal, do not expose as type.</remarks>
        /// <param name="expected">The expected DFU state.</param>
        /// <param name="actual">The actual DFU state reported by the device.</param>
        internal InvalidDfuStateException(DfuState expected, DfuState actual)
            : base($"DFU state {expected} wasn't reached, device returned {actual}.")
        {
        }

        /// <summary>
        /// Initializes a new instance of the <see cref="InvalidDfuStateException"/> class 
        /// with additional error detail.
        /// </summary>
        /// <param name="expected">The expected DFU state.</param>
        /// <param name="actual">The actual DFU state reported by the device.</param>
        /// <param name="error">A device-provided error message, when available.</param>
        internal InvalidDfuStateException(DfuState expected, DfuState actual, string error)
            : base($"DFU state {expected} wasn't reached, device returned {actual} (reason: {error}).")
        {
        }

#if NETFRAMEWORK
        private InvalidDfuStateException(SerializationInfo info, StreamingContext context)
            : base(info, context) { }
#endif
    }
}

