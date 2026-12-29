using System;
using System.Collections.Generic;
using System.Linq;

namespace FSToolkit.App.Services;

// Made-up workstation data for `FSToolkit.Next.exe --sample`. It has the same shape as the
// collector output, so the normal graph code draws it. Addresses come from the ranges reserved
// for documentation (RFC 5737) and names use example.com.
internal static class SampleData
{
    public const string Target = "SAMPLE-WS01";

    public static bool IsSample(string target) => string.Equals(target, Target, StringComparison.Ordinal);

    public static IReadOnlyDictionary<string, IReadOnlyList<object>> Create() =>
        new Dictionary<string, IReadOnlyList<object>>
        {
            ["system"] = Rows("Name|Model|OS|Build", "SAMPLE-WS01|Example Desktop 100|Microsoft Windows 11 Pro|22631"),
            ["reboot"] = Rows("Pending", "True"),
            ["adapters"] = Rows("Adapter|MAC|IPv4|Gateway|DNS", "Ethernet|02-00-00-00-00-01|192.0.2.25|192.0.2.1|192.0.2.53"),
            ["connections"] = Rows("Remote|Ports|Count", "198.51.100.10|443|4", "198.51.100.22|443|2", "192.0.2.40|445|1"),
            ["usb"] = Rows("Name|Manufacturer|DeviceType|VID|PID|InstanceId",
                "Sample keyboard|Example|Keyboard|0000|0001|USB-1", "Sample scanner|Example|Image|0000|0002|USB-2"),
            ["disks"] = Rows("Drive|FreeGB|SizeGB|FreePct", "C:|18.9|237.0|8", "D:|310.4|476.9|65"),
            ["mapped"] = Rows("Drive|UNC", @"S:|\\files.example.com\shared"),
            ["sessions"] = Rows("User", "sample.user"),
            ["printers"] = Rows("Name|Status|Port|Default|Jobs|Stuck",
                "Front desk printer|Normal|192.0.2.60|True|3|2", "Label printer|Normal|192.0.2.61|False|0|0"),
            ["services"] = Rows("Name|Display|State|StartMode",
                "Spooler|Print Spooler|Stopped|Auto", "SampleAgent|Sample inventory agent|Stopped|Auto"),
            ["admins"] = Rows("Member", "Administrator", "Sample Admins"),
            ["tasks"] = Rows("Name|Path|State|LastResult|Author",
                "Nightly backup|\\|Ready|1|Sample Admins", "Inventory sync|\\|Ready|0|Sample Admins"),
            ["ports"] = Rows("Port|Address|Process|Pid", "135|0.0.0.0|svchost|1020", "445|0.0.0.0|System|4", "5985|0.0.0.0|System|4"),
            ["software"] = Rows("Category|Present|Name|Version",
                "Antivirus / EDR|True|Sample Endpoint Protection|1.0", "VPN Client|False|(not found)|"),
            ["certs"] = Rows("Subject|Issuer|Expires|DaysLeft|Thumbprint", "sample-ws01.example.com|Example CA|2030-01-01|9|SAMPLE"),
            ["updates"] = Rows("Title|Critical|KB", "Sample security update|True|0000001", "Sample driver update|False|0000002"),
            ["hardware"] = Rows("Component|Detail", "CPU|Example CPU (8C/16T)", "RAM|16 GB across 2 module(s)", "TPM|Present=True Ready=True"),
        };

    private static IReadOnlyList<object> Rows(string header, params string[] rows)
    {
        string[] names = header.Split('|');
        return rows.Select(row =>
        {
            string[] values = row.Split('|');
            return (object)names.Zip(values).ToDictionary(p => p.First, p => p.Second);
        }).ToList();
    }
}
