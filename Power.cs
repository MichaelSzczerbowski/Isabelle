using System;
using System.Windows;

namespace IslandPlayer
{
    /// <summary>
    /// Oszczędzanie baterii: na laptopie bez zasilacza (albo z włączonym oszczędzaniem baterii w Windows)
    /// Isabelle zwalnia animacje tła, wyłącza śnieg i animowaną ikonkę. Stan sprawdzany raz na kilka sekund.
    /// </summary>
    public static class Power
    {
        private static DateTime _checked = DateTime.MinValue;
        private static bool _saving;

        public static bool Saving
        {
            get
            {
                if ((DateTime.UtcNow - _checked).TotalSeconds < 5) return _saving;
                _checked = DateTime.UtcNow;
                try
                {
                    var st = System.Windows.Forms.SystemInformation.PowerStatus;
                    bool onBattery = st.PowerLineStatus == System.Windows.Forms.PowerLineStatus.Offline;
                    _saving = App.Config != null && App.Config.BatterySaver && onBattery;
                }
                catch { _saving = false; }
                return _saving;
            }
        }
    }
}
