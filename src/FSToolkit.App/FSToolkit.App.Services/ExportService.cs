using System;
using System.Collections.Generic;
using System.Data.Common;
using System.IO;
using System.IO.Compression;
using System.Text;
using System.Threading.Tasks;
using FSToolkit.Core.Actions;
using Microsoft.Data.Sqlite;

namespace FSToolkit.App.Services;

public static class ExportService
{
	public static void ExportOutputToText(IEnumerable<ActionOutput> lines, string path)
	{
		//IL_0095: Unknown result type (might be due to invalid IL or missing references)
		using StreamWriter streamWriter = new StreamWriter(path, append: false, Encoding.UTF8);
		streamWriter.WriteLine("# FSToolkit.Next output export");
		streamWriter.WriteLine($"# Generated: {DateTimeOffset.Now:yyyy-MM-dd HH:mm:ss zzz}");
		streamWriter.WriteLine(new string('-', 60));
		foreach (ActionOutput line in lines)
		{
			streamWriter.WriteLine($"{line.Timestamp:HH:mm:ss.fff}  [{line.Kind,-8}]  {line.Text}");
		}
	}

	public static void ExportOutputToCsv(IEnumerable<ActionOutput> lines, string path)
	{
		//IL_0052: Unknown result type (might be due to invalid IL or missing references)
		using StreamWriter streamWriter = new StreamWriter(path, append: false, Encoding.UTF8);
		streamWriter.WriteLine("Timestamp,Kind,Text");
		foreach (ActionOutput line in lines)
		{
			streamWriter.WriteLine($"{line.Timestamp:o},{line.Kind},{CsvEscape(line.Text)}");
		}
	}

	public static async Task ExportAuditLogAsync(string path, DateTimeOffset? since = null)
	{
		string auditDbPath = PortableMode.AuditDbPath;
		if (!File.Exists(auditDbPath))
		{
			throw new FileNotFoundException("Audit database not found — no actions have been logged yet.", auditDbPath);
		}
		SqliteConnection conn = new SqliteConnection("Data Source=" + auditDbPath + ";Mode=ReadOnly");
		try
		{
			await ((DbConnection)(object)conn).OpenAsync();
			SqliteCommand cmd = conn.CreateCommand();
			try
			{
				((DbCommand)(object)cmd).CommandText = "SELECT timestamp_utc, operator, source, session_id, action_id, action_name, target_computer, target_user,\n       status, summary, duration_ms, is_sensitive, error_message\nFROM audit_entries" + (since.HasValue ? " WHERE timestamp_utc >= $since" : "") + " ORDER BY id ASC";
				if (since.HasValue)
				{
					cmd.Parameters.AddWithValue("$since", (object)since.Value.ToString("o"));
				}
				SqliteDataReader reader = await cmd.ExecuteReaderAsync();
				try
				{
					using StreamWriter sw = new StreamWriter(path, append: false, Encoding.UTF8);
					sw.WriteLine("Timestamp,Operator,Source,SessionId,ActionId,ActionName,Target,User,Status,Summary,DurationMs,Sensitive,Error");
					while (await ((DbDataReader)(object)reader).ReadAsync())
					{
						sw.WriteLine(string.Join(",", CsvEscape(((DbDataReader)(object)reader).GetString(0)), CsvEscape(((DbDataReader)(object)reader).GetString(1)), CsvEscape(((DbDataReader)(object)reader).GetString(2)), CsvEscape(((DbDataReader)(object)reader).IsDBNull(3) ? "" : ((DbDataReader)(object)reader).GetString(3)), CsvEscape(((DbDataReader)(object)reader).GetString(4)), CsvEscape(((DbDataReader)(object)reader).GetString(5)), CsvEscape(((DbDataReader)(object)reader).IsDBNull(6) ? "" : ((DbDataReader)(object)reader).GetString(6)), CsvEscape(((DbDataReader)(object)reader).IsDBNull(7) ? "" : ((DbDataReader)(object)reader).GetString(7)), CsvEscape(((DbDataReader)(object)reader).GetString(8)), CsvEscape(((DbDataReader)(object)reader).IsDBNull(9) ? "" : ((DbDataReader)(object)reader).GetString(9)), ((DbDataReader)(object)reader).GetInt64(10), ((DbDataReader)(object)reader).GetInt32(11), CsvEscape(((DbDataReader)(object)reader).IsDBNull(12) ? "" : ((DbDataReader)(object)reader).GetString(12))));
					}
				}
				finally
				{
					((IDisposable)reader)?.Dispose();
				}
			}
			finally
			{
				((IDisposable)cmd)?.Dispose();
			}
		}
		finally
		{
			((IDisposable)conn)?.Dispose();
		}
	}

