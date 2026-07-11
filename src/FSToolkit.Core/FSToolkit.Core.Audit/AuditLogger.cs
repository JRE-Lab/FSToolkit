using System;
using System.Data.Common;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Data.Sqlite;

namespace FSToolkit.Core.Audit;

public sealed class AuditLogger : IAsyncDisposable
{
	private SqliteConnection _conn;

	private readonly string _dbPath;

	private readonly SemaphoreSlim _writeLock = new SemaphoreSlim(1, 1);

	private string _lastHash = "";

	public string DbPath => _dbPath;

	private AuditLogger(SqliteConnection conn, string dbPath)
	{
		_conn = conn;
		_dbPath = dbPath;
	}

	public static async Task<AuditLogger> CreateAsync(string? overridePath = null)
	{
		string path = overridePath ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "FSToolkit.Next", "audit.db");
		Directory.CreateDirectory(Path.GetDirectoryName(path));
		SqliteConnection conn = new SqliteConnection("Data Source=" + path);
		await ((DbConnection)(object)conn).OpenAsync();
		await InitializeSchemaAsync(conn);
		AuditLogger logger = new AuditLogger(conn, path);
		AuditLogger auditLogger = logger;
		auditLogger._lastHash = await logger.LoadLastHashAsync();
		return logger;
	}

	private static async Task InitializeSchemaAsync(SqliteConnection conn)
	{
		SqliteCommand cmd3 = conn.CreateCommand();
		try
		{
			((DbCommand)(object)cmd3).CommandText = "CREATE TABLE IF NOT EXISTS audit_entries (\n    id INTEGER PRIMARY KEY AUTOINCREMENT,\n    timestamp_utc TEXT NOT NULL,\n    operator TEXT NOT NULL,\n    source TEXT NOT NULL DEFAULT 'UI',\n    session_id TEXT,\n    invocation_id TEXT NOT NULL,\n    action_id TEXT NOT NULL,\n    action_name TEXT NOT NULL,\n    target_computer TEXT,\n    target_user TEXT,\n    parameters_json TEXT,\n    status TEXT NOT NULL,\n    summary TEXT,\n    duration_ms INTEGER,\n    is_sensitive INTEGER NOT NULL DEFAULT 0,\n    error_message TEXT,\n    prev_hash TEXT NOT NULL,\n    row_hash TEXT NOT NULL\n);";
			await ((DbCommand)(object)cmd3).ExecuteNonQueryAsync();
		}
		finally
		{
			((IDisposable)cmd3)?.Dispose();
		}
		cmd3 = conn.CreateCommand();
		try
		{
			((DbCommand)(object)cmd3).CommandText = "PRAGMA table_info(audit_entries)";
			SqliteDataReader r = await cmd3.ExecuteReaderAsync();
			try
			{
				bool hasSession = false;
				while (await ((DbDataReader)(object)r).ReadAsync())
				{
					if (string.Equals(((DbDataReader)(object)r).GetString(1), "session_id", StringComparison.OrdinalIgnoreCase))
					{
						hasSession = true;
					}
				}
				if (!hasSession)
				{
					SqliteCommand alter = conn.CreateCommand();
					try
					{
						((DbCommand)(object)alter).CommandText = "ALTER TABLE audit_entries ADD COLUMN session_id TEXT";
						await ((DbCommand)(object)alter).ExecuteNonQueryAsync();
					}
					finally
					{
						((IDisposable)alter)?.Dispose();
					}
				}
			}
			finally
			{
				((IDisposable)r)?.Dispose();
			}
		}
		finally
		{
			((IDisposable)cmd3)?.Dispose();
		}
		cmd3 = conn.CreateCommand();
		try
		{
			((DbCommand)(object)cmd3).CommandText = "CREATE INDEX IF NOT EXISTS idx_audit_timestamp ON audit_entries(timestamp_utc);\nCREATE INDEX IF NOT EXISTS idx_audit_target ON audit_entries(target_computer);\nCREATE INDEX IF NOT EXISTS idx_audit_action ON audit_entries(action_id);\nCREATE INDEX IF NOT EXISTS idx_audit_operator ON audit_entries(operator);\nCREATE INDEX IF NOT EXISTS idx_audit_source ON audit_entries(source);\nCREATE INDEX IF NOT EXISTS idx_audit_session ON audit_entries(session_id);";
			await ((DbCommand)(object)cmd3).ExecuteNonQueryAsync();
		}
		finally
		{
			((IDisposable)cmd3)?.Dispose();
		}
	}

	public async Task ArchiveAndRotateAsync(string archivePath)
	{
		if (string.IsNullOrWhiteSpace(archivePath))
		{
			throw new ArgumentException("archivePath is required", "archivePath");
		}
		if (string.Equals(archivePath, _dbPath, StringComparison.OrdinalIgnoreCase))
		{
			throw new ArgumentException("archivePath cannot be the same as the live audit DB", "archivePath");
		}
		await _writeLock.WaitAsync();
		try
		{
			await ((DbConnection)(object)_conn).DisposeAsync();
			SqliteConnection.ClearAllPools();
				try
				{
			Directory.CreateDirectory(Path.GetDirectoryName(archivePath));
			File.Move(_dbPath, archivePath);
			SqliteConnection newConn = new SqliteConnection("Data Source=" + _dbPath);
			await ((DbConnection)(object)newConn).OpenAsync();
			await InitializeSchemaAsync(newConn);
			_conn = newConn;
				}
				catch
				{
					// Rotation failed partway; _conn was already disposed + pools cleared above. Re-open a
					// usable connection to whatever DB now exists at _dbPath, otherwise the singleton logger is
					// left on a disposed connection and every later LogAsync/VerifyChain throws until restart.
					SqliteConnection restore = new SqliteConnection("Data Source=" + _dbPath);
					await ((DbConnection)(object)restore).OpenAsync();
					await InitializeSchemaAsync(restore);
					_conn = restore;
					_lastHash = await LoadLastHashAsync();
					throw;
				}
			_lastHash = "";
		}
		finally
		{
			_writeLock.Release();
		}
	}

	private async Task<string> LoadLastHashAsync()
	{
		SqliteCommand cmd = _conn.CreateCommand();
		try
		{
			((DbCommand)(object)cmd).CommandText = "SELECT row_hash FROM audit_entries ORDER BY id DESC LIMIT 1";
			return (await ((DbCommand)(object)cmd).ExecuteScalarAsync())?.ToString() ?? "";
		}
		finally
		{
			((IDisposable)cmd)?.Dispose();
		}
	}

	public async Task LogAsync(AuditEntry entry)
	{
		await _writeLock.WaitAsync();
		try
		{
			string text = ((entry.Parameters != null) ? JsonSerializer.Serialize(entry.Parameters) : null);
			string rowHash = ComputeRowHash(_lastHash, entry, text);
			SqliteCommand cmd = _conn.CreateCommand();
			try
			{
				((DbCommand)(object)cmd).CommandText = "INSERT INTO audit_entries\n    (timestamp_utc, operator, source, session_id, invocation_id, action_id, action_name,\n     target_computer, target_user, parameters_json, status, summary,\n     duration_ms, is_sensitive, error_message, prev_hash, row_hash)\nVALUES\n    ($ts, $op, $src, $sid, $inv, $aid, $an, $tc, $tu, $pj, $st, $sm, $dur, $sens, $err, $prev, $rh)";
				cmd.Parameters.AddWithValue("$ts", (object)entry.TimestampUtc.ToString("o"));
				cmd.Parameters.AddWithValue("$op", (object)entry.Operator);
				cmd.Parameters.AddWithValue("$src", (object)entry.Source.ToString());
				cmd.Parameters.AddWithValue("$sid", ((object)entry.SessionId) ?? ((object)DBNull.Value));
				cmd.Parameters.AddWithValue("$inv", (object)entry.InvocationId);
				cmd.Parameters.AddWithValue("$aid", (object)entry.ActionId);
				cmd.Parameters.AddWithValue("$an", (object)entry.ActionName);
				cmd.Parameters.AddWithValue("$tc", ((object)entry.TargetComputer) ?? ((object)DBNull.Value));
				cmd.Parameters.AddWithValue("$tu", ((object)entry.TargetUser) ?? ((object)DBNull.Value));
				cmd.Parameters.AddWithValue("$pj", ((object)text) ?? ((object)DBNull.Value));
				cmd.Parameters.AddWithValue("$st", (object)entry.Status);
				cmd.Parameters.AddWithValue("$sm", ((object)entry.Summary) ?? ((object)DBNull.Value));
				cmd.Parameters.AddWithValue("$dur", (object)entry.DurationMs);
				cmd.Parameters.AddWithValue("$sens", (object)(entry.IsSensitive ? 1 : 0));
				cmd.Parameters.AddWithValue("$err", ((object)entry.ErrorMessage) ?? ((object)DBNull.Value));
				cmd.Parameters.AddWithValue("$prev", (object)_lastHash);
				cmd.Parameters.AddWithValue("$rh", (object)rowHash);
				await ((DbCommand)(object)cmd).ExecuteNonQueryAsync();
				_lastHash = rowHash;
			}
			finally
			{
				((IDisposable)cmd)?.Dispose();
			}
		}
		finally
		{
			_writeLock.Release();
		}
	}

	private static string ComputeRowHash(string prevHash, AuditEntry e, string? parmsJson)
	{
		// SessionId and ActionName are folded into the hash so they are covered by the tamper-evident
		// chain. This changes the hash format: audit chains created before this change will no longer
		// verify and must be archived/rotated once (Export -> archive) after deploying this build.
		string s = string.Join("|", prevHash, e.TimestampUtc.ToString("o"), e.Operator, e.Source.ToString(), e.SessionId ?? "", e.InvocationId, e.ActionId, e.ActionName, e.TargetComputer ?? "", e.TargetUser ?? "", parmsJson ?? "", e.Status, e.Summary ?? "", e.DurationMs.ToString(), e.IsSensitive ? "1" : "0", e.ErrorMessage ?? "");
		return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(s)));
	}

	public async Task<AuditVerificationResult> VerifyChainAsync()
	{
		SqliteCommand cmd = _conn.CreateCommand();
		try
		{
			((DbCommand)(object)cmd).CommandText = "SELECT * FROM audit_entries ORDER BY id ASC";
			SqliteDataReader reader = await cmd.ExecuteReaderAsync();
			try
			{
				string prev = "";
				long checkedRows = 0L;
				while (await ((DbDataReader)(object)reader).ReadAsync())
				{
					AuditSource result;
					AuditEntry e = new AuditEntry
					{
						TimestampUtc = DateTimeOffset.Parse(((DbDataReader)(object)reader).GetString(((DbDataReader)(object)reader).GetOrdinal("timestamp_utc"))),
						Operator = ((DbDataReader)(object)reader).GetString(((DbDataReader)(object)reader).GetOrdinal("operator")),
						Source = (Enum.TryParse<AuditSource>(((DbDataReader)(object)reader).GetString(((DbDataReader)(object)reader).GetOrdinal("source")), out result) ? result : AuditSource.UI),
						InvocationId = ((DbDataReader)(object)reader).GetString(((DbDataReader)(object)reader).GetOrdinal("invocation_id")),
						ActionId = ((DbDataReader)(object)reader).GetString(((DbDataReader)(object)reader).GetOrdinal("action_id")),
						ActionName = ((DbDataReader)(object)reader).GetString(((DbDataReader)(object)reader).GetOrdinal("action_name")),
						SessionId = (((DbDataReader)(object)reader).IsDBNull(((DbDataReader)(object)reader).GetOrdinal("session_id")) ? null : ((DbDataReader)(object)reader).GetString(((DbDataReader)(object)reader).GetOrdinal("session_id"))),
						TargetComputer = (((DbDataReader)(object)reader).IsDBNull(((DbDataReader)(object)reader).GetOrdinal("target_computer")) ? null : ((DbDataReader)(object)reader).GetString(((DbDataReader)(object)reader).GetOrdinal("target_computer"))),
						TargetUser = (((DbDataReader)(object)reader).IsDBNull(((DbDataReader)(object)reader).GetOrdinal("target_user")) ? null : ((DbDataReader)(object)reader).GetString(((DbDataReader)(object)reader).GetOrdinal("target_user"))),
						Status = ((DbDataReader)(object)reader).GetString(((DbDataReader)(object)reader).GetOrdinal("status")),
						Summary = (((DbDataReader)(object)reader).IsDBNull(((DbDataReader)(object)reader).GetOrdinal("summary")) ? null : ((DbDataReader)(object)reader).GetString(((DbDataReader)(object)reader).GetOrdinal("summary"))),
						DurationMs = ((DbDataReader)(object)reader).GetInt64(((DbDataReader)(object)reader).GetOrdinal("duration_ms")),
						IsSensitive = (((DbDataReader)(object)reader).GetInt32(((DbDataReader)(object)reader).GetOrdinal("is_sensitive")) == 1),
						ErrorMessage = (((DbDataReader)(object)reader).IsDBNull(((DbDataReader)(object)reader).GetOrdinal("error_message")) ? null : ((DbDataReader)(object)reader).GetString(((DbDataReader)(object)reader).GetOrdinal("error_message")))
					};
					string parmsJson = (((DbDataReader)(object)reader).IsDBNull(((DbDataReader)(object)reader).GetOrdinal("parameters_json")) ? null : ((DbDataReader)(object)reader).GetString(((DbDataReader)(object)reader).GetOrdinal("parameters_json")));
					string @string = ((DbDataReader)(object)reader).GetString(((DbDataReader)(object)reader).GetOrdinal("row_hash"));
					if (((DbDataReader)(object)reader).GetString(((DbDataReader)(object)reader).GetOrdinal("prev_hash")) != prev)
					{
						return new AuditVerificationResult(Valid: false, checkedRows, $"Broken chain at row {checkedRows + 1}: prev_hash mismatch");
					}
					if (ComputeRowHash(prev, e, parmsJson) != @string)
					{
						return new AuditVerificationResult(Valid: false, checkedRows, $"Tampering detected at row {checkedRows + 1}");
					}
					prev = @string;
					checkedRows++;
				}
				return new AuditVerificationResult(Valid: true, checkedRows, null);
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

	public async ValueTask DisposeAsync()
	{
		_writeLock.Dispose();
		await ((DbConnection)(object)_conn).DisposeAsync();
	}
}
