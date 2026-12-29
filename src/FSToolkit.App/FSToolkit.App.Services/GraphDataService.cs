using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Management.Automation;
using System.Threading;
using System.Threading.Tasks;
using FSToolkit.Core.Actions;
using FSToolkit.Core.PowerShell;

namespace FSToolkit.App.Services;

// Collects a broad read-only snapshot of a single target and turns it into a node/edge graph.
// Everything is read-only WMI/CIM/PowerShell against a machine the operator already admins.
public sealed class GraphDataService
{
    private readonly PowerShellHost _ps;

    public GraphDataService(PowerShellHost ps) { _ps = ps; }

    public async Task<GraphModel> CollectAsync(string target, IProgress<ActionOutput> progress, CancellationToken ct)
    {
        // Sample mode never touches this PC or the network.
        if (SampleData.IsSample(target)) return BuildGraph(target, SampleData.Create());

        var scripts = new Dictionary<string, string>
        {
            ["system"] = @"
$os=Get-CimInstance Win32_OperatingSystem -EA SilentlyContinue
$cs=Get-CimInstance Win32_ComputerSystem -EA SilentlyContinue
[pscustomobject]@{ Name=$env:COMPUTERNAME; Model=""$($cs.Manufacturer) $($cs.Model)""; OS=$os.Caption; Build=$os.BuildNumber }",

            ["adapters"] = @"
Get-NetIPConfiguration -EA SilentlyContinue | Where-Object { $_.NetAdapter.Status -eq 'Up' } | ForEach-Object {
    [pscustomobject]@{ Adapter=$_.InterfaceAlias; MAC=$_.NetAdapter.MacAddress; IPv4=($_.IPv4Address.IPAddress -join ', '); Gateway=($_.IPv4DefaultGateway.NextHop -join ', '); DNS=(($_.DNSServer|Where-Object{$_.AddressFamily -eq 2}).ServerAddresses -join ', ') }
}",

            ["connections"] = @"
Get-NetTCPConnection -State Established -EA SilentlyContinue | Where-Object { $_.RemoteAddress -notin '127.0.0.1','::1','0.0.0.0','::' } |
    Group-Object RemoteAddress | Select-Object -First 20 | ForEach-Object {
        [pscustomobject]@{ Remote=$_.Name; Ports=(($_.Group.RemotePort|Sort-Object -Unique) -join ','); Count=$_.Count }
    }",

            ["usb"] = @"
# Pull richer identity for each USB device: manufacturer, friendly description, decoded VID/PID,
# and the bound driver. Filter out hubs/root/composite noise so real peripherals stand out.
Get-PnpDevice -PresentOnly -EA SilentlyContinue |
    Where-Object {
        $_.InstanceId -like 'USB*' -and
        $_.FriendlyName -and
        $_.FriendlyName -notmatch 'Root Hub|Host Controller|Generic USB Hub|USB Composite'
    } | Select-Object -First 40 | ForEach-Object {
        $d = $_
        $mfg = (Get-PnpDeviceProperty -InstanceId $d.InstanceId -KeyName 'DEVPKEY_Device_Manufacturer' -EA SilentlyContinue).Data
        $desc = (Get-PnpDeviceProperty -InstanceId $d.InstanceId -KeyName 'DEVPKEY_Device_BusReportedDeviceDesc' -EA SilentlyContinue).Data
        $class = (Get-PnpDeviceProperty -InstanceId $d.InstanceId -KeyName 'DEVPKEY_Device_Class' -EA SilentlyContinue).Data
        # Decode VID/PID from the instance id.
        $vid=''; $pid=''
        if ($d.InstanceId -match 'VID_([0-9A-Fa-f]{4})') { $vid = $matches[1] }
        if ($d.InstanceId -match 'PID_([0-9A-Fa-f]{4})') { $pid = $matches[1] }
        # Best human label: bus-reported desc or manufacturer + class, else friendly name.
        $best = if ($desc) { $desc } elseif ($mfg -and $class) { ""$mfg $class"" } else { $d.FriendlyName }
        [pscustomobject]@{
            Name         = $best
            Manufacturer = $mfg
            DeviceType   = if ($class) { $class } else { 'USB' }
            FriendlyName = $d.FriendlyName
            VID          = $vid
            PID          = $pid
            Status       = $d.Status
            InstanceId   = $d.InstanceId
        }
    }",

            // Per-device drivers (for the device drill-down sub-section). Maps by InstanceId.
            ["drivers"] = @"
Get-CimInstance Win32_PnPSignedDriver -EA SilentlyContinue |
    Where-Object { $_.DeviceName -and ($_.DeviceID -like 'USB*' -or $_.DeviceClass -in 'PRINTER','DISKDRIVE','NET','MEDIA','HIDCLASS','KEYBOARD','MOUSE') } |
    Select-Object -First 80 | ForEach-Object {
        [pscustomobject]@{
            Device       = $_.DeviceName
            DriverVersion= $_.DriverVersion
            DriverDate   = if ($_.DriverDate) { ([Management.ManagementDateTimeConverter]::ToDateTime($_.DriverDate)).ToString('yyyy-MM-dd') } else { '' }
            Provider     = $_.DriverProviderName
            Signer       = $_.Signer
            InfName      = $_.InfName
            DeviceID     = $_.DeviceID
        }
    }",

            ["disks"] = @"
Get-CimInstance Win32_LogicalDisk -Filter 'DriveType=3' -EA SilentlyContinue | ForEach-Object {
    $pct = if ($_.Size) { [math]::Round(($_.FreeSpace/$_.Size)*100,0) } else { 0 }
    [pscustomobject]@{ Drive=$_.DeviceID; FreeGB=[math]::Round($_.FreeSpace/1GB,1); SizeGB=[math]::Round($_.Size/1GB,1); FreePct=$pct }
}",

            ["mapped"] = @"
Get-CimInstance Win32_MappedLogicalDisk -EA SilentlyContinue | ForEach-Object {
    [pscustomobject]@{ Drive=$_.DeviceID; UNC=$_.ProviderName }
}",

            ["sessions"] = @"
try { quser 2>$null | Select-Object -Skip 1 | ForEach-Object { $u=(($_ -replace '^[>\s]+','') -split '\s+')[0]; if($u){[pscustomobject]@{User=$u}} } } catch {}",

            // --- NEW: printers + queues ---
            ["printers"] = @"
Get-Printer -EA SilentlyContinue | ForEach-Object {
    $jobs = @(Get-PrintJob -PrinterName $_.Name -EA SilentlyContinue)
    $stuck = @($jobs | Where-Object { $_.JobStatus -match 'Error|Blocked|Paused' }).Count
    [pscustomobject]@{ Name=$_.Name; Status=$_.PrinterStatus; Port=$_.PortName; Default=$_.Default; Jobs=$jobs.Count; Stuck=$stuck }
}",

            // --- NEW: services that should be running but aren't ---
            ["services"] = @"
Get-CimInstance Win32_Service -EA SilentlyContinue | Where-Object { $_.StartMode -eq 'Auto' -and $_.State -ne 'Running' } |
    Select-Object -First 25 | ForEach-Object {
        [pscustomobject]@{ Name=$_.Name; Display=$_.DisplayName; State=$_.State; StartMode=$_.StartMode }
    }",

            // --- NEW: local administrators ---
            ["admins"] = @"
try {
    $g = [ADSI]""WinNT://./Administrators,group""
    @($g.psbase.Invoke('Members')) | ForEach-Object {
        $n = $_.GetType().InvokeMember('Name','GetProperty',$null,$_,$null)
        [pscustomobject]@{ Member=$n }
    }
} catch {
    Get-LocalGroupMember -Group 'Administrators' -EA SilentlyContinue | ForEach-Object { [pscustomobject]@{ Member=$_.Name } }
}",

            // --- NEW: ARP neighbors (passive LAN discovery, no probing) ---
            ["neighbors"] = @"
Get-NetNeighbor -AddressFamily IPv4 -EA SilentlyContinue |
    Where-Object { $_.State -in 'Reachable','Stale' -and $_.LinkLayerAddress -and $_.IPAddress -notlike '169.254*' -and $_.IPAddress -notlike '224.*' -and $_.IPAddress -ne '255.255.255.255' } |
    Select-Object -First 40 | ForEach-Object {
        [pscustomobject]@{ IP=$_.IPAddress; MAC=$_.LinkLayerAddress; State=$_.State }
    }",

            // --- NEW: pending reboot flag (single health node) ---
            ["reboot"] = @"
$pending = $false
if (Test-Path 'HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Component Based Servicing\RebootPending') { $pending = $true }
if (Test-Path 'HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\WindowsUpdate\Auto Update\RebootRequired') { $pending = $true }
$pfro = (Get-ItemProperty 'HKLM:\SYSTEM\CurrentControlSet\Control\Session Manager' -Name PendingFileRenameOperations -EA SilentlyContinue)
if ($pfro.PendingFileRenameOperations) { $pending = $true }
[pscustomobject]@{ Pending=$pending }",

            // --- NEW: scheduled tasks (non-Microsoft, enabled) ---
            ["tasks"] = @"
Get-ScheduledTask -EA SilentlyContinue | Where-Object {
    $_.State -ne 'Disabled' -and $_.TaskPath -notlike '\Microsoft\*'
} | Select-Object -First 30 | ForEach-Object {
    $info = $_ | Get-ScheduledTaskInfo -EA SilentlyContinue
    [pscustomobject]@{
        Name        = $_.TaskName
        Path        = $_.TaskPath
        State       = $_.State.ToString()
        LastRun     = if ($info) { $info.LastRunTime } else { $null }
        LastResult  = if ($info) { $info.LastTaskResult } else { $null }
        NextRun     = if ($info) { $info.NextRunTime } else { $null }
        Author      = $_.Author
    }
}",

            // --- NEW: listening TCP ports (what this box exposes) ---
            ["ports"] = @"
Get-NetTCPConnection -State Listen -EA SilentlyContinue |
    Where-Object { $_.LocalAddress -in '0.0.0.0','::','127.0.0.1' -or $_.LocalAddress -notlike '169.254*' } |
    Sort-Object LocalPort -Unique | Select-Object -First 30 | ForEach-Object {
        $procName = ''
        try { $procName = (Get-Process -Id $_.OwningProcess -EA SilentlyContinue).ProcessName } catch {}
        [pscustomobject]@{ Port=$_.LocalPort; Address=$_.LocalAddress; Process=$procName; Pid=$_.OwningProcess }
    }",

            // --- NEW: flagged software presence (SCCM / AV-EDR / EHR / VPN clients) ---
            ["software"] = @"
$keys = 'HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\*','HKLM:\SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall\*'
$apps = Get-ItemProperty $keys -EA SilentlyContinue | Where-Object { $_.DisplayName }
$patterns = @{
    'SCCM / ConfigMgr Client' = 'Configuration Manager|SCCM|CcmExec'
    'Antivirus / EDR'         = 'CrowdStrike|SentinelOne|Defender for Endpoint|Carbon Black|Cylance|McAfee|Symantec|Trend Micro|Sophos'
    'EHR Client'              = 'Epic|Hyperspace|Cerner|PowerChart|MEDITECH|Allscripts'
    'VPN Client'              = 'GlobalProtect|Cisco AnyConnect|Pulse Secure|FortiClient|OpenVPN|Zscaler'
    'Citrix'                  = 'Citrix Workspace|Citrix Receiver'
}
foreach ($label in $patterns.Keys) {
    $match = $apps | Where-Object { $_.DisplayName -match $patterns[$label] } | Select-Object -First 1
    [pscustomobject]@{
        Category = $label
        Present  = [bool]$match
        Name     = if ($match) { $match.DisplayName } else { '(not found)' }
        Version  = if ($match) { $match.DisplayVersion } else { '' }
    }
}",

            // --- NEW: machine certificates nearing expiry (<60 days) ---
            ["certs"] = @"
Get-ChildItem 'Cert:\LocalMachine\My' -EA SilentlyContinue | Where-Object {
    $_.NotAfter -lt (Get-Date).AddDays(60)
} | Select-Object -First 20 | ForEach-Object {
    $days = [math]::Round(($_.NotAfter - (Get-Date)).TotalDays,0)
    [pscustomobject]@{
        Subject   = ($_.Subject -replace '^CN=','')
        Issuer    = ($_.Issuer -replace '^CN=','')
        Expires   = $_.NotAfter.ToString('yyyy-MM-dd')
        DaysLeft  = $days
        Thumbprint= $_.Thumbprint
    }
}",

            // --- NEW: pending Windows updates ---
            ["updates"] = @"
try {
    $session = New-Object -ComObject Microsoft.Update.Session
    $searcher = $session.CreateUpdateSearcher()
    $result = $searcher.Search('IsInstalled=0 and IsHidden=0')
    $result.Updates | Select-Object -First 25 | ForEach-Object {
        $crit = $_.Categories | Where-Object { $_.Name -match 'Critical|Security' }
        [pscustomobject]@{
            Title    = $_.Title
            Critical = [bool]$crit
            KB       = (($_.KBArticleIDs) -join ',')
        }
    }
} catch {}",

            // --- NEW: hardware summary (CPU / RAM / BIOS / TPM / SecureBoot) ---
            ["hardware"] = @"
$cpu = Get-CimInstance Win32_Processor -EA SilentlyContinue | Select-Object -First 1
$ramModules = @(Get-CimInstance Win32_PhysicalMemory -EA SilentlyContinue)
$totalRam = [math]::Round((($ramModules | Measure-Object Capacity -Sum).Sum)/1GB,1)
$bios = Get-CimInstance Win32_BIOS -EA SilentlyContinue
$tpm = $null; try { $tpm = Get-Tpm -EA SilentlyContinue } catch {}
$sb = $null; try { $sb = Confirm-SecureBootUEFI -EA SilentlyContinue } catch {}
@(
    [pscustomobject]@{ Component='CPU'; Detail=""$($cpu.Name) ($($cpu.NumberOfCores)C/$($cpu.NumberOfLogicalProcessors)T)"" }
    [pscustomobject]@{ Component='RAM'; Detail=""$totalRam GB across $($ramModules.Count) module(s)"" }
    [pscustomobject]@{ Component='BIOS'; Detail=""$($bios.Manufacturer) $($bios.SMBIOSBIOSVersion)"" }
    [pscustomobject]@{ Component='TPM'; Detail=$(if ($tpm) { ""Present=$($tpm.TpmPresent) Ready=$($tpm.TpmReady)"" } else { 'not available' }) }
    [pscustomobject]@{ Component='Secure Boot'; Detail=$(if ($null -ne $sb) { ""Enabled=$sb"" } else { 'unknown / legacy BIOS' }) }
)",
        };

        var map = await _ps.RunInSessionAsync(target, scripts, progress, ct);
        return BuildGraph(target, map);
    }