	private static string CsvEscape(string? s)
	{
		if (string.IsNullOrEmpty(s))
		{
			return "";
		}
		bool num = s.Contains(',') || s.Contains('"') || s.Contains('\n') || s.Contains('\r');
		string text = s.Replace("\"", "\"\"");
		if (!num)
		{
			return text;
		}
		return "\"" + text + "\"";
	}

	public static async Task<int> ExportSessionReportAsync(string sessionId, string outputPath, string operatorName, string? targetHint = null)
	{
		string auditDbPath = PortableMode.AuditDbPath;
		if (!File.Exists(auditDbPath))
		{
			throw new FileNotFoundException("Audit database not found — no actions have been logged yet.", auditDbPath);
		}
		SqliteConnection conn = new SqliteConnection("Data Source=" + auditDbPath + ";Mode=ReadOnly");
		try
		{
			await ((DbConnection)(object)conn).OpenAsync();
			SqliteCommand cmd = conn.CreateCommand();
			try
			{
				((DbCommand)(object)cmd).CommandText = "SELECT timestamp_utc, action_id, action_name, target_computer, target_user, status,\n       summary, duration_ms, is_sensitive, error_message\nFROM audit_entries\nWHERE session_id = $sid\nORDER BY id ASC";
				cmd.Parameters.AddWithValue("$sid", (object)sessionId);
				SqliteDataReader reader = await cmd.ExecuteReaderAsync();
				try
				{
					using StreamWriter sw = new StreamWriter(outputPath, append: false, Encoding.UTF8);
					sw.WriteLine("# FSToolkit.Next — Session report");
					sw.WriteLine();
					sw.WriteLine("- **Operator:** " + operatorName);
					sw.WriteLine("- **Session ID:** `" + sessionId + "`");
					if (!string.IsNullOrWhiteSpace(targetHint))
					{
						sw.WriteLine("- **Target:** " + targetHint);
					}
					sw.WriteLine($"- **Generated:** {DateTimeOffset.Now:yyyy-MM-dd HH:mm:ss zzz}");
					sw.WriteLine();
					sw.WriteLine("| Time | Action | Target | User | Status | Duration | Summary |");
					sw.WriteLine("|---|---|---|---|---|---|---|");
					int rows = 0;
					int failed = 0;
					int cancelled = 0;
					List<string> failures = new List<string>();
					while (await ((DbDataReader)(object)reader).ReadAsync())
					{
						string value = DateTimeOffset.Parse(((DbDataReader)(object)reader).GetString(0)).LocalDateTime.ToString("HH:mm:ss");
						string @string = ((DbDataReader)(object)reader).GetString(1);
						string string2 = ((DbDataReader)(object)reader).GetString(2);
						string value2 = (((DbDataReader)(object)reader).IsDBNull(3) ? "" : ((DbDataReader)(object)reader).GetString(3));
						string value3 = (((DbDataReader)(object)reader).IsDBNull(4) ? "" : ((DbDataReader)(object)reader).GetString(4));
						string string3 = ((DbDataReader)(object)reader).GetString(5);
						string text = (((DbDataReader)(object)reader).IsDBNull(6) ? "" : ((DbDataReader)(object)reader).GetString(6));
						long @int = ((DbDataReader)(object)reader).GetInt64(7);
						bool flag = ((DbDataReader)(object)reader).GetInt32(8) == 1;
						string text2 = (((DbDataReader)(object)reader).IsDBNull(9) ? "" : ((DbDataReader)(object)reader).GetString(9));
						string text3 = string3 switch
						{
							"Success" => "✅ Success", 
							"Failure" => "❌ Failure", 
							"Cancelled" => "⊘ Cancelled", 
							_ => string3, 
						};
						if (flag)
						{
							text3 += " \ud83d\udd12";
						}
						string text4 = (text ?? "").Replace("|", "\\|").Replace("\n", " ").Replace("\r", "");
						if (text4.Length > 120)
						{
							text4 = text4.Substring(0, 117) + "...";
						}
						sw.WriteLine($"| {value} | `{@string}` ({string2}) | {value2} | {value3} | {text3} | {@int} ms | {text4} |");
						rows++;
						if (string3 == "Cancelled") { cancelled++; }
						if (string3 == "Failure")
						{
							failed++;
							failures.Add($"- **{value} `{@string}` against {value2}** — {text4}{(string.IsNullOrEmpty(text2) ? "" : ("  \n  Error: `" + text2.Split('\n')[0] + "`"))}");
						}
					}
					sw.WriteLine();
					sw.WriteLine($"**Total:** {rows} action(s), {rows - failed - cancelled} succeeded, {failed} failed, {cancelled} cancelled.");
					if (failures.Count > 0)
					{
						sw.WriteLine();
						sw.WriteLine("## Failures");
						foreach (string item in failures)
						{
							sw.WriteLine(item);
						}
					}
					return rows;
				}
				finally
				{
					((IDisposable)reader)?.Dispose();
				}
			}
			finally
			{
				((IDisposable)cmd)?.Dispose();
			}
		}
		finally
		{
			((IDisposable)conn)?.Dispose();
		}
	}

