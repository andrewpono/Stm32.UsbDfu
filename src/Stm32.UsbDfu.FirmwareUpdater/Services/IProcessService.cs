

namespace Anp.Stm32.UsbDfu.FirmwareUpdater.Services
{
    public interface IProcessService
    {
        void OpenFolder(string folderPath);

        void OpenFile(string filePath);
    }
}
