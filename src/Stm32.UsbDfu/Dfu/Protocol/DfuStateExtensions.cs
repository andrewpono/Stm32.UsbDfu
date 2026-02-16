namespace Anp.Stm32.UsbDfu.Dfu.Protocol
{
    internal static class DfuStateExtensions
    {
        /// <summary>
        /// Determines if the state permits executing an Abort command.
        /// </summary>
        /// <param name="state"></param>
        /// <returns>True if abortable</returns>
        internal static bool IsAbortable(this DfuState state)
        {
            // nothing is aborted when already in idle
            return //(state == State.Idle) ||
                (state == DfuState.DnloadSync) ||
                (state == DfuState.DnloadIdle) ||
                (state == DfuState.ManifestSync) ||
                (state == DfuState.UploadIdle);
        }

        /// <summary>
        /// Determines if the state is an Application state, i.e. the device needs reconfiguration
        /// before any other DFU operation can be performed.
        /// </summary>
        /// <param name="state"></param>
        /// <returns></returns>
        internal static bool IsAppState(this DfuState state)
        {
            return (state < DfuState.Idle);
        }
    }
}

