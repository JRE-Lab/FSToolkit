# FSToolkit.Next — Script Reference

_A modern refresh of the 15-year-old FS Maintenance Toolkit — **by James Elliott**._

**94 actions** across 6 categories. Each action runs a PowerShell script under `scripts/<category>/`.

```
FSToolkit.Next
│
├── Diagnostics  (14)
│   ├── Get connected devices + drivers
│   │       └─ Enumerate every attached peripheral (printers, scanners, fax, storage, USB, audio, video, network) with driver provider, version, date, and signed status
│   ├── Disk usage — top folders by size
│   │       └─ Scan a drive/path and report the top N folders by recursive size
│   ├── Get GPO last update
│   │       └─ Timestamp of the most recent successful Group Policy refresh on the target
│   ├── Get installed software
│   │       └─ Enumerate installed applications from both 32-bit and 64-bit uninstall registry keys
│   ├── Reveal LAPS password
│   │       └─ Retrieve the current Local Administrator Password Solution password from AD
│   ├── Get logged-in users
│   │       └─ All active and disconnected user sessions on the target
│   ├── Get monitor info
│   │       └─ Enumerate attached monitors with vendor, model, and EDID date
│   ├── Get network info
│   │       └─ IPv4, MAC, gateway, DNS, DHCP state for all active adapters
│   ├── Get pending updates
│   │       └─ Count and list approved-but-not-installed Windows updates
│   ├── Get system info
│   │       └─ Hardware model, OS version, RAM, serial, BitLocker status
│   ├── Top installed programs by size
│   │       └─ List the largest installed programs by EstimatedSize from the uninstall registry hive (HKLM, both 32 + 64 bit)
│   ├── Get user AD groups
│   │       └─ List all AD group memberships for a given user
│   ├── Get user contact info
│   │       └─ Pull user's email, phone, department, title, and manager from AD
│   └── Ping workstation
│           └─ Test network reachability and return round-trip latency
│
├── Tech Menu  (28)
│   ├── Autoruns audit (flag suspicious entries)
│   │       └─ Same data as tech.autoruns plus a SuspicionLevel (None/Low/Medium/High) per entry
│   ├── Auto-login breaker
│   │       └─ Break the autologon / team-workstation login so you can use your own creds to sign in
│   ├── BitLocker status
│   │       └─ Report BitLocker encryption state for every fixed volume on the target
│   ├── BitLocker disable+re-enable protectors
│   │       └─ Suspend BitLocker key protectors and re-enable — the standard 'BitLocker won't unlock' fix
│   ├── Clear Windows credentials (all users)
│   │       └─ Clear cached credentials
│   ├── Computer management (remote)
│   │       └─ Open compmgmt.msc pointed at the target computer — users, groups, event viewer, services
│   ├── Unable to load User Profile Service — FIX
│   │       └─ Repair the Default profile to fix the 'User Profile Service failed the sign-in' error
│   ├── Generate computer report
│   │       └─ Produce an HTML hardware/software report for the target
│   ├── Autoruns (boot / login persistence)
│   │       └─ Enumerate every boot / login persistence point on the target: Run keys (HKLM + HKCU, 32 + 64 bit), Startup folders, auto-start services, and scheduled tasks that fire at logon / boot
│   ├── ID USB devices
│   │       └─ Enumerate every USB device attached to the target with status
│   ├── List \\\\target\\c$ contents
│   │       └─ Directory listing of \\\\<target>\\c$\\<SubPath>
│   ├── Logoff current user
│   │       └─ Force logoff of the currently active session on the target
│   ├── Map network drives (create desktop shortcut)
│   │       └─ Creates a MapNetworkDrives.lnk on the target's desktop that remaps the user's standard drives
│   ├── Network — reset all to DHCP
│   │       └─ Clear static IP config on every enabled adapter and fall back to DHCP
│   ├── Pull file from \\\\target\\c$
│   │       └─ Copy a file from the target's admin share back to your workstation
│   ├── Push file to \\\\target\\c$
│   │       └─ Copy a file from your workstation to the target's admin share
│   ├── Remove Outlook profile
│   │       └─ Delete a user's Outlook profile so they re-create it on next launch
│   ├── Remove TEMP user profiles
│   │       └─ Delete 'TEMP' user profiles from both the filesystem and the ProfileList registry
│   ├── Remove unknown user profiles
│   │       └─ Delete unresolvable / orphaned SID profiles left behind after AD changes
│   ├── Remove user profile(s)
│   │       └─ Delete one or more user profiles fully — registry + filesystem
│   ├── Repair WMI
│   │       └─ Rebuild the WMI repository
│   ├── Restart workstation
│   │       └─ Force a remote reboot of the target workstation
│   ├── SCCM actions menu
│   │       └─ Trigger SCCM client actions (Machine Policy, Application Evaluation, etc.) + gpupdate /force
│   ├── Show event log
│   │       └─ Open eventvwr.msc connected to the target for live event inspection
│   ├── Start Task Manager (remote)
│   │       └─ Launches taskmgr on the remote workstation session via psexec-equivalent (quser + process start)
│   ├── Switch user
│   │       └─ Lock the current session and show the logon screen, without signing the user out
│   ├── Thin client — write filter
│   │       └─ Enable, disable, or gpupdate through the Unified Write Filter on thin clients
│   └── WFC restart
│           └─ Kill RA1000 + WFC processes and relaunch Big RED E
│
├── Printer Options  (10)
│   ├── Get default printer
│   │       └─ Show the current default printer for the logged-in user
│   ├── Install printer
│   │       └─ Install a network or local printer
│   ├── See printers (remote)
│   │       └─ Enumerate every installed printer on the target with driver, port, and default flag
│   ├── Print Management (remote)
│   │       └─ Open printmanagement.msc pointed at the target for adding/removing printers and cancelling jobs
│   ├── Check printer queue
│   │       └─ List all currently queued print jobs on the target, across every installed printer
│   ├── Reboot network printer (HP only)
│   │       └─ Soft-reboot a physical HP network printer via SNMP
│   ├── Remove printer driver
│   │       └─ Remove a printer driver from the print server's driver store
│   ├── Remove printer(s)
│   │       └─ Remove one or more installed printers from the target
│   ├── Reset print spooler and queue
│   │       └─ Stop the spooler, clear pending jobs, restart the service
│   └── Restart PrinterLogic service
│           └─ Restart the PrinterInstallerClientService
│
├── Common Software Fixes  (19)
│   ├── Ambir scanner — remove all
│   │       └─ Remove every trace of Ambir scanner software, files and folders
│   ├── Deploy software (push + silent install)
│   │       └─ Push an MSI/EXE installer to the target's C$ share and run it silently — the EUCToolkit/SCCM-style deploy
│   ├── Enable Adobe Reader add-on in IE
│   │       └─ Re-enable the Adobe Reader browser helper object in Internet Explorer
│   ├── Font folder permission fix
│   │       └─ Fix permissions on C:\\Windows\\Fonts for installers that fail with 'Access denied'
│   ├── Java — add site to security list
│   │       └─ Append a site URL to Java's exception.sites file for the target user
│   ├── Lawson status bar fix
│   │       └─ Apply the Lawson status bar registry values fix
│   ├── Macess crypto fix (restart req'd)
│   │       └─ Fix Macess application errors like LDAP/crypto failures
│   ├── Midas — enable IE hosting 64-bit
│   │       └─ Enable 64-bit IE hosting for Midas by setting the required registry values
│   ├── MS Windows Installer fix (restart req'd)
│   │       └─ Re-register the Windows Installer service
│   ├── Office 365 quick repair — x86
│   │       └─ Trigger Office Click-to-Run quick repair for 32-bit Office
│   ├── Office — remove + cleanup
│   │       └─ Uninstall Office and clean up residual files / registry
│   ├── OneDrive sync fix
│   │       └─ Reset the OneDrive sync client and clear cached state
│   ├── SNMP install
│   │       └─ Install the SNMP optional feature for managing SNMP-aware network devices
│   ├── Software Center — failed update fix
│   │       └─ Clear stuck updates in Software Center and retry evaluation
│   ├── Uninstall Citrix Workspace
│   │       └─ Uninstall every trace of Citrix Receiver / Workspace
│   ├── Uninstall software (by name)
│   │       └─ Find a product by DisplayName and run its MSI uninstall quietly
│   ├── Uninstall Microsoft Teams
│   │       └─ Uninstall MS Teams (classic + new) and remove residual user-profile state
│   ├── Uninstall Webex
│   │       └─ Uninstall every trace of Cisco Webex
│   └── Waves MaxxAudio Pro fix
│           └─ Repair the Waves MaxxAudio Pro service / app — fixes Dell headset audio issues
│
├── Computer Maintenance  (20)
│   ├── AutoLogon user creds cleanup
│   │       └─ Clears cached credentials that prevent O365 accounts from signing out cleanly
│   ├── Backup user profile
│   │       └─ Copy a user's folders + files to the designated backup share
│   ├── Google Chrome — uninstall + cleanup
│   │       └─ Uninstall Chrome for all users and remove residual profile folders
│   ├── Clear Teams cache
│   │       └─ Kill the Teams process and clear its cache folders to fix sync / login issues
│   ├── DELL Command Update — install
│   │       └─ Install Dell Command | Update so driver scans can be triggered
│   ├── DELL drivers — update (all or category)
│   │       └─ Scan + install Dell driver updates
│   ├── Advanced disk cleanup
│   │       └─ Run cleanmgr with every cleanup preset + clear common temp + WinSxS component cleanup
│   ├── Enable PowerShell remoting
│   │       └─ Run Enable-PSRemoting -Force on the target
│   ├── Fix BGInfo display
│   │       └─ Repair BGInfo when the wallpaper info shows garbled or is blank
│   ├── Laptop battery status
│   │       └─ Report laptop battery design vs current capacity, charge state, and cycle count
│   ├── Network — reset (restart req'd)
│   │       └─ netsh int ip reset + winsock reset + flush DNS
│   ├── Page file — adjust for RAM (restart req'd)
│   │       └─ Right-size the page file based on installed RAM
│   ├── Page file — reset to default
│   │       └─ Set page file configuration back to system-managed default
│   ├── Remove autologon settings
│   │       └─ Delete Winlogon's DefaultUserName / DefaultPassword / AutoAdminLogon — removes kiosk-style autologon
│   ├── Remove old monitors from registry
│   │       └─ Clean stale monitor entries in DISPLAY registry keys so Windows re-detects cleanly
│   ├── Reset browser to default
│   │       └─ Reset Chrome, IE, or Edge settings to defaults (clears extensions / cache / prefs)
│   ├── Restore user profile
│   │       └─ Copy a user's folders / files from the backup share back into C:\\Users\\<name>
│   ├── Site not secure — fix (no restart)
│   │       └─ Fix the 'site not secure' certificate issue affecting all browsers
│   ├── Speed up shutdown
│   │       └─ Lower WaitToKillServiceTimeout + HungAppTimeout so shutdowns complete faster
│   └── USB port fix (restart req'd)
│           └─ Remove USB bus enumerator devices so Windows rebuilds them
│
├── Processes & Services  (3)
│   ├── End process(es)
│   │       └─ Kill one or more processes by name on the target
│   ├── Restart service
│   │       └─ Stop and re-start a Windows service on the target
│   └── Stop service
│           └─ Stop a Windows service on the target (does not disable it)
```