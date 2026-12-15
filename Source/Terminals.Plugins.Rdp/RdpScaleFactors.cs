using System;
using System.Runtime.InteropServices;

namespace Terminals.Connections
{
    /// <summary>
    /// Display scaling passed to the remote session, so the remote desktop has the same scale as the local one.
    /// Without it the remote desktop of DPI aware Terminals is rendered at 100 % and looks tiny on scaled display.
    /// </summary>
    internal class RdpScaleFactors
    {
        internal const int DEFAULT_DPI = 96;

        private const int MINIMUM_DESKTOP_SCALE = 100;

        private const int MAXIMUM_DESKTOP_SCALE = 500;

        private RdpScaleFactors(uint desktopScaleFactor, uint deviceScaleFactor)
        {
            this.DesktopScaleFactor = desktopScaleFactor;
            this.DeviceScaleFactor = deviceScaleFactor;
        }

        /// <summary>
        /// Scale of the remote desktop in percent (100 - 500).
        /// </summary>
        internal uint DesktopScaleFactor { get; private set; }

        /// <summary>
        /// Scale of the remote device, Remote Desktop accepts only 100, 140 or 180 percent.
        /// </summary>
        internal uint DeviceScaleFactor { get; private set; }

        /// <summary>
        /// Returns true, if the local display is scaled and the scale has to be sent to the remote session.
        /// </summary>
        internal bool IsScaled
        {
            get { return this.DesktopScaleFactor > MINIMUM_DESKTOP_SCALE; }
        }

        internal static RdpScaleFactors FromDpi(int dpi)
        {
            int scale = (int)Math.Round(dpi * 100.0 / DEFAULT_DPI);
            scale = Math.Max(MINIMUM_DESKTOP_SCALE, Math.Min(MAXIMUM_DESKTOP_SCALE, scale));
            return new RdpScaleFactors((uint)scale, ResolveDeviceScaleFactor(scale));
        }

        private static uint ResolveDeviceScaleFactor(int desktopScale)
        {
            if (desktopScale >= 175)
                return 180;

            if (desktopScale >= 125)
                return 140;

            return 100;
        }

        /// <summary>
        /// Assigns the scale to the client before it connects, returns false, if the client doesn't support it.
        /// </summary>
        internal bool ApplyTo(object clientOcx)
        {
            var settings = clientOcx as IMsRdpExtendedSettings;
            if (settings == null)
                return false;

            object desktopScale = this.DesktopScaleFactor;
            settings.set_Property("DesktopScaleFactor", ref desktopScale);
            object deviceScale = this.DeviceScaleFactor;
            settings.set_Property("DeviceScaleFactor", ref deviceScale);
            return true;
        }
    }

    /// <summary>
    /// Multiple monitors support of the Remote Desktop ActiveX control (RDP 7 and newer),
    /// missing in the old MSTSCLib interop. Only the new members are declared,
    /// the gap skips 50 inherited members of IMsRdpClientNonScriptable4.
    /// </summary>
    [ComImport]
    [Guid("4F6996D5-D7B1-412C-B0FF-063718566907")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IMsRdpClientNonScriptable5
    {
        void _VtblGap1_50();

        void set_UseMultimon([In, MarshalAs(UnmanagedType.VariantBool)] bool pVal);

        [return: MarshalAs(UnmanagedType.VariantBool)]
        bool get_UseMultimon();

        int get_RemoteMonitorCount();
    }

    /// <summary>
    /// Extended properties of the Remote Desktop ActiveX control (mstscax.dll, Windows 8.1 and newer),
    /// declared here, because the MSTSCLib interop assembly was generated from older version.
    /// </summary>
    [ComImport]
    [Guid("302D8188-0052-4807-806A-362B628F9AC5")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IMsRdpExtendedSettings
    {
        void set_Property([In, MarshalAs(UnmanagedType.BStr)] string bstrPropertyName, [In, MarshalAs(UnmanagedType.Struct)] ref object pValue);

        [return: MarshalAs(UnmanagedType.Struct)]
        object get_Property([In, MarshalAs(UnmanagedType.BStr)] string bstrPropertyName);
    }
}
