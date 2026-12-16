namespace Qingjian
{
    public sealed partial class Controller
    {
        TrayMenu trayMenu;
        internal TrayMenu CreateTrayMenu()
        {
            if (trayMenu == null) trayMenu = new TrayMenu(ExecuteTrayCommand, delegate(TrayMenu menu) { menu.SetDesktopState(DesktopHidden, DesktopWindowCount, QuickActionBlocked()); });
            return trayMenu;
        }
        void ExecuteTrayCommand(string command)
        {
            if (Exiting || quitting) return;
            switch (command)
            {
                case "open": ShowMain(null); break;
                case "note": CreateDesktopNote("note"); break;
                case "todo": CreateDesktopNote("todo"); break;
                case "toggle": ToggleDesktop(); break;
                case "settings": if (!QuickActionBlocked()) ShowSettings(); break;
                case "quit": Quit(); break;
            }
        }
    }
}
