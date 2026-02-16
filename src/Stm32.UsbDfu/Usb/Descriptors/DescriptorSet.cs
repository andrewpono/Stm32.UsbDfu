using System.Collections.Generic;


namespace Anp.Stm32.UsbDfu.Usb.Descriptors
{
    // Container for all relevant descriptors read from the device (DTO).
    // Not using most descriptors, just a subset needed for DFU operations.
    internal sealed class DescriptorSet
    {
        // Contains device information
        internal DeviceDescriptor DeviceDescriptor { get; }

        // Contains DFU parameters
        internal FunctionalDescriptor DfuDescriptor { get; }

        // ST DFU devices use string descriptors to indicate memory layout etc.
        internal IReadOnlyList<string> DescriptorStrings { get; }

        internal DescriptorSet(
            DeviceDescriptor deviceDescriptor,
            FunctionalDescriptor functionalDescriptor,
            List<string> descriptorStrings)
        {
            DeviceDescriptor = deviceDescriptor;
            DfuDescriptor = functionalDescriptor;
            DescriptorStrings = descriptorStrings ?? new List<string>();
        }
    }
}

