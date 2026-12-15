using System;
using System.Windows.Forms;

namespace Terminals.Forms
{
    /// <summary>
    /// Color mode of the application windows.
    /// </summary>
    public enum ColorMode
    {
        /// <summary>
        /// Light colors, the only mode of .NET Framework version.
        /// </summary>
        Classic,

        /// <summary>
        /// Follows the Windows app mode (Settings, Personalization, Colors).
        /// </summary>
        System,

        Dark
    }

    /// <summary>
    /// Dark mode is provided by Windows Forms of .NET 9 and newer (still experimental in .NET 10),
    /// .NET Framework version always uses classic colors.
    /// The mode has to be set before the first window is created, change requires restart.
    /// </summary>
    internal static class ApplicationColorMode
    {
        internal static bool IsSupported
        {
            get
            {
#if NET
                return true;
#else
                return false;
#endif
            }
        }

        /// <summary>
        /// Gets true, if the application windows are rendered in dark colors.
        /// </summary>
        internal static bool IsDarkModeEnabled
        {
            get
            {
#if NET
                return Application.IsDarkModeEnabled;
#else
                return false;
#endif
            }
        }

        internal static ColorMode Parse(string value)
        {
            ColorMode mode;
            if (!string.IsNullOrEmpty(value) && Enum.TryParse(value, true, out mode) && Enum.IsDefined(typeof(ColorMode), mode))
                return mode;

            return ColorMode.Classic;
        }

        internal static void Apply(ColorMode mode)
        {
#if NET
#pragma warning disable WFO5001 // dark mode is experimental, it is opt-in in options
            Application.SetColorMode(ToSystemColorMode(mode));
#pragma warning restore WFO5001
#endif
        }

#if NET
#pragma warning disable WFO5001
        internal static SystemColorMode ToSystemColorMode(ColorMode mode)
        {
            switch (mode)
            {
                case ColorMode.System:
                    return SystemColorMode.System;
                case ColorMode.Dark:
                    return SystemColorMode.Dark;
                default:
                    return SystemColorMode.Classic;
            }
        }
#pragma warning restore WFO5001
#endif

        /// <summary>
        /// Tool strip renderer painted by system colors, which are dark in dark mode.
        /// Office themes use fixed light colors.
        /// </summary>
        internal static ToolStripRenderer CreateSystemColorsRenderer()
        {
            var colorTable = new ProfessionalColorTable { UseSystemColors = true };
            return new ToolStripProfessionalRenderer(colorTable);
        }
    }
}
