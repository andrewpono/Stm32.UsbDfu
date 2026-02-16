using System;

namespace Anp.Stm32.UsbDfu.FirmwareUpdater.Services
{
    public interface IDispatcherService
    {
        void Invoke(Action action);

        void BeginInvoke(Action action);
    }
}
