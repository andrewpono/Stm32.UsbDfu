using System.Diagnostics;
using System.Runtime.InteropServices;


namespace Anp.Stm32.UsbDfu.FirmwareUpdater.Services
{
    public sealed class ClipboardService : IClipboardService
    {
        public void SetText(string text)
        {
            if (string.IsNullOrEmpty(text))
                return;

            try
            {
                System.Windows.Clipboard.SetText(text);
            }
            catch (ExternalException ex)
            {
                Debug.WriteLine(ex);
            }
        }
    }
}
