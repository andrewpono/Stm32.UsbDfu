using System;
#if NETFRAMEWORK
using System.Runtime.Serialization;
#endif


namespace Anp.Stm32.UsbDfu.Exceptions
{
    /// <summary>
    /// Exception thrown when firmware verification fails after a write operation.
    /// </summary>
    /// <remarks>
    /// This exception provides detailed information about the mismatch location
    /// to aid in debugging flash memory or timing issues.
    /// </remarks>
#if NETFRAMEWORK
    [Serializable]
#endif
    public sealed class DfuVerificationException : DfuException
    {
        /// <summary>
        /// Offset of the first mismatch, if applicable.
        /// </summary>
        public int? MismatchOffset { get; }

        /// <summary>
        /// Address of the first mismatch, if applicable.
        /// </summary>
        public uint? MismatchAddress { get; }

        /// <summary>
        /// Initializes a new instance of the <see cref="DfuVerificationException"/> class.
        /// </summary>
        /// <param name="message">Message string</param>
        /// <param name="offset">Offset of the first mismatch, if applicable</param>
        /// <param name="address">Address of the first mismatch, if applicable</param>
        internal DfuVerificationException(string message, int? offset = null, uint? address = null)
            : base(message)
        {
            MismatchOffset = offset;
            MismatchAddress = address;
        }

#if NETFRAMEWORK
        private DfuVerificationException(SerializationInfo info, StreamingContext context)
            : base(info, context)
        {
            MismatchOffset = (int?)info.GetValue(nameof(MismatchOffset), typeof(int?));
            MismatchAddress = (uint?)info.GetValue(nameof(MismatchAddress), typeof(uint?));
        }

        /// <inheritdoc/>
        public override void GetObjectData(SerializationInfo info, StreamingContext context)
        {
            if (info == null)
                throw new ArgumentNullException(nameof(info));
            base.GetObjectData(info, context);
            info.AddValue(nameof(MismatchOffset), MismatchOffset, typeof(int?));
            info.AddValue(nameof(MismatchAddress), MismatchAddress, typeof(uint?));
        }
#endif
    }
}

