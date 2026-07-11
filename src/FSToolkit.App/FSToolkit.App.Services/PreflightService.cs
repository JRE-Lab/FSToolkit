using System;
using System.Collections.Generic;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;
using FSToolkit.Core.PowerShell;

namespace FSToolkit.App.Services;

public sealed class PreflightService
{
    private sealed record CachedProbe(PreflightResult Result, DateTimeOffset FetchedAt);

    private static readonly TimeSpan CacheTtl = TimeSpan.FromSeconds(30.0);

    // Auto-detected DNS suffixes from the host's own network config, refreshed on demand.
    // A user override (set in Settings) takes precedence so the tool works at any site.
    private static string[] _detectedSuffixes = LoadDnsSuffixes();
    private static string? _suffixOverride;

    /// <summary>Suffixes the resolver will actually try, override first then host-detected.</summary>
    public static IReadOnlyList<string> EffectiveSuffixes
    {
        get
        {
            var list = new List<string>();
            if (!string.IsNullOrWhiteSpace(_suffixOverride))
            {
                foreach (var s in _suffixOverride.Split(new[] { ',', ';', ' ' }, StringSplitOptions.RemoveEmptyEntries))
                    if (!list.Contains(s.Trim(), StringComparer.OrdinalIgnoreCase)) list.Add(s.Trim());
            }
            foreach (var s in _detectedSuffixes)
                if (!list.Contains(s, StringComparer.OrdinalIgnoreCase)) list.Add(s);
            return list;
        }
    }

    /// <summary>What the host reported on its own (for display in Settings).</summary>
    public static IReadOnlyList<string> DetectedSuffixes => _detectedSuffixes;

    /// <summary>The user's override string (comma/space separated), or null/empty if none.</summary>
    public static string? SuffixOverride
    {
        get => _suffixOverride;
        set => _suffixOverride = string.IsNullOrWhiteSpace(value) ? null : value.Trim();
    }

    /// <summary>Re-read the host's network config (call after a network change).</summary>
    public static void RefreshDetectedSuffixes() => _detectedSuffixes = LoadDnsSuffixes();

    // DNS on corporate networks can be slow on cold lookups (observed 2+ seconds on a large corporate AD).
    // 1.5s was too aggressive and produced false "DNS: not found" on valid hosts.
    private static readonly TimeSpan DnsTimeout = TimeSpan.FromSeconds(3.0);
    private static readonly TimeSpan PingTimeout = TimeSpan.FromSeconds(2.0);
    private static readonly TimeSpan PortTimeout = TimeSpan.FromSeconds(2.0);

    private readonly PowerShellHost _ps;
    private readonly ConcurrentDictionary<string, CachedProbe> _cache =
        new ConcurrentDictionary<string, CachedProbe>(StringComparer.OrdinalIgnoreCase);

    public PreflightService(PowerShellHost ps)
    {
        _ps = ps;
    }

    public async Task<PreflightResult> CheckAsync(string computer, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(computer))
            return new PreflightResult(computer, "", PingOk: false, WinRmOk: false, SmbOk: false, RpcOk: false, "(no target)");

        if (_cache.TryGetValue(computer, out CachedProbe value) && DateTimeOffset.UtcNow - value.FetchedAt < CacheTtl)
            return value.Result;

        Stopwatch sw = Stopwatch.StartNew();
        PreflightResult best = null;

        // Self-target: don't network-probe our own box (loopback probes are unreliable and the
        // action runs locally anyway). Report ready immediately.
        if (IsLocalMachine(computer))
        {
            var localResult = new PreflightResult(computer, "localhost", PingOk: true, WinRmOk: true, SmbOk: true, RpcOk: true,
                $"Local machine ({computer}) - runs locally");
            _cache[computer] = new CachedProbe(localResult, DateTimeOffset.UtcNow);
            return localResult;
        }

        bool firstCandidate = true;
        foreach (string name in BuildCandidateNames(computer))
        {
            ct.ThrowIfCancellationRequested();
            IPAddress addr = await ResolveHostAsync(name, ct, allowRetry: firstCandidate);
            firstCandidate = false;
            if (addr == null)
            {
                if (best == null)
                    best = new PreflightResult(computer, name, PingOk: false, WinRmOk: false, SmbOk: false, RpcOk: false, "DNS: not found");
                continue;
            }

            Task<bool> pingTask = PingAsync(addr, ct);
            Task<bool> winrmTask = TestPortAsync(addr, 5985, ct);
            Task<bool> smbTask = TestPortAsync(addr, 445, ct);
            Task<bool> rpcTask = TestPortAsync(addr, 135, ct);
            await Task.WhenAll(pingTask, winrmTask, smbTask, rpcTask);

            PreflightResult r = new PreflightResult(computer, name, pingTask.Result, winrmTask.Result, smbTask.Result, rpcTask.Result,
                BuildSummary(name, addr, pingTask.Result, winrmTask.Result, smbTask.Result, rpcTask.Result, sw.ElapsedMilliseconds));

            // Stop at the FIRST candidate that is reachable in any way (ping/WinRM/SMB/RPC).
            // This prevents the suffix loop from continuing past the real box and accidentally
            // matching a wildcard/wrong host on a later candidate. The bare name is tried first,
            // so a reachable bare name wins immediately.
            if (r.AnyReachable)
            {
                _cache[computer] = new CachedProbe(r, DateTimeOffset.UtcNow);
                return r;
            }
            if (best == null || best.Summary == "DNS: not found")
                best = r;
        }

