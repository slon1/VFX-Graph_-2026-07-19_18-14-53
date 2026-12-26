using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

/// <summary>
/// Command-line switches for <see cref="FPSDisplay"/>. No Unity API: EditMode tests call <see cref="Parse"/>.
/// Absent switches leave the harness on its serialized defaults. <see cref="Autorun"/> is accepted and ignored.
/// </summary>
public sealed class PerfArgs
{
	public const float DefaultSeconds = 30f;

	private readonly List<string> warnings = new List<string>();

	public bool HasForce { get; private set; }
	public bool Force { get; private set; }
	public bool HasRender { get; private set; }
	public bool Render { get; private set; }
	public bool HasMaxNeighbors { get; private set; }
	public int MaxNeighbors { get; private set; }
	public bool HasWalk { get; private set; }
	public int Walk { get; private set; }
	public bool HasCam { get; private set; }
	public float Cam { get; private set; }
	public bool HasCap { get; private set; }
	public bool Cap { get; private set; }
	public bool HasHashRep { get; private set; }
	public int HashRep { get; private set; } = 1;
	public bool HasForceRep { get; private set; }
	public int ForceRep { get; private set; } = 1;
	public bool HasFieldStage { get; private set; }
	public FieldRepeatStage FieldStage { get; private set; } = FieldRepeatStage.All;
	public bool HasFieldRep { get; private set; }
	public int FieldRep { get; private set; } = 1;
	public bool HasPsize { get; private set; }
	public float Psize { get; private set; }
	public bool HasWarmup { get; private set; }
	public float WarmupSeconds { get; private set; } = DefaultSeconds;
	public bool HasMeasure { get; private set; }
	public float MeasureSeconds { get; private set; } = DefaultSeconds;
	public bool Autorun { get; private set; }
	public bool Quit { get; private set; }
	public string Tag { get; private set; } = "";
	public bool HasScene { get; private set; }
	public string Scene { get; private set; } = "";

	public const int DefaultG4PerfPool = 10000;
	public const int DefaultG4PerfLive = 10000;
	public const int MaxG4PerfPool = 200000;

	public bool HasG4Pool { get; private set; }
	public bool HasG4Live { get; private set; }

	/// <summary>Resolved G4 Perf pool (default-filled). Valid only when <see cref="G4PerfError"/> is null.</summary>
	public int G4Pool { get; private set; } = DefaultG4PerfPool;

	/// <summary>Resolved G4 Perf live target (default-filled). Valid only when <see cref="G4PerfError"/> is null.</summary>
	public int G4Live { get; private set; } = DefaultG4PerfLive;

	/// <summary>Non-null when an explicit -m3d_g4_pool/-m3d_g4_live request is invalid; the run must not start.</summary>
	public string G4PerfError { get; private set; }

	public bool HasOverride => HasForce || HasRender || HasMaxNeighbors || HasWalk;

	public IReadOnlyList<string> Warnings => warnings;

	public static PerfArgs Parse(string[] args)
	{
		var parsed = new PerfArgs();
		if (args == null)
		{
			return parsed;
		}

		for (int i = 0; i < args.Length; i++)
		{
			string token = args[i];
			if (token == "-m3d_autorun")
			{
				parsed.Autorun = true;
				continue;
			}

			if (token == "-m3d_quit")
			{
				parsed.Quit = true;
				continue;
			}

			if (token == "-m3d_force")
			{
				parsed.ReadForce(NextValue(args, ref i));
				continue;
			}

			if (token == "-m3d_render")
			{
				parsed.ReadRender(NextValue(args, ref i));
				continue;
			}

			if (token == "-m3d_maxn")
			{
				parsed.ReadMaxNeighbors(NextValue(args, ref i));
				continue;
			}

			if (token == "-m3d_walk")
			{
				parsed.ReadWalk(NextValue(args, ref i));
				continue;
			}

			if (token == "-m3d_cam")
			{
				parsed.ReadCam(NextValue(args, ref i));
				continue;
			}

			if (token == "-m3d_cap")
			{
				parsed.ReadCap(NextValue(args, ref i));
				continue;
			}

			if (token == "-m3d_hashrep")
			{
				parsed.ReadHashRep(NextValue(args, ref i));
				continue;
			}

			if (token == "-m3d_forcerep")
			{
				parsed.ReadForceRep(NextValue(args, ref i));
				continue;
			}

			if (token == "-m3d_fieldstage")
			{
				parsed.ReadFieldStage(NextValue(args, ref i));
				continue;
			}

			if (token == "-m3d_fieldrep")
			{
				parsed.ReadFieldRep(NextValue(args, ref i));
				continue;
			}

			if (token == "-m3d_psize")
			{
				parsed.ReadPsize(NextValue(args, ref i));
				continue;
			}

			if (token == "-m3d_warmup")
			{
				parsed.ReadSeconds(NextValue(args, ref i), warmup: true);
				continue;
			}

			if (token == "-m3d_measure")
			{
				parsed.ReadSeconds(NextValue(args, ref i), warmup: false);
				continue;
			}

			if (token == "-m3d_tag")
			{
				parsed.ReadTag(NextValue(args, ref i));
				continue;
			}

			if (token == "-m3d_scene")
			{
				parsed.ReadScene(NextValue(args, ref i));
				continue;
			}

			if (token == "-m3d_g4_pool")
			{
				parsed.ReadG4Pool(NextValue(args, ref i));
				continue;
			}

			if (token == "-m3d_g4_live")
			{
				parsed.ReadG4Live(NextValue(args, ref i));
				continue;
			}
		}

		parsed.ResolveG4Perf();
		return parsed;
	}

