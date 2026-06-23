using System;
using System.Collections;
using System.Collections.Generic;
using System.Management.Automation;
using System.Threading;
using System.Threading.Tasks;
using FSToolkit.Core.Actions;
using FSToolkit.Core.PowerShell;

namespace FSToolkit.App.Services;

public sealed class TargetOverviewService
{
	private readonly PowerShellHost _ps;

	public TargetOverviewService(PowerShellHost ps)
	{
		_ps = ps;
	}

	public async Task<TargetOverview> LoadAsync(string target, IProgress<ActionOutput> progress, CancellationToken ct)
	{
		Dictionary<string, string> dictionary = new Dictionary<string, string>
		{
			["system"] = "$os = Get-CimInstance Win32_OperatingSystem -EA SilentlyContinue\n$cs = Get-CimInstance Win32_ComputerSystem -EA SilentlyContinue\n$bi = Get-CimInstance Win32_BIOS -EA SilentlyContinue\n[pscustomobject]@{\n    Model        = \"$($cs.Manufacturer) $($cs.Model)\"\n    OS           = \"$($os.Caption) ($($os.BuildNumber))\"\n    RAMGB        = [math]::Round($cs.TotalPhysicalMemory/1GB, 1)\n    Serial       = $bi.SerialNumber\n    Uptime       = ((Get-Date) - $os.LastBootUpTime).ToString('d\\.hh\\:mm')\n}",
			["network"] = "$a = Get-NetIPConfiguration -ErrorAction SilentlyContinue |\n     Where-Object { $_.IPv4Address -and $_.NetAdapter.Status -eq 'Up' } |\n     Select-Object -First 1\nif ($a) {\n    [pscustomobject]@{\n        IPv4    = ($a.IPv4Address.IPAddress -join ', ')\n        Gateway = ($a.IPv4DefaultGateway.NextHop -join ', ')\n        DNS     = ($a.DNSServer | Where-Object { $_.AddressFamily -eq 2 } | ForEach-Object { $_.ServerAddresses } | Where-Object { $_ }) -join ', '\n        Adapter = $a.InterfaceAlias\n    }\n} else {\n    [pscustomobject]@{ IPv4=''; Gateway=''; DNS=''; Adapter='(no active adapter)' }\n}",
			["gpo"] = "$reg = 'HKLM:\\SOFTWARE\\Microsoft\\Windows\\CurrentVersion\\Group Policy\\State\\Machine\\Extension-List\\{00000000-0000-0000-0000-000000000000}'\nif (Test-Path $reg) {\n    $p = Get-ItemProperty $reg\n    [pscustomobject]@{ LastUpdate = [DateTime]::FromFileTime($p.EndTimeHi * [long]::Parse('100000000',16) + $p.EndTimeLo).ToString('yyyy-MM-dd HH:mm') }\n} else {\n    # Fallback via gpresult\n    try {\n        $g = gpresult /r /scope:computer 2>$null | Select-String 'Last time Group Policy was applied'\n        [pscustomobject]@{ LastUpdate = ($g -replace '.*:\\s*','').Trim() }\n    } catch {\n        [pscustomobject]@{ LastUpdate = '(unknown)' }\n    }\n}",
			["sessions"] = "try {\n    $q = quser 2>$null\n    if ($q) {\n        $names = $q | Select-Object -Skip 1 | ForEach-Object { (($_ -replace '^[>\\s]+','') -split '\\s+')[0] }\n        $names = $names | Where-Object { $_ }\n        [pscustomobject]@{ Users = ($names -join ', '); Count = @($names).Count }\n    } else { [pscustomobject]@{ Users='(no sessions)'; Count=0 } }\n} catch { [pscustomobject]@{ Users='(unavailable)'; Count=0 } }"
		};
		IReadOnlyDictionary<string, IReadOnlyList<object>> map = await _ps.RunInSessionAsync(target, (IReadOnlyDictionary<string, string>)dictionary, progress, ct);
		return new TargetOverview(target, FirstOrNull(map, "system"), FirstOrNull(map, "network"), FirstOrNull(map, "gpo"), FirstOrNull(map, "sessions"), DateTimeOffset.Now);
	}

	private static IDictionary<string, object?>? FirstOrNull(IReadOnlyDictionary<string, IReadOnlyList<object>> map, string key)
	{
		if (!map.TryGetValue(key, out IReadOnlyList<object> value) || value.Count == 0)
		{
			return null;
		}
		return Flatten(value[0]);
	}

	private static IDictionary<string, object?> Flatten(object raw)
	{
		Dictionary<string, object> dictionary = new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase);
		PSObject val = (PSObject)((raw is PSObject) ? raw : null);
		if (val != null)
		{
			foreach (PSPropertyInfo property in val.Properties)
			{
				dictionary[((PSMemberInfo)property).Name] = ((PSMemberInfo)property).Value;
			}
		}
		else if (raw is IDictionary dictionary2)
		{
			foreach (object key in dictionary2.Keys)
			{
				dictionary[key?.ToString() ?? ""] = dictionary2[key];
			}
		}
		else
		{
			dictionary["Value"] = raw?.ToString();
		}
		return dictionary;
	}
}
