# System requirements

## Operation system

First and foremost you will need a Windows machine.

## Version 5.0

* Because this project is based on .NET framework, you will need to install .NET runtime first. At least .NET framework 4.8 is required. You can download it from Microsoft sites: <https://github.com/microsoft/dotnet/blob/main/releases/net48/README.md>
* Supported OS: Windows Server 2008 R2 SP1 - Windows Server 2022, Windows 7 - Windows 11
* Version 5.0 is also available for .NET 10 (64-bit Windows 10 and 11). It needs [.NET 10 Desktop Runtime (x64)](https://dotnet.microsoft.com/download/dotnet/10.0) installed. Use the package or installer with "net10" in its name; the installer stops with a message, if the runtime is missing. Both installers (.NET Framework and .NET 10) are one product: installing one of them replaces the other one. The .NET Framework version installs into "Program Files (x86)", the .NET 10 version into "Program Files"; data of a portable installation stay in the original folder and have to be moved manually.
* Ssh and Telnet is integrated using open source [putty project](https://www.chiark.greenend.org.uk/~sgtatham/putty/latest.html), you don't need to install it by your own.


## Version 4.0.1

* Supported OS: Windows Server 2003 - Windows Server version 1803, Windows Vista - Windows 10
* .NET 4.0 is required: [http://www.microsoft.com/en-us/download/details.aspx?id=17718](http://www.microsoft.com/en-us/download/details.aspx?id=17718)
* Also RDP 8 is supported:
	* Not necessary 
	* Not available for Windows XP
	* [http://blogs.msdn.com/b/rds/archive/2012/10/23/rdp-8-0-update-for-windows-7-sp1-released-to-web.aspx](http://blogs.msdn.com/b/rds/archive/2012/10/23/rdp-8-0-update-for-windows-7-sp1-released-to-web.aspx)
