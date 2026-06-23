using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.CompilerServices;

namespace FSToolkit.Core.Actions;

internal static class ScriptResolver
{
	[CompilerGenerated]
	private sealed class _003CEnumerateBaseDirectories_003Ed__1 : IEnumerable<string>, IEnumerable, IEnumerator<string>, IEnumerator, IDisposable
	{
		private int _003C_003E1__state;

		private string _003C_003E2__current;

		private int _003C_003El__initialThreadId;

		string IEnumerator<string>.Current
		{
			[DebuggerHidden]
			get
			{
				return _003C_003E2__current;
			}
		}

		object IEnumerator.Current
		{
			[DebuggerHidden]
			get
			{
				return _003C_003E2__current;
			}
		}

		[DebuggerHidden]
		public _003CEnumerateBaseDirectories_003Ed__1(int _003C_003E1__state)
		{
			this._003C_003E1__state = _003C_003E1__state;
			_003C_003El__initialThreadId = Environment.CurrentManagedThreadId;
		}

		[DebuggerHidden]
		void IDisposable.Dispose()
		{
			_003C_003E1__state = -2;
		}

		private bool MoveNext()
		{
			switch (_003C_003E1__state)
			{
			default:
				return false;
			case 0:
			{
				_003C_003E1__state = -1;
				string processPath = Environment.ProcessPath;
				if (!string.IsNullOrEmpty(processPath))
				{
					string directoryName = Path.GetDirectoryName(processPath);
					if (!string.IsNullOrEmpty(directoryName))
					{
						_003C_003E2__current = directoryName;
						_003C_003E1__state = 1;
						return true;
					}
				}
				goto IL_0056;
			}
			case 1:
				_003C_003E1__state = -1;
				goto IL_0056;
			case 2:
				{
					_003C_003E1__state = -1;
					return false;
				}
				IL_0056:
				_003C_003E2__current = AppContext.BaseDirectory;
				_003C_003E1__state = 2;
				return true;
			}
		}

		bool IEnumerator.MoveNext()
		{
			//ILSpy generated this explicit interface implementation from .override directive in MoveNext
			return this.MoveNext();
		}

		[DebuggerHidden]
		void IEnumerator.Reset()
		{
			throw new NotSupportedException();
		}

		[DebuggerHidden]
		IEnumerator<string> IEnumerable<string>.GetEnumerator()
		{
			if (_003C_003E1__state == -2 && _003C_003El__initialThreadId == Environment.CurrentManagedThreadId)
			{
				_003C_003E1__state = 0;
				return this;
			}
			return new _003CEnumerateBaseDirectories_003Ed__1(0);
		}

		[DebuggerHidden]
		IEnumerator IEnumerable.GetEnumerator()
		{
			return ((IEnumerable<string>)this).GetEnumerator();
		}
	}

	public static string Resolve(string relativePath)
	{
		string text = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "FSToolkit.Next", "scripts", relativePath);
		if (File.Exists(text))
		{
			return text;
		}
		foreach (string item in EnumerateBaseDirectories())
		{
			string text2 = Path.Combine(item, "scripts", relativePath);
			if (File.Exists(text2))
			{
				return text2;
			}
		}
		throw new FileNotFoundException("Script not found. Searched: " + text + "; exe-relative; base-directory-relative.", relativePath);
	}

	[IteratorStateMachine(typeof(_003CEnumerateBaseDirectories_003Ed__1))]
	internal static IEnumerable<string> EnumerateBaseDirectories()
	{
		//yield-return decompiler failed: Unexpected instruction in Iterator.Dispose()
		return new _003CEnumerateBaseDirectories_003Ed__1(-2);
	}
}