	private void ReadG4Pool(string value)
	{
		if (value != null
			&& int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int pool)
			&& pool > 0)
		{
			HasG4Pool = true;
			G4Pool = pool;
			return;
		}

		warnings.Add(value == null ? "g4_pool=" : "g4_pool=" + value);
		G4PerfError = "g4_pool invalid value '" + (value ?? "") + "'";
	}

	private void ReadG4Live(string value)
	{
		if (value != null
			&& int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int live)
			&& live > 0)
		{
			HasG4Live = true;
			G4Live = live;
			return;
		}

		warnings.Add(value == null ? "g4_live=" : "g4_live=" + value);
		G4PerfError = "g4_live invalid value '" + (value ?? "") + "'";
	}

	private void ResolveG4Perf()
	{
		int pool = HasG4Pool ? G4Pool : DefaultG4PerfPool;
		int live = HasG4Live ? G4Live : DefaultG4PerfLive;
		G4Pool = pool;
		G4Live = live;
		if (G4PerfError != null)
		{
			return;
		}

		if (pool > MaxG4PerfPool)
		{
			G4PerfError = "g4_pool=" + pool + " exceeds max " + MaxG4PerfPool;
			return;
		}

		if (live > pool)
		{
			G4PerfError = "g4_live=" + live + " exceeds g4_pool=" + pool;
		}
	}

	/// <summary>
	/// One token for <c>M3D_PERF_INFO</c>. Null force, render, or max-neighbors becomes <c>na</c>.
	/// </summary>
	public static string FormatRun(
		bool? force,
		bool? render,
		int? maxNeighbors,
		float warmupSeconds,
		float measureSeconds,
		bool autorun,
		bool quit,
		string tag,
		string scene = null,
		int? walk = null)
	{
		string text = "force=" + Bit(force)
			+ ",render=" + Bit(render)
			+ ",maxn=" + (maxNeighbors.HasValue ? maxNeighbors.Value.ToString(CultureInfo.InvariantCulture) : "na")
			+ ",warmup=" + FormatSeconds(warmupSeconds)
			+ ",measure=" + FormatSeconds(measureSeconds)
			+ ",autorun=" + (autorun ? "1" : "0")
			+ ",quit=" + (quit ? "1" : "0")
			+ ",tag=" + (tag ?? "");
		if (!string.IsNullOrEmpty(scene))
		{
			text += ",scene=" + scene;
		}

		if (walk.HasValue)
		{
			text += ",walk=" + walk.Value.ToString(CultureInfo.InvariantCulture);
		}

		return text;
	}

	private static string Bit(bool? value)
	{
		if (!value.HasValue)
		{
			return "na";
		}

		return value.Value ? "1" : "0";
	}

	public static string FormatSeconds(float seconds)
	{
		return seconds.ToString("0.###", CultureInfo.InvariantCulture);
	}

	private static string NextValue(string[] args, ref int index)
	{
		if (index + 1 >= args.Length)
		{
			return null;
		}

		string next = args[index + 1];
		if (!string.IsNullOrEmpty(next) && next[0] == '-' && !IsNumeric(next))
		{
			return null;
		}

		index++;
		return next;
	}

	private static bool IsNumeric(string token)
	{
		return float.TryParse(token, NumberStyles.Float, CultureInfo.InvariantCulture, out _);
	}

	private void ReadForce(string value)
	{
		if (value == "0" || value == "1")
		{
			HasForce = true;
			Force = value == "1";
			return;
		}

		warnings.Add(value == null ? "force=" : "force=" + value);
	}

	private void ReadRender(string value)
	{
		if (value == "0" || value == "1")
		{
			HasRender = true;
			Render = value == "1";
			return;
		}

		warnings.Add(value == null ? "render=" : "render=" + value);
	}

	private void ReadMaxNeighbors(string value)
	{
		if (value != null
			&& int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int count)
			&& count >= 0)
		{
			HasMaxNeighbors = true;
			MaxNeighbors = count;
			return;
		}

		warnings.Add(value == null ? "maxn=" : "maxn=" + value);
	}

	private void ReadWalk(string value)
	{
		if (value != null
			&& int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int mode)
			&& mode >= 0
			&& mode <= 2)
		{
			HasWalk = true;
			Walk = mode;
			return;
		}

		warnings.Add(value == null ? "walk=" : "walk=" + value);
	}

	private void ReadCam(string value)
	{
		if (value != null
			&& float.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out float size)
			&& size > 0f)
		{
			HasCam = true;
			Cam = size;
			return;
		}

		warnings.Add(value == null ? "cam=" : "cam=" + value);
	}

	private void ReadCap(string value)
	{
		if (value == "0" || value == "1")
		{
			HasCap = true;
			Cap = value == "1";
			return;
		}

		warnings.Add(value == null ? "cap=" : "cap=" + value);
	}

	private void ReadHashRep(string value)
	{
		if (value != null
			&& int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int repeats)
			&& repeats >= 1
			&& repeats <= 16)
		{
			HasHashRep = true;
			HashRep = repeats;
			return;
		}

		warnings.Add(value == null ? "hashrep=" : "hashrep=" + value);
	}

	private void ReadForceRep(string value)
	{
		if (value != null
			&& int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int repeats)
			&& repeats >= 1
			&& repeats <= 16)
		{
			HasForceRep = true;
			ForceRep = repeats;
			return;
		}

		warnings.Add(value == null ? "forcerep=" : "forcerep=" + value);
	}

	private void ReadFieldStage(string value)
	{
		if (value != null && FieldRepeatStages.TryParse(value, out FieldRepeatStage stage))
		{
			HasFieldStage = true;
			FieldStage = stage;
			return;
		}

		warnings.Add(value == null ? "fieldstage=" : "fieldstage=" + value);
	}

	private void ReadPsize(string value)
	{
		if (value != null
			&& float.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out float size)
			&& size > 0f)
		{
			HasPsize = true;
			Psize = size;
			return;
		}

		warnings.Add(value == null ? "psize=" : "psize=" + value);
	}

	private void ReadFieldRep(string value)
	{
		if (value != null
			&& int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int repeats)
			&& repeats >= 1
			&& repeats <= 64)
		{
			HasFieldRep = true;
			FieldRep = repeats;
			return;
		}

		warnings.Add(value == null ? "fieldrep=" : "fieldrep=" + value);
	}

	private void ReadSeconds(string value, bool warmup)
	{
		string key = warmup ? "warmup" : "measure";
		if (value != null
			&& float.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out float seconds)
			&& seconds > 0f)
		{
			SetSeconds(warmup, seconds);
			return;
		}

		warnings.Add(value == null ? key + "=" : key + "=" + value);
		if (value != null)
		{
			SetSeconds(warmup, DefaultSeconds);
		}
	}

	private void SetSeconds(bool warmup, float seconds)
	{
		if (warmup)
		{
			HasWarmup = true;
			WarmupSeconds = seconds;
			return;
		}

		HasMeasure = true;
		MeasureSeconds = seconds;
	}

	private void ReadTag(string value)
	{
		if (value == null)
		{
			warnings.Add("tag=");
			return;
		}

		var sanitized = new StringBuilder(value.Length);
		bool changed = false;
		for (int i = 0; i < value.Length; i++)
		{
			char c = value[i];
			bool allowed = (c >= 'A' && c <= 'Z') || (c >= 'a' && c <= 'z') || (c >= '0' && c <= '9') || c == '.' || c == '_' || c == '-';
			sanitized.Append(allowed ? c : '_');
			changed |= !allowed;
		}

		Tag = sanitized.ToString();
		if (changed)
		{
			warnings.Add("tag=" + value);
		}
	}

	private void ReadScene(string value)
	{
		if (string.IsNullOrEmpty(value))
		{
			warnings.Add("scene=");
			return;
		}

		for (int i = 0; i < value.Length; i++)
		{
			char c = value[i];
			bool allowed = (c >= 'A' && c <= 'Z') || (c >= 'a' && c <= 'z') || (c >= '0' && c <= '9') || c == '_';
			if (!allowed)
			{
				warnings.Add("scene=" + value);
				return;
			}
		}

		HasScene = true;
		Scene = value;
	}
}
