using System;
#if NETFRAMEWORK
using System.Runtime.Serialization;
#endif


namespace Anp.Stm32.UsbDfu.Exceptions
{
    /// <summary>
    /// DFU-specific exception base class.
    /// </summary>
#if NETFRAMEWORK
    [Serializable]
#endif
    public class DfuException : Exception
    {
        /// <summary>
        /// Initializes a new instance of the <see cref="DfuException"/> class.
        /// </summary>
        /// <param name="message">Message string</param>       
        internal DfuException(string message) : base(message) { }

        /// <summary>
        /// Initializes a new instance of the <see cref="DfuException"/> class.
        /// </summary>
        /// <param name="message">Message string</param>
        /// <param name="inner">Inner exception</param>
        internal DfuException(string message, Exception inner) : base(message, inner) { }

#if NETFRAMEWORK
        /// <summary>
        /// Initializes a new instance of the <see cref="DfuException"/> class with serialized data.
        /// </summary>
        /// <param name="info">Serialization Info</param>
        /// <param name="context">Streaming Context</param>
        protected DfuException(SerializationInfo info, StreamingContext context)
            : base(info, context) { }
#endif
    }
}