        PreflightResult result = best ?? new PreflightResult(computer, "", PingOk: false, WinRmOk: false, SmbOk: false, RpcOk: false, "Unreachable");
        _cache[computer] = new CachedProbe(result, DateTimeOffset.UtcNow);
        return result;
    }

    public void Invalidate(string computer)
    {
        if (!string.IsNullOrWhiteSpace(computer))
            _cache.TryRemove(computer, out _);
    }

    private static bool IsLocalMachine(string target)
    {
        if (string.IsNullOrWhiteSpace(target)) return false;
        string t = target.Trim();
        if (t == "." || t.Equals("localhost", StringComparison.OrdinalIgnoreCase) || t == "127.0.0.1" || t == "::1")
            return true;
        try
        {
            string localHost = Environment.MachineName;
            if (t.Equals(localHost, StringComparison.OrdinalIgnoreCase)) return true;
            if (t.Split('.')[0].Equals(localHost, StringComparison.OrdinalIgnoreCase)) return true;
            foreach (var ip in Dns.GetHostAddresses(localHost))
                if (ip.ToString().Equals(t, StringComparison.OrdinalIgnoreCase)) return true;
        }
        catch { }
        return false;
    }

    private static IEnumerable<string> BuildCandidateNames(string input)
    {
        yield return input;
        if (input.Contains('.')) yield break;
        foreach (string suffix in EffectiveSuffixes)
            yield return input + "." + suffix.TrimStart('.');
    }

    private static string[] LoadDnsSuffixes()
    {
        try
        {
            IPGlobalProperties props = IPGlobalProperties.GetIPGlobalProperties();
            List<string> list = new List<string>();
            if (!string.IsNullOrWhiteSpace(props.DomainName))
                list.Add(props.DomainName);
            foreach (NetworkInterface nic in NetworkInterface.GetAllNetworkInterfaces())
            {
                if (nic.OperationalStatus != OperationalStatus.Up) continue;
                IPInterfaceProperties ip = nic.GetIPProperties();
                if (!string.IsNullOrWhiteSpace(ip.DnsSuffix) && !list.Contains(ip.DnsSuffix, StringComparer.OrdinalIgnoreCase))
                    list.Add(ip.DnsSuffix);
            }
            return list.ToArray();
        }
        catch
        {
            return Array.Empty<string>();
        }
    }

    private static async Task<IPAddress?> ResolveHostAsync(string host, CancellationToken ct, bool allowRetry = true)
    {
        // The first candidate (bare name) gets a retry because corporate DNS often misses on a cold
        // lookup then succeeds. Later suffix candidates fail fast — retrying every miss made Enter
        // slow when several suffixes were configured.
        int attempts = allowRetry ? 2 : 1;
        for (int attempt = 0; attempt < attempts; attempt++)
        {
            try
            {
                using CancellationTokenSource cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
                cts.CancelAfter(DnsTimeout);
                IPHostEntry entry = await Dns.GetHostEntryAsync(host, cts.Token);

                // Guard against wildcard / suffix-search mismatches: the resolved canonical name's
                // short name must EXACTLY equal what we asked for. (A loose StartsWith check wrongly
                // accepts "2" as a match for "ws-1234".)
                string askedShort = host.Split('.')[0].Trim().ToLowerInvariant();
                string gotShort = (entry.HostName ?? "").Split('.')[0].Trim().ToLowerInvariant();
                if (!string.IsNullOrEmpty(gotShort) && !string.IsNullOrEmpty(askedShort)
                    && gotShort != askedShort)
                {
                    // DNS handed us a different machine (wildcard or truncated match) — reject it.
                    return null;
                }

                IPAddress addr = entry.AddressList.FirstOrDefault(a => a.AddressFamily == AddressFamily.InterNetwork)
                                 ?? entry.AddressList.FirstOrDefault();
                if (addr != null) return addr;
            }
            catch when (attempt == 0 && allowRetry)
            {
                // swallow and retry once
            }
            catch
            {
                return null;
            }
        }
        return null;
    }

    private static async Task<bool> PingAsync(IPAddress addr, CancellationToken ct)
    {
        try
        {
            using Ping ping = new Ping();
            PingReply reply = await ping.SendPingAsync(addr, PingTimeout);
            return reply.Status == IPStatus.Success;
        }
        catch
        {
            return false;
        }
    }

    private static async Task<bool> TestPortAsync(IPAddress addr, int port, CancellationToken ct)
    {
        using CancellationTokenSource cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        cts.CancelAfter(PortTimeout);
        try
        {
            using TcpClient client = new TcpClient();
            await client.ConnectAsync(addr, port, cts.Token);
            return client.Connected;
        }
        catch (OperationCanceledException) { return false; }
        catch (SocketException) { return false; }
        catch (ObjectDisposedException) { return false; }
        catch { return false; }
    }

    private static string BuildSummary(string name, IPAddress addr, bool ping, bool winrm, bool smb, bool rpc, long ms)
    {
        List<string> list = new List<string>();
        if (ping) list.Add("ping");
        if (winrm) list.Add("WinRM");
        if (smb) list.Add("SMB");
        if (rpc) list.Add("RPC");
        string ep = $"{name} [{addr}]";
        if (list.Count != 0)
            return $"Reachable via {string.Join(", ", list)} — {ep} ({ms}ms)";
        return $"Resolved {ep} but unreachable ({ms}ms)";
    }
}