    private static GraphModel BuildGraph(string target, IReadOnlyDictionary<string, IReadOnlyList<object>> map)
    {
        var g = new GraphModel();

        // Center machine
        var sys = First(map, "system");
        string machineName = Get(sys, "Name") ?? target;
        var root = g.AddNode(machineName, NodeKind.Machine, new()
        {
            ["Model"] = Get(sys, "Model") ?? "",
            ["OS"] = Get(sys, "OS") ?? "",
            ["Build"] = Get(sys, "Build") ?? "",
            ["Target"] = target,
        });

        // Pending reboot → machine health
        var reboot = First(map, "reboot");
        if (string.Equals(Get(reboot, "Pending"), "True", StringComparison.OrdinalIgnoreCase))
        {
            root.Health = HealthState.Warning;
            root.Details["Reboot"] = "PENDING — restart required";
        }

        // Network adapters → gateway / DNS (kept at top level; few in number)
        foreach (var a in All(map, "adapters"))
        {
            string alias = Get(a, "Adapter") ?? "NIC";
            string ip = Get(a, "IPv4") ?? "";
            var nic = g.AddNode(alias + (string.IsNullOrEmpty(ip) ? "" : $"\n{ip}"), NodeKind.Adapter, new()
            {
                ["Adapter"] = alias, ["MAC"] = Get(a, "MAC") ?? "", ["IPv4"] = ip,
                ["Gateway"] = Get(a, "Gateway") ?? "", ["DNS"] = Get(a, "DNS") ?? "",
            });
            g.AddEdge(root, nic);

            string gw = Get(a, "Gateway") ?? "";
            if (!string.IsNullOrWhiteSpace(gw))
                g.AddEdge(nic, g.AddNode("GW " + gw, NodeKind.Gateway, new() { ["Gateway"] = gw }));
            foreach (var dns in (Get(a, "DNS") ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
                g.AddEdge(nic, g.AddNode("DNS " + dns, NodeKind.Dns, new() { ["DNS server"] = dns }));
        }

        // Clustered categories. Each becomes a hub off the machine; children attach to the hub.
        AddCluster(g, root, "Connections", NodeKind.Connection, All(map, "connections"), c =>
        {
            string remote = Get(c, "Remote") ?? "";
            return string.IsNullOrWhiteSpace(remote) ? null : (remote, new Dictionary<string, string>
            {
                ["Remote address"] = remote, ["Ports"] = Get(c, "Ports") ?? "", ["Connections"] = Get(c, "Count") ?? "",
            }, HealthState.Normal, (string?)null, (string?)null);
        });

        // Index drivers by device id so we can attach per-device driver detail.
        var driverByDevice = new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase);
        foreach (var drv in All(map, "drivers"))
        {
            string did = Get(drv, "DeviceID") ?? "";
            if (!string.IsNullOrWhiteSpace(did) && !driverByDevice.ContainsKey(did))
                driverByDevice[did] = drv;
        }

        AddCluster(g, root, "USB devices", NodeKind.Usb, All(map, "usb"), u =>
        {
            string name = Get(u, "Name") ?? "USB device";
            string instanceId = Get(u, "InstanceId") ?? "";
            string mfg = Get(u, "Manufacturer") ?? "";
            string type = Get(u, "DeviceType") ?? "";
            string vid = Get(u, "VID") ?? "";
            string pid = Get(u, "PID") ?? "";

            var details = new Dictionary<string, string>
            {
                ["Device"] = name,
                ["Type"] = string.IsNullOrWhiteSpace(type) ? "USB" : type,
            };
            if (!string.IsNullOrWhiteSpace(mfg)) details["Manufacturer"] = mfg;
            if (!string.IsNullOrWhiteSpace(vid)) details["VID:PID"] = $"{vid}:{pid}";
            string friendly = Get(u, "FriendlyName") ?? "";
            if (!string.IsNullOrWhiteSpace(friendly) && friendly != name) details["Windows name"] = friendly;

            // Attach driver detail if we matched one for this device.
            if (driverByDevice.TryGetValue(instanceId, out var drv))
            {
                string dv = Get(drv, "DriverVersion") ?? "";
                string dd = Get(drv, "DriverDate") ?? "";
                string dp = Get(drv, "Provider") ?? "";
                string dsg = Get(drv, "Signer") ?? "";
                if (!string.IsNullOrWhiteSpace(dv)) details["Driver version"] = dv;
                if (!string.IsNullOrWhiteSpace(dd)) details["Driver date"] = dd;
                if (!string.IsNullOrWhiteSpace(dp)) details["Driver provider"] = dp;
                if (!string.IsNullOrWhiteSpace(dsg)) details["Driver signer"] = dsg;
            }
            details["InstanceId"] = instanceId;

            return (name, details, HealthState.Normal, "tech.id-usb-devices", "Re-scan USB devices");
        });

        AddCluster(g, root, "Disks", NodeKind.Disk, All(map, "disks"), d =>
        {
            string drive = Get(d, "Drive") ?? "";
            int pct = int.TryParse(Get(d, "FreePct"), out var p) ? p : 100;
            var health = pct < 5 ? HealthState.Critical : pct < 12 ? HealthState.Warning : HealthState.Normal;
            return ("Disk " + drive, new Dictionary<string, string>
            {
                ["Drive"] = drive, ["Free (GB)"] = Get(d, "FreeGB") ?? "", ["Size (GB)"] = Get(d, "SizeGB") ?? "", ["Free %"] = pct + "%",
            }, health, (string?)null, (string?)null);
        });

        AddCluster(g, root, "Mapped drives", NodeKind.Mapped, All(map, "mapped"), m =>
        {
            string drive = Get(m, "Drive") ?? "";
            return ($"{drive} → {Get(m, "UNC")}", new Dictionary<string, string> { ["Drive"] = drive, ["UNC path"] = Get(m, "UNC") ?? "" },
                HealthState.Normal, (string?)null, (string?)null);
        });

        AddCluster(g, root, "Sessions", NodeKind.User, All(map, "sessions"), s =>
        {
            string user = Get(s, "User") ?? "";
            return string.IsNullOrWhiteSpace(user) ? null : (user, new Dictionary<string, string> { ["User"] = user }, HealthState.Normal, (string?)null, (string?)null);
        });

        // NEW: Printers
        AddCluster(g, root, "Printers", NodeKind.Printer, All(map, "printers"), p =>
        {
            string name = Get(p, "Name") ?? "Printer";
            int stuck = int.TryParse(Get(p, "Stuck"), out var st) ? st : 0;
            string status = Get(p, "Status") ?? "";
            var health = stuck > 0 ? HealthState.Warning : status.IndexOf("Error", StringComparison.OrdinalIgnoreCase) >= 0 ? HealthState.Critical : HealthState.Normal;
            return (name + (Get(p, "Default") == "True" ? " ★" : ""), new Dictionary<string, string>
            {
                ["Printer"] = name, ["Status"] = status, ["Port"] = Get(p, "Port") ?? "", ["Default"] = Get(p, "Default") ?? "",
                ["Queued jobs"] = Get(p, "Jobs") ?? "0", ["Stuck jobs"] = Get(p, "Stuck") ?? "0",
            }, health, (string?)null, (string?)null);
        });

        // NEW: Services (broken — auto but not running). All flagged warning/critical.
        AddCluster(g, root, "Stopped services", NodeKind.Service, All(map, "services"), s =>
        {
            string name = Get(s, "Name") ?? "";
            string disp = Get(s, "Display") ?? name;
            // Treat well-known critical services as critical.
            bool crit = new[] { "ccmexec", "wuauserv", "winrm", "spooler", "bits" }.Any(k => name.ToLowerInvariant().Contains(k));
            return (disp, new Dictionary<string, string>
            {
                ["Service"] = name, ["Display name"] = disp, ["State"] = Get(s, "State") ?? "", ["Start mode"] = Get(s, "StartMode") ?? "",
            }, crit ? HealthState.Critical : HealthState.Warning, "process.restart-service", "Restart this service");
        });

        // NEW: Local admins
        AddCluster(g, root, "Local admins", NodeKind.Admin, All(map, "admins"), a =>
        {
            string member = Get(a, "Member") ?? "";
            return string.IsNullOrWhiteSpace(member) ? null : (member, new Dictionary<string, string> { ["Administrator"] = member }, HealthState.Normal, (string?)null, (string?)null);
        });

        // NEW: ARP neighbors (passive LAN)
        AddCluster(g, root, "LAN neighbors", NodeKind.Neighbor, All(map, "neighbors"), n =>
        {
            string ip = Get(n, "IP") ?? "";
            return string.IsNullOrWhiteSpace(ip) ? null : (ip, new Dictionary<string, string>
            {
                ["IP address"] = ip, ["MAC"] = Get(n, "MAC") ?? "", ["State"] = Get(n, "State") ?? "",
            }, HealthState.Normal, (string?)null, (string?)null);
        });

        // NEW: Scheduled tasks (non-Microsoft, enabled)
        AddCluster(g, root, "Scheduled tasks", NodeKind.Task, All(map, "tasks"), t =>
        {
            string name = Get(t, "Name") ?? "Task";
            string lastResult = Get(t, "LastResult") ?? "";
            // Non-zero last result = task failed on its last run.
            bool failed = !string.IsNullOrEmpty(lastResult) && lastResult != "0" && lastResult != "267009" && lastResult != "267011";
            return (name, new Dictionary<string, string>
            {
                ["Task"] = name, ["Path"] = Get(t, "Path") ?? "", ["State"] = Get(t, "State") ?? "",
                ["Last run"] = Get(t, "LastRun") ?? "", ["Last result"] = lastResult, ["Next run"] = Get(t, "NextRun") ?? "",
                ["Author"] = Get(t, "Author") ?? "",
            }, failed ? HealthState.Warning : HealthState.Normal, "tech.autoruns", "View autoruns");
        });

        // NEW: Listening ports
        AddCluster(g, root, "Listening ports", NodeKind.Port, All(map, "ports"), p =>
        {
            string port = Get(p, "Port") ?? "";
            string proc = Get(p, "Process") ?? "";
            return string.IsNullOrWhiteSpace(port) ? null : ($"{port}  ({proc})", new Dictionary<string, string>
            {
                ["Port"] = port, ["Bound address"] = Get(p, "Address") ?? "", ["Process"] = proc, ["PID"] = Get(p, "Pid") ?? "",
            }, HealthState.Normal, (string?)null, (string?)null);
        });

        // NEW: Flagged software (presence check)
        AddCluster(g, root, "Key software", NodeKind.Software, All(map, "software"), s =>
        {
            string cat = Get(s, "Category") ?? "";
            bool present = string.Equals(Get(s, "Present"), "True", StringComparison.OrdinalIgnoreCase);
            string name = Get(s, "Name") ?? "";
            string ver = Get(s, "Version") ?? "";
            // Missing SCCM or AV/EDR is critical; other missing is a warning.
            var health = present ? HealthState.Normal
                : (cat.Contains("SCCM") || cat.Contains("Antivirus")) ? HealthState.Critical : HealthState.Warning;
            return ($"{cat}{(present ? "" : " — MISSING")}", new Dictionary<string, string>
            {
                ["Category"] = cat, ["Present"] = present ? "Yes" : "No", ["Product"] = name, ["Version"] = ver,
            }, health, (string?)null, (string?)null);
        });

        // NEW: Certs nearing expiry
        AddCluster(g, root, "Expiring certs", NodeKind.Cert, All(map, "certs"), cdat =>
        {
            string subj = Get(cdat, "Subject") ?? "cert";
            int days = int.TryParse(Get(cdat, "DaysLeft"), out var d) ? d : 999;
            var health = days < 0 ? HealthState.Critical : days < 14 ? HealthState.Critical : HealthState.Warning;
            return ($"{subj} ({days}d)", new Dictionary<string, string>
            {
                ["Subject"] = subj, ["Issuer"] = Get(cdat, "Issuer") ?? "", ["Expires"] = Get(cdat, "Expires") ?? "",
                ["Days left"] = days.ToString(), ["Thumbprint"] = Get(cdat, "Thumbprint") ?? "",
            }, health, (string?)null, (string?)null);
        });

        // NEW: Pending updates
        AddCluster(g, root, "Pending updates", NodeKind.Update, All(map, "updates"), u =>
        {
            string title = Get(u, "Title") ?? "update";
            bool crit = string.Equals(Get(u, "Critical"), "True", StringComparison.OrdinalIgnoreCase);
            string shortTitle = title.Length > 40 ? title.Substring(0, 40) + "…" : title;
            return (shortTitle, new Dictionary<string, string>
            {
                ["Update"] = title, ["KB"] = Get(u, "KB") ?? "", ["Critical"] = crit ? "Yes" : "No",
            }, crit ? HealthState.Warning : HealthState.Normal, "diag.pending-updates", "List pending updates");
        });

        // NEW: Hardware (always present, never collapsed — only 5 items)
        AddCluster(g, root, "Hardware", NodeKind.Hardware, All(map, "hardware"), h =>
        {
            string comp = Get(h, "Component") ?? "";
            string det = Get(h, "Detail") ?? "";
            return (comp, new Dictionary<string, string> { [comp] = det }, HealthState.Normal, (string?)null, (string?)null);
        });

        g.ApplyCollapseState();
        return g;
    }

    // Build a collapsible cluster hub off the root and attach each item as a child.
    private static void AddCluster(GraphModel g, GraphNode root, string title, NodeKind childKind,
        IReadOnlyList<object> items,
        Func<object, (string label, Dictionary<string, string> details, HealthState health, string? actionId, string? actionVerb)?> map)
    {
        var built = items.Select(map).Where(x => x.HasValue).Select(x => x!.Value).ToList();
        if (built.Count == 0) return;

        int worst = built.Count(b => b.health == HealthState.Critical);
        int warn = built.Count(b => b.health == HealthState.Warning);
        var hubHealth = worst > 0 ? HealthState.Critical : warn > 0 ? HealthState.Warning : HealthState.Normal;

        var hub = g.AddNode($"{title} ({built.Count})", NodeKind.Cluster, new()
        {
            ["Category"] = title, ["Items"] = built.Count.ToString(),
            ["Warnings"] = warn.ToString(), ["Critical"] = worst.ToString(),
        });
        hub.ChildCount = built.Count;
        hub.Health = hubHealth;
        // Collapse big clusters by default so the graph stays readable.
        hub.IsCollapsed = built.Count > 8;
        g.AddEdge(root, hub);

        foreach (var b in built)
        {
            var child = g.AddNode(b.label, childKind, b.details);
            child.Health = b.health;
            child.Cluster = hub;
            child.ActionId = b.actionId;
            child.ActionVerb = b.actionVerb;
            g.AddEdge(hub, child);
        }
    }

    // ---- helpers ----
    private static IReadOnlyList<object> All(IReadOnlyDictionary<string, IReadOnlyList<object>> map, string key)
        => map.TryGetValue(key, out var v) ? v : Array.Empty<object>();
    private static object? First(IReadOnlyDictionary<string, IReadOnlyList<object>> map, string key)
        => map.TryGetValue(key, out var v) && v.Count > 0 ? v[0] : null;
    private static string? Get(object? psObj, string prop)
    {
        if (psObj is PSObject pso) return pso.Properties[prop]?.Value?.ToString();
        if (psObj is IDictionary d && d.Contains(prop)) return d[prop]?.ToString();
        return null;
    }
}
