using System;
using System.Xml.Serialization;

namespace Terminals.Data
{
    [Serializable]
    public class RdpUserInterfaceOptions
    {
        public Boolean DisableWindowsKey { get; set; }
        public Boolean DoubleClickDetect { get; set; }
        public Boolean DisplayConnectionBar { get; set; }
        public Boolean DisableControlAltDelete { get; set; }
        public Boolean AcceleratorPassthrough { get; set; }
        public Boolean EnableCompression { get; set; }
        public Boolean BitmapPeristence { get; set; }
        public Boolean AllowBackgroundInput { get; set; }
        public Boolean DisableTheming { get; set; }
        public Boolean DisableMenuAnimations { get; set; }
        public Boolean DisableFullWindowDrag { get; set; }
        public Boolean DisableCursorBlinking { get; set; }
        public Boolean EnableDesktopComposition { get; set; }
        public Boolean EnableFontSmoothing { get; set; }
        public Boolean DisableCursorShadow { get; set; }
        public Boolean DisableWallPaper { get; set; }
        public String LoadBalanceInfo { get; set; }

        /// <summary>
        /// Remote session spans all local monitors, applies only in full screen.
        /// </summary>
        public Boolean UseMultimon { get; set; }

        /// <summary>
        /// Comma separated identifiers of local monitors (as listed by "mstsc /l") used together with all monitors option,
        /// the first one is primary monitor in the remote session. Empty means all monitors.
        /// </summary>
        public String SelectedMonitors { get; set; }

        /// <summary>
        /// Remote desktop client tries to decode graphics by graphics card.
        /// </summary>
        public Boolean HardwareGraphics { get; set; }

        /// <summary>
        /// The remote desktop control stays visible behind the selected tab, when its tab isn't selected,
        /// so the client doesn't stop drawing the remote session (UI tests running in the session).
        /// </summary>
        public Boolean KeepRenderingWhenInactive { get; set; }

        /// <summary>
        /// Connection starts in view only mode, local mouse and keyboard aren't sent to the remote session.
        /// </summary>
        public Boolean ViewOnly { get; set; }

        [XmlIgnore]
        public Int32 PerformanceFlags
        {
            get
            {
                Int32 favorite = 0;

                if (DisableCursorShadow) favorite += (Int32)PerfomanceOptions.TS_PERF_DISABLE_CURSOR_SHADOW;
                if (DisableCursorBlinking) favorite += (Int32)PerfomanceOptions.TS_PERF_DISABLE_CURSORSETTINGS;
                if (DisableFullWindowDrag) favorite += (Int32)PerfomanceOptions.TS_PERF_DISABLE_FULLWINDOWDRAG;
                if (DisableMenuAnimations) favorite += (Int32)PerfomanceOptions.TS_PERF_DISABLE_MENUANIMATIONS;
                if (DisableTheming) favorite += (Int32)PerfomanceOptions.TS_PERF_DISABLE_THEMING;
                if (DisableWallPaper) favorite += (Int32)PerfomanceOptions.TS_PERF_DISABLE_WALLPAPER;
                if (EnableDesktopComposition) favorite += (Int32)PerfomanceOptions.TS_PERF_ENABLE_DESKTOP_COMPOSITION;
                if (EnableFontSmoothing) favorite += (Int32)PerfomanceOptions.TS_PERF_ENABLE_FONT_SMOOTHING;

                return favorite;
            }
        }

        internal RdpUserInterfaceOptions Copy()
        {
            return new RdpUserInterfaceOptions
                {
                    DisableWindowsKey = this.DisableWindowsKey,
                    DoubleClickDetect = this.DoubleClickDetect,
                    DisplayConnectionBar = this.DisplayConnectionBar,
                    DisableControlAltDelete = this.DisableControlAltDelete,
                    AcceleratorPassthrough = this.AcceleratorPassthrough,
                    EnableCompression = this.EnableCompression,
                    BitmapPeristence = this.BitmapPeristence,
                    AllowBackgroundInput = this.AllowBackgroundInput,
                    DisableTheming = this.DisableTheming,
                    DisableMenuAnimations = this.DisableMenuAnimations,
                    DisableFullWindowDrag = this.DisableFullWindowDrag,
                    DisableCursorBlinking = this.DisableCursorBlinking,
                    EnableDesktopComposition = this.EnableDesktopComposition,
                    EnableFontSmoothing = this.EnableFontSmoothing,
                    DisableCursorShadow = this.DisableCursorShadow,
                    DisableWallPaper = this.DisableWallPaper,
                    LoadBalanceInfo = this.LoadBalanceInfo,
                    UseMultimon = this.UseMultimon,
                    SelectedMonitors = this.SelectedMonitors,
                    HardwareGraphics = this.HardwareGraphics,
                    KeepRenderingWhenInactive = this.KeepRenderingWhenInactive,
                    ViewOnly = this.ViewOnly
                };
        }
    }
}
