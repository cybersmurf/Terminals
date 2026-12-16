# How to manage connections?

## Create or open connection 
The main feature of this application is to provide easy access to different remote control servers. To handle many different services across all your computers you some how have to identify your connections a you will need to reconnect without searching for server name or port. With Terminals you store your connections by connection name. When creating new connection the only thing you have to keep in mind is, how to name the connection configuration. You can open new connection by:
* Clicking on green "Plus" (New connection) button on the Toolbar
* From file menu select "New connection"

To open existing connection type the connection name into the "Connect to" text box.
If the "New connection configuration" window appears,
1. Select the required service from Protocol drop down list. Changing the service protocol, the window can switch to different tab page depending on the configuration associate with the selected service.
2. Write IP address or computer name into the "Computer" text box
3. If your service uses not standard port, fill the "Port" text box also, otherwise default port will be used
4. And now is time to name your configuration in connection name text box.
5. Click on the OK button to connect

You can later change to configuration by right click on the connection and select Properties.
If there already is connection with the same name you typed into the "Connection name" text box, you will overwrite that connection settings.
For HTTP, the computer name left blank and type the connection address into the "URL" text box on HTTP tab page.
To close opened connection close its window or from "Terminal" menu select "Disconnect" command

To use advanced favorites management continue to [Organize favorites](Organize-favorites.md)
Tip: Note, that changed connection properties immediately save the changes into the configuration file and there is no possibility to do an Undo. 

## Check why i can't connect 
Because there are different protocols with different reasons, why the connection couldn't be established, you usually wouldn't be able to identify, whats the problem.
So, you will see only a poor error message telling you to check the log file.
The log file is stored under the application Logs directory as currentlog.txt.
Here are some tips, what to check, if you aren't able to connect:
* Check the general network setting: firewall, service ports configuration, authentication method used on both sides, if your account isn't locked, that you typed the password properly etc.
* And now the SSH: This protocol is able to use different authentication methods. If you configure the SSH client and the server isn't satisfied, than the authentication fails. Our protocol ssh implementation isn't able to use Host authentication and requires, that you type the password into the configuration for Password authentication,  Otherwise the connection is forced to use keyboard interactive authentication (you type the password into the terminal console window prompt) and server doesn't have to support this type of authentication (e.g. the Linux based wifi access points).
* ICA Citrix: the client is version 2.4, which is actually an old version. We plan to upgrade it in next version. It means, that you will be able to connect only to old severs.

For troubles with Firewall , here are default service ports:

| Service name | Default port number |
|---|---|
| Remote desktop | 3389 |
| VNC,VMRC | 5900 |
| Telnet | 23 |
| SSH | 22 |
| ICA | 1494 |
| HTTP | 80 |
| HTTPS | 443 |

NOTE: In a case of "**a website is trying to start a remote connection**" warning message, install the KB2592687 Windows update for RDP 8.0 to remove the warning.

## Move opened connection to the other monitor
Usually the connection opens in tab page inside the main window.  If you are using multimonitor environment, it can be helpful to use different connections on each monitor. 
* To detach the active connection from the main window select "View" > "View in new window".
* You can also drag the tab title out of the tab header and drop it there. Dragging the title inside the header changes the order of tabs. Middle click on the title closes the connection.
* To attach the selected window back to the Terminals main window, click on the "Attach to main window" button. 
In connection properties window, on general tab page, there is also a check box, where you can explicitly define, that you want to open this connection in new window.
When resizing the window, the control is usually configured to scale up to maximum initial window size (at connection startup). 
Additionally you can also enlarge the window into the full screen mode. To do so, select "View" > "Full screen" or press F11 key. To leave the fullscreen press F11 again.

## Remote desktop on more monitors
A remote desktop connection in full screen can span all local monitors. In connection properties on RDP > Display tab page check "Use all monitors (full screen only)".
To use only some of the monitors, type their numbers into "Only monitors" text box, separated by comma, e.g. "1,0". The first number is the primary monitor of the remote session. The numbers are the same as listed by the `mstsc /l` command. Empty text box means all monitors. Older Remote Desktop clients, which don't support the selection, use all monitors.
Import and export of `.rdp` files keeps both options (`use multimon`, `selectedmonitors`).

## Sign in with Microsoft Entra ID
Remote computers joined to Microsoft Entra ID accept sign-in by the Entra ID account. In connection properties on RDP > Security tab page check "Sign in with Microsoft Entra ID". The Remote Desktop client asks for the account in its own sign-in window, the password stored in Terminals isn't used. Use the computer name, not its IP address. It requires Windows 10 or 11 with current Remote Desktop client. Import and export of `.rdp` files keeps the option (`enablerdsaadauth`).

