using System.CodeDom.Compiler;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel.__Internals;

namespace FSToolkit.App.ViewModels;

public class FleetTarget : ObservableObject
{
	private string _name = "";

	private FleetStatus _status;

	private string _summary = "";

	private string _lastLine = "";

	private int _durationMs;

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.2.0.0")]
	[ExcludeFromCodeCoverage]
	public string Name
	{
		get
		{
			return _name;
		}
		[MemberNotNull("_name")]
		set
		{
			if (!EqualityComparer<string>.Default.Equals(_name, value))
			{
				OnPropertyChanging("Name");
				_name = value;
				OnPropertyChanged("Name");
			}
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.2.0.0")]
	[ExcludeFromCodeCoverage]
	public FleetStatus Status
	{
		get
		{
			return _status;
		}
		set
		{
			if (!EqualityComparer<FleetStatus>.Default.Equals(_status, value))
			{
				OnPropertyChanging("Status");
				_status = value;
				OnPropertyChanged("Status");
			}
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.2.0.0")]
	[ExcludeFromCodeCoverage]
	public string Summary
	{
		get
		{
			return _summary;
		}
		[MemberNotNull("_summary")]
		set
		{
			if (!EqualityComparer<string>.Default.Equals(_summary, value))
			{
				OnPropertyChanging("Summary");
				_summary = value;
				OnPropertyChanged("Summary");
			}
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.2.0.0")]
	[ExcludeFromCodeCoverage]
	public string LastLine
	{
		get
		{
			return _lastLine;
		}
		[MemberNotNull("_lastLine")]
		set
		{
			if (!EqualityComparer<string>.Default.Equals(_lastLine, value))
			{
				OnPropertyChanging("LastLine");
				_lastLine = value;
				OnPropertyChanged("LastLine");
			}
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.2.0.0")]
	[ExcludeFromCodeCoverage]
	public int DurationMs
	{
		get
		{
			return _durationMs;
		}
		set
		{
			if (!EqualityComparer<int>.Default.Equals(_durationMs, value))
			{
				OnPropertyChanging("DurationMs");
				_durationMs = value;
				OnPropertyChanged("DurationMs");
			}
		}
	}
}
