using Anp.Stm32.UsbDfu.Events;
using System;


namespace Anp.Stm32.UsbDfu.Cli
{
    internal sealed class ConsoleProgressReporter
    {
        private readonly object _gate = new object();
        private int? _lastPercent = null;
        private string _lastStage = null;
        private string _lastMessage = null;
        private bool _lastWasIndeterminate = false;

        public void OnProgress(object sender, DfuProgressEventArgs e)
        {
            if (e == null)
                return;

            lock (_gate)
            {
                string stagePrefix = string.IsNullOrWhiteSpace(e.Stage)
                    ? string.Empty
                    : "[" + e.Stage + "] ";

                if (e.IsIndeterminate)
                {
                    bool stageChanged = !string.Equals(e.Stage, _lastStage, StringComparison.Ordinal);
                    bool messageChanged = !string.Equals(e.Message, _lastMessage, StringComparison.Ordinal);
                    bool modeChanged = !_lastWasIndeterminate;

                    if (!stageChanged && !messageChanged && !modeChanged)
                        return;

                    _lastStage = e.Stage;
                    _lastMessage = e.Message;
                    _lastPercent = null;
                    _lastWasIndeterminate = true;

                    Console.WriteLine(stagePrefix + e.Message);
                    return;
                }

                bool changed = false;

                if (_lastWasIndeterminate)
                {
                    _lastWasIndeterminate = false;
                    changed = true;
                }

                int currentPercent = e.Percentage.GetValueOrDefault();
                if (_lastPercent != currentPercent) 
                {
                    _lastPercent = currentPercent;
                    changed = true;
                }

                if (!string.Equals(e.Stage, _lastStage, StringComparison.Ordinal))
                {
                    _lastStage = e.Stage;
                    changed = true;
                }

                if (!string.Equals(e.Message, _lastMessage, StringComparison.Ordinal))
                {
                    _lastMessage = e.Message;
                    changed = true;
                }

                if (!changed)
                    return;

                Console.WriteLine(stagePrefix + currentPercent.ToString().PadLeft(3) + "% " + e.Message);
            }
        }
    }
}
