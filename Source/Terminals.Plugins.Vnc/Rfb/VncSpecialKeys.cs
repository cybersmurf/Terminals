namespace Terminals.Plugins.Vnc.Rfb
{
    /// <summary>
    /// Key combinations, which can't be pressed in the viewer, because Windows handles them itself.
    /// </summary>
    internal enum VncSpecialKeys
    {
        CtrlAltDel,
        AltF4,
        CtrlEsc,
        Ctrl,
        Alt
    }
}