	public static string CollectDiagnosticBundle(string? outputPath = null)
	{
		string text = outputPath ?? Path.Combine(Path.GetTempPath(), $"fstoolkit-diag-{DateTime.Now:yyyyMMdd-HHmmss}.zip");
		using ZipArchive zipArchive = ZipFile.Open(text, ZipArchiveMode.Create);
		if (Directory.Exists(PortableMode.LogsDirectory))
		{
			string[] files = Directory.GetFiles(PortableMode.LogsDirectory, "*.log");
			foreach (string text2 in files)
			{
				zipArchive.CreateEntryFromFile(text2, "logs/" + Path.GetFileName(text2));
			}
		}
		if (File.Exists(PortableMode.AuditDbPath))
		{
			string text3 = Path.Combine(Path.GetTempPath(), $"audit-snapshot-{Guid.NewGuid():n}.db");
			try
			{
				File.Copy(PortableMode.AuditDbPath, text3, overwrite: true);
				zipArchive.CreateEntryFromFile(text3, "audit.db");
			}
			finally
			{
				try
				{
					File.Delete(text3);
				}
				catch
				{
				}
			}
		}
		if (File.Exists(PortableMode.SettingsPath))
		{
			zipArchive.CreateEntryFromFile(PortableMode.SettingsPath, "settings.json");
		}
		using (Stream stream = zipArchive.CreateEntry("environment.txt").Open())
		{
			using StreamWriter streamWriter = new StreamWriter(stream, Encoding.UTF8);
			streamWriter.WriteLine($"Generated     : {DateTimeOffset.Now:o}");
			streamWriter.WriteLine("Operator      : " + Environment.UserName);
			streamWriter.WriteLine("Machine       : " + Environment.MachineName);
			streamWriter.WriteLine($"OS            : {Environment.OSVersion}");
			streamWriter.WriteLine($".NET runtime  : {Environment.Version}");
			Version version = typeof(ExportService).Assembly.GetName().Version;
			streamWriter.WriteLine($"App version   : {version}");
			streamWriter.WriteLine($"Portable mode : {PortableMode.IsPortable}");
			streamWriter.WriteLine("Exe directory : " + PortableMode.ExeDirectory);
			streamWriter.WriteLine("Base directory: " + AppContext.BaseDirectory);
			streamWriter.WriteLine("Logs          : " + PortableMode.LogsDirectory);
			streamWriter.WriteLine("Audit DB      : " + PortableMode.AuditDbPath);
			streamWriter.WriteLine("Settings      : " + PortableMode.SettingsPath);
		}
		return text;
	}
}
