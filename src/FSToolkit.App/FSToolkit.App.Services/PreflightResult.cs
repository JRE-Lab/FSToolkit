namespace FSToolkit.App.Services;

public sealed record PreflightResult(string Input, string ResolvedAs, bool PingOk, bool WinRmOk, bool SmbOk, bool RpcOk, string Summary)
{
	public bool AnyReachable
	{
		get
		{
			if (!PingOk && !WinRmOk && !SmbOk)
			{
				return RpcOk;
			}
			return true;
		}
	}

	public bool RemoteAdminReady
	{
		get
		{
			if (!WinRmOk)
			{
				if (SmbOk)
				{
					return RpcOk;
				}
				return false;
			}
			return true;
		}
	}
}