## Protect credentials on the remote computer
RDP > Security tab page has "Protect credentials" list:
* "Restricted Admin mode" - your credentials aren't delegated to the remote computer, so they can't be stolen there. The account needs administrator rights on the remote computer and the remote computer has to allow this mode. Connections from the remote computer to other computers use the remote computer account.
* "Remote Credential Guard" - Kerberos requests of the session are redirected back to your computer. The signed-in Windows account is always used, a password stored in Terminals isn't sent. Both computers have to be in the same or trusted Active Directory domain and the remote computer has to allow it.

Both options need network level authentication, Terminals switch it on for them. When the Remote Desktop client doesn't support the selected option (older than Windows 10), the connection isn't opened, so the credentials aren't sent unprotected. The `.rdp` file format has no documented property for them, so import and export of `.rdp` files doesn't keep them.

"KDC proxy" is the fully qualified name of a Kerberos Key Distribution Center proxy, which allows Kerberos authentication from outside of the domain network. Import and export of `.rdp` files keeps it (`kdcproxyname`).

## Microphone, location and graphics
RDP > Local resources tab page has "Microphone" and "Location" check boxes. Microphone redirects the default audio capture device, without it the microphone isn't redirected. Location gives the remote session the location of this computer. Import and export of `.rdp` files keeps both options (`audiocapturemode`, `redirectlocation`).
RDP > Extended settings tab page has "Hardware Graphics Decoding", which lets the Remote Desktop client decode the graphics by the graphics card.
Camera and WebAuthn redirection aren't available, because the Remote Desktop control has no documented interface for them.

## Keep the remote session running (UI tests)
Programs which drive the user interface in the remote session (UI tests using SendInput, UI Automation or window activation) fail, when the session isn't drawn or is disconnected. These options help:
* RDP > Extended settings > "Automatic Reconnect" lets the Remote Desktop client reconnect itself to the same session after a network failure, before Terminals report the connection as lost. "Reconnect Attempts" is 1 - 200 (default 20). Switched off by default, then only Terminals reconnect (Options > Connections > "Ask to reconnect") is used. Import and export of `.rdp` files keeps both values (`autoreconnection enabled`, `autoreconnect max retries`).
* "Keep Alive (seconds)" sends keep alive packets, so network devices don't close an idle connection. 0 switches it off (default), otherwise 10 - 3600 seconds.
* "Keep Drawing in Inactive Tab" doesn't hide the remote desktop, when another tab is selected. It stays behind the selected tab, so the client keeps drawing the remote session.
* "View Only (No Mouse and Keyboard)" opens the connection without sending local mouse and keyboard to the remote session, so watching running tests doesn't disturb them. The toolbar button "Remote Desktop" switches it on and off for the current connection.
* Options > Connections > "Keep RDP sessions drawing when minimized (all RDP clients)" writes Windows setting `RemoteDesktop_SuppressWhenMinimized` = 2 in `HKEY_CURRENT_USER\Software\Microsoft\Terminal Server Client`. Without it the Remote Desktop client asks the server to stop sending the screen, when the window is minimized, and the remote session isn't drawn. The setting is shared by all Remote Desktop clients of the user (also `mstsc`) and applies to new connections. Switching the option off deletes the value only when it is 2.

Use fixed desktop size (Display > Custom) for test sessions, so the remote desktop has the same size whatever size Terminals window has. When the session gets disconnected anyway, its desktop isn't available for input on Windows client editions; the remote computer can move the disconnected session to its console by `tscon <session id> /dest:console` (needs administrator rights).

## VNC
VNC connection is opened by the built-in client, which supports VNC protocol versions 3.3, 3.7 and 3.8. The server may require VNC password or no authentication; other authentication types (e.g. TLS, VeNCrypt, Apple or UltraVNC MS-Logon) aren't supported, allow VNC password authentication on the server for them. The password is taken from the favorite credentials; only its first 8 characters are used by the VNC authentication. VNC > "Display Number" is added to the port. "Auto Scale Desktop" fits the remote desktop into the window, "View Only" doesn't send mouse and keyboard to the server. The toolbar button "VNC actions" sends Ctrl+Alt+Del, Alt+F4, Ctrl+Esc, Ctrl and Alt. Text copied in the remote desktop is copied to the local clipboard; local text is sent to the server, when the VNC window gets focus. VNC transfers only Latin-1 characters, other characters are sent as question mark.
