using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

public class PerfArgsTests
{
	[Test]
	public void Parse_NoArguments_KeepsHarnessDefaults()
	{
		PerfArgs parsed = PerfArgs.Parse(new string[0]);

		Assert.That(parsed.HasForce, Is.False);
		Assert.That(parsed.HasRender, Is.False);
		Assert.That(parsed.HasMaxNeighbors, Is.False);
		Assert.That(parsed.HasWarmup, Is.False);
		Assert.That(parsed.HasMeasure, Is.False);
		Assert.That(parsed.WarmupSeconds, Is.EqualTo(30f));
		Assert.That(parsed.MeasureSeconds, Is.EqualTo(30f));
		Assert.That(parsed.Autorun, Is.False);
		Assert.That(parsed.Quit, Is.False);
		Assert.That(parsed.Tag, Is.EqualTo(""));
		Assert.That(parsed.HasOverride, Is.False);
		Assert.That(parsed.Warnings, Is.Empty);
	}

	[Test]
	public void Parse_NullArguments_DoesNotThrow()
	{
		PerfArgs parsed = PerfArgs.Parse(null);

		Assert.That(parsed.HasOverride, Is.False);
		Assert.That(parsed.Warnings, Is.Empty);
	}

	[Test]
	public void Parse_AllKeys_ReadsTheGateCommand()
	{
		PerfArgs parsed = PerfArgs.Parse(new[]
		{
			"-m3d_autorun",
			"-m3d_force", "1",
			"-m3d_render", "0",
			"-m3d_maxn", "48",
			"-m3d_warmup", "15",
			"-m3d_measure", "10",
			"-m3d_quit",
			"-m3d_tag", "test",
		});

		Assert.That(parsed.Autorun, Is.True);
		Assert.That(parsed.HasForce, Is.True);
		Assert.That(parsed.Force, Is.True);
		Assert.That(parsed.HasRender, Is.True);
		Assert.That(parsed.Render, Is.False);
		Assert.That(parsed.HasMaxNeighbors, Is.True);
		Assert.That(parsed.MaxNeighbors, Is.EqualTo(48));
		Assert.That(parsed.HasWarmup, Is.True);
		Assert.That(parsed.WarmupSeconds, Is.EqualTo(15f));
		Assert.That(parsed.HasMeasure, Is.True);
		Assert.That(parsed.MeasureSeconds, Is.EqualTo(10f));
		Assert.That(parsed.Quit, Is.True);
		Assert.That(parsed.Tag, Is.EqualTo("test"));
		Assert.That(parsed.Warnings, Is.Empty);
	}

	[Test]
	public void Parse_UnknownKeys_AreIgnored()
	{
		PerfArgs parsed = PerfArgs.Parse(new[] { "-batchmode", "hello", "-m3d_force", "0" });

		Assert.That(parsed.HasForce, Is.True);
		Assert.That(parsed.Force, Is.False);
		Assert.That(parsed.Warnings, Is.Empty);
	}

	[Test]
	public void Parse_MissingValue_DoesNotThrowAndWarns()
	{
		PerfArgs parsed = PerfArgs.Parse(new[] { "-m3d_force", "-m3d_quit", "-m3d_tag" });

		Assert.That(parsed.HasForce, Is.False);
		Assert.That(parsed.Quit, Is.True);
		Assert.That(parsed.Tag, Is.EqualTo(""));
		Assert.That(parsed.Warnings, Is.EqualTo(new[] { "force=", "tag=" }));
	}

	[Test]
	public void Parse_BadWarmupAndMeasure_FallBackToThirty()
	{
		PerfArgs parsed = PerfArgs.Parse(new[]
		{
			"-m3d_warmup", "0",
			"-m3d_measure", "-4",
			"-m3d_warmup", "nope",
		});

		Assert.That(parsed.HasWarmup, Is.True);
		Assert.That(parsed.WarmupSeconds, Is.EqualTo(30f));
		Assert.That(parsed.HasMeasure, Is.True);
		Assert.That(parsed.MeasureSeconds, Is.EqualTo(30f));
		Assert.That(parsed.Warnings, Is.EqualTo(new[] { "warmup=0", "measure=-4", "warmup=nope" }));
	}

	[Test]
	public void Parse_ForceAndRenderOutsideZeroOne_DoNotOverride()
	{
		PerfArgs parsed = PerfArgs.Parse(new[] { "-m3d_force", "2", "-m3d_render", "-1", "-m3d_force", "1" });

		Assert.That(parsed.HasForce, Is.True);
		Assert.That(parsed.Force, Is.True);
		Assert.That(parsed.HasRender, Is.False);
		Assert.That(parsed.Warnings, Is.EqualTo(new[] { "force=2", "render=-1" }));
	}

	[Test]
	public void Parse_MaxNeighbors_AcceptsZeroAndRejectsNegative()
	{
		PerfArgs zero = PerfArgs.Parse(new[] { "-m3d_maxn", "0" });
		PerfArgs bad = PerfArgs.Parse(new[] { "-m3d_maxn", "-3", "-m3d_maxn", "12.5" });

		Assert.That(zero.HasMaxNeighbors, Is.True);
		Assert.That(zero.MaxNeighbors, Is.EqualTo(0));
		Assert.That(zero.Warnings, Is.Empty);
		Assert.That(bad.HasMaxNeighbors, Is.False);
		Assert.That(bad.Warnings, Is.EqualTo(new[] { "maxn=-3", "maxn=12.5" }));
	}

	[Test]
	public void Parse_FlagsDoNotConsumeTheNextSwitch()
	{
		PerfArgs parsed = PerfArgs.Parse(new[] { "-m3d_autorun", "-m3d_render", "1" });

		Assert.That(parsed.Autorun, Is.True);
		Assert.That(parsed.HasRender, Is.True);
		Assert.That(parsed.Render, Is.True);
	}

	[Test]
	public void Parse_Tag_ReplacesCharactersOutsideTheAllowList()
	{
		PerfArgs parsed = PerfArgs.Parse(new[] { "-m3d_tag", "a b,c/д" });
		PerfArgs clean = PerfArgs.Parse(new[] { "-m3d_tag", "build.1-a_2" });

		Assert.That(parsed.Tag, Is.EqualTo("a_b_c__"));
		Assert.That(parsed.Warnings, Is.EqualTo(new[] { "tag=a b,c/д" }));
		Assert.That(clean.Tag, Is.EqualTo("build.1-a_2"));
		Assert.That(clean.Warnings, Is.Empty);
	}

	[Test]
	public void FormatRun_UsesNaWhenTheWorldDidNotSupplyAValue()
	{
		string args = PerfArgs.FormatRun(null, false, null, 15f, 10.5f, true, true, "test");

		Assert.That(args, Is.EqualTo("force=na,render=0,maxn=na,warmup=15,measure=10.5,autorun=1,quit=1,tag=test"));
	}

	[Test]
	public void Parse_Scene_ReadsASceneName()
	{
		PerfArgs parsed = PerfArgs.Parse(new[] { "-m3d_scene", "Boids_Hash_test200k" });

		Assert.That(parsed.HasScene, Is.True);
		Assert.That(parsed.Scene, Is.EqualTo("Boids_Hash_test200k"));
		Assert.That(parsed.Warnings, Is.Empty);
		Assert.That(parsed.HasOverride, Is.False);
	}

	[Test]
	public void Parse_Scene_RejectsEmptyAndIllegalNames()
	{
		PerfArgs missing = PerfArgs.Parse(new[] { "-m3d_scene" });
		PerfArgs illegal = PerfArgs.Parse(new[] { "-m3d_scene", "Boids Hash" });

		Assert.That(missing.HasScene, Is.False);
		Assert.That(illegal.HasScene, Is.False);
		Assert.That(missing.Warnings, Is.EqualTo(new[] { "scene=" }));
		Assert.That(illegal.Warnings, Is.EqualTo(new[] { "scene=Boids Hash" }));
	}

	[Test]
	public void FormatRun_AppendsSceneWhenItWasSupplied()
	{
		string args = PerfArgs.FormatRun(true, true, 48, 60f, 25f, true, true, "A1", "Boids_Hash_test");

		Assert.That(args, Is.EqualTo(
			"force=1,render=1,maxn=48,warmup=60,measure=25,autorun=1,quit=1,tag=A1,scene=Boids_Hash_test"));
	}

	[Test]
	public void Parse_Walk_Absent_DoesNotOverride()
	{
		PerfArgs parsed = PerfArgs.Parse(new[] { "-m3d_tag", "A1" });

		Assert.That(parsed.HasWalk, Is.False);
		Assert.That(parsed.Walk, Is.EqualTo(0));
		Assert.That(parsed.HasOverride, Is.False);
		Assert.That(parsed.Warnings, Is.Empty);
		Assert.That(
			PerfArgs.FormatRun(null, null, null, 30f, 30f, false, false, ""),
			Is.EqualTo("force=na,render=na,maxn=na,warmup=30,measure=30,autorun=0,quit=0,tag="));
	}

	[Test]
	public void Parse_Walk_AcceptsZeroOneAndTwo()
	{
		PerfArgs zero = PerfArgs.Parse(new[] { "-m3d_walk", "0" });
		PerfArgs one = PerfArgs.Parse(new[] { "-m3d_walk", "1" });
		PerfArgs two = PerfArgs.Parse(new[] { "-m3d_walk", "2" });

		Assert.That(zero.HasWalk, Is.True);
		Assert.That(zero.Walk, Is.EqualTo(0));
		Assert.That(one.Walk, Is.EqualTo(1));
		Assert.That(two.Walk, Is.EqualTo(2));
		Assert.That(one.HasOverride, Is.True);
		Assert.That(one.Warnings, Is.Empty);
	}

	[Test]
	public void Parse_Walk_RejectsOutOfRangeMissingAndText()
	{
		PerfArgs three = PerfArgs.Parse(new[] { "-m3d_walk", "3" });
		PerfArgs negative = PerfArgs.Parse(new[] { "-m3d_walk", "-1" });
		PerfArgs text = PerfArgs.Parse(new[] { "-m3d_walk", "abc" });
		PerfArgs missing = PerfArgs.Parse(new[] { "-m3d_walk" });

		Assert.That(three.HasWalk, Is.False);
		Assert.That(negative.HasWalk, Is.False);
		Assert.That(text.HasWalk, Is.False);
		Assert.That(missing.HasWalk, Is.False);
		Assert.That(three.Warnings, Is.EqualTo(new[] { "walk=3" }));
		Assert.That(negative.Warnings, Is.EqualTo(new[] { "walk=-1" }));
		Assert.That(text.Warnings, Is.EqualTo(new[] { "walk=abc" }));
		Assert.That(missing.Warnings, Is.EqualTo(new[] { "walk=" }));
	}

	[Test]
	public void Parse_Walk_CombinesWithMaxNeighbors()
	{
		PerfArgs parsed = PerfArgs.Parse(new[] { "-m3d_walk", "1", "-m3d_maxn", "48" });

		Assert.That(parsed.HasWalk, Is.True);
		Assert.That(parsed.Walk, Is.EqualTo(1));
		Assert.That(parsed.HasMaxNeighbors, Is.True);
		Assert.That(parsed.MaxNeighbors, Is.EqualTo(48));
		Assert.That(parsed.HasOverride, Is.True);
		Assert.That(parsed.Warnings, Is.Empty);
		Assert.That(
			PerfArgs.FormatRun(true, false, 48, 60f, 25f, true, true, "B1", null, 1),
			Is.EqualTo("force=1,render=0,maxn=48,warmup=60,measure=25,autorun=1,quit=1,tag=B1,walk=1"));
	}

	[Test]
	public void Parse_Cam_AcceptsPositiveSize()
	{
		PerfArgs parsed = PerfArgs.Parse(new[] { "-m3d_cam", "46.5" });

		Assert.That(parsed.HasCam, Is.True);
		Assert.That(parsed.Cam, Is.EqualTo(46.5f).Within(1e-4f));
		Assert.That(parsed.HasOverride, Is.False);
		Assert.That(parsed.Warnings, Is.Empty);
		Assert.That(
			PerfArgs.FormatRun(true, true, 48, 60f, 25f, true, true, "A1", "Boids_Hash_test", 0),
			Does.Not.Contain("cam="));
	}

	[Test]
	public void Parse_Cam_RejectsNonPositive()
	{
		PerfArgs zero = PerfArgs.Parse(new[] { "-m3d_cam", "0" });
		PerfArgs negative = PerfArgs.Parse(new[] { "-m3d_cam", "-2" });
		PerfArgs text = PerfArgs.Parse(new[] { "-m3d_cam", "abc" });
		PerfArgs missing = PerfArgs.Parse(new[] { "-m3d_cam" });

		Assert.That(zero.HasCam, Is.False);
		Assert.That(negative.HasCam, Is.False);
		Assert.That(text.HasCam, Is.False);
		Assert.That(missing.HasCam, Is.False);
		Assert.That(zero.Warnings, Is.EqualTo(new[] { "cam=0" }));
		Assert.That(negative.Warnings, Is.EqualTo(new[] { "cam=-2" }));
		Assert.That(text.Warnings, Is.EqualTo(new[] { "cam=abc" }));
		Assert.That(missing.Warnings, Is.EqualTo(new[] { "cam=" }));
	}

	[Test]
	public void Parse_Cap_AcceptsZeroAndOne()
	{
		PerfArgs on = PerfArgs.Parse(new[] { "-m3d_cap", "1" });
		PerfArgs off = PerfArgs.Parse(new[] { "-m3d_cap", "0" });

		Assert.That(on.HasCap, Is.True);
		Assert.That(on.Cap, Is.True);
		Assert.That(off.HasCap, Is.True);
		Assert.That(off.Cap, Is.False);
		Assert.That(on.HasOverride, Is.False);
		Assert.That(on.Warnings, Is.Empty);
		Assert.That(
			PerfArgs.FormatRun(true, true, 48, 60f, 25f, true, true, "B1"),
			Does.Not.Contain("cap="));
	}

	[Test]
	public void Parse_Cap_RejectsOtherValues()
	{
		PerfArgs two = PerfArgs.Parse(new[] { "-m3d_cap", "2" });
		PerfArgs text = PerfArgs.Parse(new[] { "-m3d_cap", "abc" });
		PerfArgs missing = PerfArgs.Parse(new[] { "-m3d_cap" });

		Assert.That(two.HasCap, Is.False);
		Assert.That(text.HasCap, Is.False);
		Assert.That(missing.HasCap, Is.False);
		Assert.That(two.Warnings, Is.EqualTo(new[] { "cap=2" }));
		Assert.That(text.Warnings, Is.EqualTo(new[] { "cap=abc" }));
		Assert.That(missing.Warnings, Is.EqualTo(new[] { "cap=" }));
	}

	[Test]
	public void Parse_HashRep_AcceptsOneThroughSixteen()
	{
		PerfArgs once = PerfArgs.Parse(new[] { "-m3d_hashrep", "1" });
		PerfArgs sixteen = PerfArgs.Parse(new[] { "-m3d_hashrep", "16" });

		Assert.That(once.HasHashRep, Is.True);
		Assert.That(once.HashRep, Is.EqualTo(1));
		Assert.That(sixteen.HashRep, Is.EqualTo(16));
		Assert.That(once.HasOverride, Is.False);
		Assert.That(once.Warnings, Is.Empty);
		Assert.That(
			PerfArgs.FormatRun(true, false, 48, 60f, 25f, true, true, "B1", null, 1),
			Does.Not.Contain("hashrep="));
	}

	[Test]
	public void Parse_HashRep_RejectsOutOfRange()
	{
		PerfArgs zero = PerfArgs.Parse(new[] { "-m3d_hashrep", "0" });
		PerfArgs big = PerfArgs.Parse(new[] { "-m3d_hashrep", "17" });
		PerfArgs text = PerfArgs.Parse(new[] { "-m3d_hashrep", "abc" });
		PerfArgs missing = PerfArgs.Parse(new[] { "-m3d_hashrep" });

		Assert.That(zero.HasHashRep, Is.False);
		Assert.That(big.HasHashRep, Is.False);
		Assert.That(text.HasHashRep, Is.False);
		Assert.That(missing.HasHashRep, Is.False);
		Assert.That(zero.Warnings, Is.EqualTo(new[] { "hashrep=0" }));
		Assert.That(big.Warnings, Is.EqualTo(new[] { "hashrep=17" }));
		Assert.That(text.Warnings, Is.EqualTo(new[] { "hashrep=abc" }));
		Assert.That(missing.Warnings, Is.EqualTo(new[] { "hashrep=" }));
	}

	[Test]
	public void Parse_ForceRep_AcceptsOneThroughSixteen()
	{
		PerfArgs once = PerfArgs.Parse(new[] { "-m3d_forcerep", "1" });
		PerfArgs sixteen = PerfArgs.Parse(new[] { "-m3d_forcerep", "16" });

		Assert.That(once.HasForceRep, Is.True);
		Assert.That(once.ForceRep, Is.EqualTo(1));
		Assert.That(sixteen.ForceRep, Is.EqualTo(16));
		Assert.That(once.HasOverride, Is.False);
		Assert.That(once.Warnings, Is.Empty);
		Assert.That(
			PerfArgs.FormatRun(true, false, 48, 60f, 25f, true, true, "B1", null, 1),
			Does.Not.Contain("forcerep="));
	}

	[Test]
	public void Parse_ForceRep_RejectsOutOfRange()
	{
		PerfArgs zero = PerfArgs.Parse(new[] { "-m3d_forcerep", "0" });
		PerfArgs big = PerfArgs.Parse(new[] { "-m3d_forcerep", "17" });
		PerfArgs text = PerfArgs.Parse(new[] { "-m3d_forcerep", "abc" });
		PerfArgs missing = PerfArgs.Parse(new[] { "-m3d_forcerep" });

		Assert.That(zero.HasForceRep, Is.False);
		Assert.That(big.HasForceRep, Is.False);
		Assert.That(text.HasForceRep, Is.False);
		Assert.That(missing.HasForceRep, Is.False);
		Assert.That(zero.Warnings, Is.EqualTo(new[] { "forcerep=0" }));
		Assert.That(big.Warnings, Is.EqualTo(new[] { "forcerep=17" }));
		Assert.That(text.Warnings, Is.EqualTo(new[] { "forcerep=abc" }));
		Assert.That(missing.Warnings, Is.EqualTo(new[] { "forcerep=" }));
	}

	[Test]
	public void Parse_FieldStage_AcceptsTheFiveTokens()
	{
		Assert.That(PerfArgs.Parse(new[] { "-m3d_fieldstage", "collect" }).FieldStage, Is.EqualTo(FieldRepeatStage.Collect));
		Assert.That(PerfArgs.Parse(new[] { "-m3d_fieldstage", "conv" }).FieldStage, Is.EqualTo(FieldRepeatStage.Conv));
		Assert.That(PerfArgs.Parse(new[] { "-m3d_fieldstage", "grad" }).FieldStage, Is.EqualTo(FieldRepeatStage.Grad));
		Assert.That(PerfArgs.Parse(new[] { "-m3d_fieldstage", "force" }).FieldStage, Is.EqualTo(FieldRepeatStage.Force));
		Assert.That(PerfArgs.Parse(new[] { "-m3d_fieldstage", "all" }).FieldStage, Is.EqualTo(FieldRepeatStage.All));
		Assert.That(PerfArgs.Parse(new[] { "-m3d_fieldstage", "press" }).FieldStage, Is.EqualTo(FieldRepeatStage.Press));
		Assert.That(PerfArgs.Parse(new[] { "-m3d_fieldstage", "pclear" }).FieldStage, Is.EqualTo(FieldRepeatStage.PClear));
		Assert.That(PerfArgs.Parse(new[] { "-m3d_fieldstage", "pscatter" }).FieldStage, Is.EqualTo(FieldRepeatStage.PScatter));
		Assert.That(PerfArgs.Parse(new[] { "-m3d_fieldstage", "pgrad" }).FieldStage, Is.EqualTo(FieldRepeatStage.PGrad));
		Assert.That(PerfArgs.Parse(new[] { "-m3d_fieldstage", "pforce" }).FieldStage, Is.EqualTo(FieldRepeatStage.PForce));
		PerfArgs off = PerfArgs.Parse(new[] { "-m3d_fieldstage", "off" });
		Assert.That(off.HasFieldStage, Is.True);
		Assert.That(off.FieldStage, Is.EqualTo(FieldRepeatStage.Off));
		Assert.That(off.Warnings, Is.Empty);
	}

	[Test]
	public void Parse_FieldStage_RejectsGarbageAndAMissingValue()
	{
		PerfArgs text = PerfArgs.Parse(new[] { "-m3d_fieldstage", "build" });
		PerfArgs missing = PerfArgs.Parse(new[] { "-m3d_fieldstage" });
		Assert.That(text.HasFieldStage, Is.False);
		Assert.That(missing.HasFieldStage, Is.False);
		Assert.That(text.Warnings, Is.EqualTo(new[] { "fieldstage=build" }));
		Assert.That(missing.Warnings, Is.EqualTo(new[] { "fieldstage=" }));
	}

	[Test]
	public void Parse_FieldRep_AcceptsOneThroughSixtyFour()
	{
		PerfArgs once = PerfArgs.Parse(new[] { "-m3d_fieldrep", "1" });
		PerfArgs sixteen = PerfArgs.Parse(new[] { "-m3d_fieldrep", "16" });
		PerfArgs sixtyFour = PerfArgs.Parse(new[] { "-m3d_fieldrep", "64" });
		Assert.That(once.HasFieldRep, Is.True);
		Assert.That(once.FieldRep, Is.EqualTo(1));
		Assert.That(sixteen.FieldRep, Is.EqualTo(16));
		Assert.That(sixtyFour.HasFieldRep, Is.True);
		Assert.That(sixtyFour.FieldRep, Is.EqualTo(64));
		Assert.That(sixtyFour.Warnings, Is.Empty);
	}

	[Test]
	public void Parse_FieldRep_RejectsGarbageAndAMissingValue()
	{
		PerfArgs zero = PerfArgs.Parse(new[] { "-m3d_fieldrep", "0" });
		PerfArgs big = PerfArgs.Parse(new[] { "-m3d_fieldrep", "65" });
		PerfArgs text = PerfArgs.Parse(new[] { "-m3d_fieldrep", "abc" });
		PerfArgs missing = PerfArgs.Parse(new[] { "-m3d_fieldrep" });
		Assert.That(zero.HasFieldRep, Is.False);
		Assert.That(big.HasFieldRep, Is.False);
		Assert.That(text.HasFieldRep, Is.False);
		Assert.That(missing.HasFieldRep, Is.False);
		Assert.That(zero.Warnings, Is.EqualTo(new[] { "fieldrep=0" }));
		Assert.That(big.Warnings, Is.EqualTo(new[] { "fieldrep=65" }));
		Assert.That(text.Warnings, Is.EqualTo(new[] { "fieldrep=abc" }));
		Assert.That(missing.Warnings, Is.EqualTo(new[] { "fieldrep=" }));
	}

	[Test]
	public void FieldStageLogField_PrintsThePassValueOrNa()
	{
		Assert.That(FPSDisplay.FieldStageLogField(null, null), Is.EqualTo("na"));
		Assert.That(FPSDisplay.FieldRepLogField(null, null), Is.EqualTo("na"));
		FieldNeighborCollectPass pass = new FieldNeighborCollectPass();
		Assert.That(FPSDisplay.FieldStageLogField(pass, null), Is.EqualTo("all"));
		Assert.That(FPSDisplay.FieldRepLogField(pass, null), Is.EqualTo("1"));
		pass.FieldStage = FieldRepeatStage.Grad;
		pass.FieldRepeatCount = 4;
		Assert.That(FPSDisplay.FieldStageLogField(pass, null), Is.EqualTo("grad"));
		pass.FieldStage = FieldRepeatStage.Force;
		Assert.That(FPSDisplay.FieldStageLogField(pass, null), Is.EqualTo("force"));
		Assert.That(FPSDisplay.FieldRepLogField(pass, null), Is.EqualTo("4"));
		FieldNeighborConvolvePass convolve = new FieldNeighborConvolvePass();
		FieldNeighborForcePass force = new FieldNeighborForcePass();
		PerfArgs forceStage = PerfArgs.Parse(new[] { "-m3d_fieldstage", "force", "-m3d_fieldrep", "4" });
		FPSDisplay.ApplyFieldStage(pass, convolve, force, forceStage);
		Assert.That(pass.FieldStage, Is.EqualTo(FieldRepeatStage.Force));
		Assert.That(convolve.FieldStage, Is.EqualTo(FieldRepeatStage.Force));
		Assert.That(force.FieldStage, Is.EqualTo(FieldRepeatStage.Force));
		Assert.That(force.FieldRepeatCount, Is.EqualTo(4));
		Assert.That(force.RepeatCount, Is.EqualTo(1));
		Assert.That(force.ForceScratch, Is.Null);
		FieldDensityPressurePass pressure = new FieldDensityPressurePass();
		PerfArgs pressStage = PerfArgs.Parse(new[] { "-m3d_fieldstage", "press", "-m3d_fieldrep", "4" });
		FPSDisplay.ApplyFieldStage(pass, convolve, force, pressStage, pressure);
		Assert.That(pass.FieldStage, Is.EqualTo(FieldRepeatStage.Press));
		Assert.That(convolve.FieldStage, Is.EqualTo(FieldRepeatStage.Press));
		Assert.That(force.FieldStage, Is.EqualTo(FieldRepeatStage.Press));
		Assert.That(pressure.FieldStage, Is.EqualTo(FieldRepeatStage.Press));
		Assert.That(pressure.FieldRepeatCount, Is.EqualTo(4));
		Assert.That(pressure.RepeatCount, Is.EqualTo(1));
		PerfArgs off = PerfArgs.Parse(new[] { "-m3d_fieldstage", "off" });
		FPSDisplay.ApplyFieldStage(pass, convolve, force, off, pressure);
		Assert.That(pass.FieldStage, Is.EqualTo(FieldRepeatStage.Off));
		Assert.That(convolve.FieldStage, Is.EqualTo(FieldRepeatStage.Off));
		Assert.That(force.FieldStage, Is.EqualTo(FieldRepeatStage.Off));
		Assert.That(pressure.FieldStage, Is.EqualTo(FieldRepeatStage.Off));
		Assert.That(force.FieldRepeatCount, Is.EqualTo(4));
		force.FieldRepeatCount = 1;
		Assert.That(force.ForceScratch, Is.Null);
		Assert.That(pass.RepeatCount, Is.EqualTo(1));
		pass.FieldRepeatCount = 0;
		Assert.That(pass.FieldRepeatCount, Is.EqualTo(1));
		pass.FieldRepeatCount = 64;
		Assert.That(pass.FieldRepeatCount, Is.EqualTo(64));
		pass.FieldRepeatCount = 65;
		Assert.That(pass.FieldRepeatCount, Is.EqualTo(64));
		FieldNeighborConvolvePass convolveClamp = new FieldNeighborConvolvePass();
		convolveClamp.FieldRepeatCount = 64;
		Assert.That(convolveClamp.FieldRepeatCount, Is.EqualTo(64));
		convolveClamp.FieldRepeatCount = 65;
		Assert.That(convolveClamp.FieldRepeatCount, Is.EqualTo(64));
	}

	[Test]
	public void ApplyFieldStage_PressWithoutPressure_WarnsAndDoesNotApply()
	{
		FieldNeighborCollectPass collect = new FieldNeighborCollectPass();
		FieldNeighborConvolvePass convolve = new FieldNeighborConvolvePass();
		FieldNeighborForcePass force = new FieldNeighborForcePass();
		FieldRepeatStage before = collect.FieldStage;
		PerfArgs press = PerfArgs.Parse(new[] { "-m3d_fieldstage", "press", "-m3d_fieldrep", "4" });
		LogAssert.Expect(LogType.Log, "M3D_PERF_WARN fieldstage=press pass=FieldDensityPressurePass");
		LogAssert.Expect(LogType.Log, "M3D_PERF_WARN fieldrep=4");
		FPSDisplay.ApplyFieldStage(collect, convolve, force, press, null);
		Assert.That(collect.FieldStage, Is.EqualTo(before));
		Assert.That(collect.FieldRepeatCount, Is.EqualTo(1));
		Assert.That(force.FieldStage, Is.EqualTo(FieldRepeatStage.All));

		LogAssert.Expect(LogType.Log, "M3D_PERF_WARN fieldstage=press");
		LogAssert.Expect(LogType.Log, "M3D_PERF_WARN fieldrep=4");
		FPSDisplay.ApplyFieldStage(null, null, null, press, null);
	}

	[Test]
	public void ApplyFieldStage_MissingRequiredPass_WarnsForEachStage()
	{
		FieldNeighborCollectPass collect = new FieldNeighborCollectPass();
		FieldNeighborConvolvePass convolve = new FieldNeighborConvolvePass();
		FieldNeighborForcePass force = new FieldNeighborForcePass();
		FieldDensityPressurePass pressure = new FieldDensityPressurePass();

		LogAssert.Expect(LogType.Log, "M3D_PERF_WARN fieldstage=force pass=FieldNeighborForcePass");
		FPSDisplay.ApplyFieldStage(collect, convolve, null, PerfArgs.Parse(new[] { "-m3d_fieldstage", "force" }), pressure);
		Assert.That(collect.FieldStage, Is.EqualTo(FieldRepeatStage.All));

		LogAssert.Expect(LogType.Log, "M3D_PERF_WARN fieldstage=collect pass=FieldNeighborCollectPass");
		FPSDisplay.ApplyFieldStage(null, convolve, force, PerfArgs.Parse(new[] { "-m3d_fieldstage", "collect" }), pressure);

		LogAssert.Expect(LogType.Log, "M3D_PERF_WARN fieldstage=conv pass=FieldNeighborConvolvePass");
		FPSDisplay.ApplyFieldStage(collect, null, force, PerfArgs.Parse(new[] { "-m3d_fieldstage", "conv" }), pressure);

		LogAssert.Expect(LogType.Log, "M3D_PERF_WARN fieldstage=grad pass=FieldNeighborConvolvePass");
		FPSDisplay.ApplyFieldStage(collect, null, force, PerfArgs.Parse(new[] { "-m3d_fieldstage", "grad" }), pressure);

		LogAssert.Expect(LogType.Log, "M3D_PERF_WARN fieldstage=all pass=FieldNeighborCollectPass");
		FPSDisplay.ApplyFieldStage(null, convolve, force, PerfArgs.Parse(new[] { "-m3d_fieldstage", "all" }), pressure);

		pressure.Enabled = false;
		LogAssert.Expect(LogType.Log, "M3D_PERF_WARN fieldstage=press pass=FieldDensityPressurePass");
		FPSDisplay.ApplyFieldStage(collect, convolve, force, PerfArgs.Parse(new[] { "-m3d_fieldstage", "press" }), pressure);

		string[] tokens = { "pclear", "pscatter", "pgrad", "pforce" };
		for (int i = 0; i < tokens.Length; i++)
		{
			LogAssert.Expect(LogType.Log, "M3D_PERF_WARN fieldstage=" + tokens[i] + " pass=FieldDensityPressurePass");
			FPSDisplay.ApplyFieldStage(
				collect, convolve, force, PerfArgs.Parse(new[] { "-m3d_fieldstage", tokens[i] }), pressure);
		}
	}

	[Test]
	public void Parse_Psize_AcceptsAPositiveSizeAndRejectsTheRest()
	{
		PerfArgs size = PerfArgs.Parse(new[] { "-m3d_psize", "0.25" });
		Assert.That(size.HasPsize, Is.True);
		Assert.That(size.Psize, Is.EqualTo(0.25f));
		Assert.That(size.Warnings, Is.Empty);
		Assert.That(PerfArgs.Parse(new[] { "-m3d_scene", "X" }).HasPsize, Is.False);
		Assert.That(PerfArgs.Parse(new[] { "-m3d_psize", "0" }).Warnings, Is.EqualTo(new[] { "psize=0" }));
		Assert.That(PerfArgs.Parse(new[] { "-m3d_psize" }).Warnings, Is.EqualTo(new[] { "psize=" }));
		Assert.That(FPSDisplay.GpuCapsLine("phone", "Vulkan", "RG16F", true, false, true, false, true),
			Is.EqualTo("M3D_GPUCAPS device=phone api=Vulkan format=RG16F sample=1 linear=0 render=1 blend=0 loadstore=1"));
		var binder = new PrimitiveParticleBinder(0.5f, Color.white, new Gradient(), 1f);
		binder.SetSize(0.25f);
		Assert.That(binder.Size, Is.EqualTo(0.25f));
	}

	[Test]
	public void ApplyFieldStage_RequiredPassPresent_DoesNotWarn()
	{
		FieldNeighborCollectPass collect = new FieldNeighborCollectPass();
		FieldNeighborConvolvePass convolve = new FieldNeighborConvolvePass();
		FieldNeighborForcePass force = new FieldNeighborForcePass();
		FieldDensityPressurePass pressure = new FieldDensityPressurePass();

		FPSDisplay.ApplyFieldStage(collect, convolve, force, PerfArgs.Parse(new[] { "-m3d_fieldstage", "press" }), pressure);
		Assert.That(pressure.FieldStage, Is.EqualTo(FieldRepeatStage.Press));
		FPSDisplay.ApplyFieldStage(collect, convolve, force, PerfArgs.Parse(new[] { "-m3d_fieldstage", "force" }), pressure);
		Assert.That(force.FieldStage, Is.EqualTo(FieldRepeatStage.Force));
		FPSDisplay.ApplyFieldStage(collect, convolve, force, PerfArgs.Parse(new[] { "-m3d_fieldstage", "collect" }), pressure);
		Assert.That(collect.FieldStage, Is.EqualTo(FieldRepeatStage.Collect));
		FPSDisplay.ApplyFieldStage(collect, convolve, force, PerfArgs.Parse(new[] { "-m3d_fieldstage", "conv" }), pressure);
		Assert.That(convolve.FieldStage, Is.EqualTo(FieldRepeatStage.Conv));
		FPSDisplay.ApplyFieldStage(collect, convolve, force, PerfArgs.Parse(new[] { "-m3d_fieldstage", "grad" }), pressure);
		Assert.That(convolve.FieldStage, Is.EqualTo(FieldRepeatStage.Grad));
		FPSDisplay.ApplyFieldStage(collect, convolve, force, PerfArgs.Parse(new[] { "-m3d_fieldstage", "all" }), pressure);
		Assert.That(collect.FieldStage, Is.EqualTo(FieldRepeatStage.All));
		FPSDisplay.ApplyFieldStage(collect, convolve, force, PerfArgs.Parse(new[] { "-m3d_fieldstage", "off" }), pressure);
		Assert.That(collect.FieldStage, Is.EqualTo(FieldRepeatStage.Off));
		Assert.That(pressure.FieldStage, Is.EqualTo(FieldRepeatStage.Off));
	}

	[Test]
	public void Parse_MaxNeighbors_AcceptsZeroAndTheSweep()
	{
		PerfArgs zero = PerfArgs.Parse(new[] { "-m3d_maxn", "0" });
		PerfArgs wide = PerfArgs.Parse(new[] { "-m3d_maxn", "96" });
		PerfArgs cap128 = PerfArgs.Parse(new[] { "-m3d_maxn", "128" });
		PerfArgs cap192 = PerfArgs.Parse(new[] { "-m3d_maxn", "192" });

		Assert.That(zero.HasMaxNeighbors, Is.True);
		Assert.That(zero.MaxNeighbors, Is.EqualTo(0));
		Assert.That(wide.MaxNeighbors, Is.EqualTo(96));
		Assert.That(cap128.MaxNeighbors, Is.EqualTo(128));
		Assert.That(cap192.MaxNeighbors, Is.EqualTo(192));
		Assert.That(zero.HasOverride, Is.True);
		Assert.That(zero.Warnings, Is.Empty);
	}

	[Test]
	public void Parse_MaxNeighbors_RejectsGarbage()
	{
		PerfArgs text = PerfArgs.Parse(new[] { "-m3d_maxn", "abc" });
		PerfArgs missing = PerfArgs.Parse(new[] { "-m3d_maxn" });
		PerfArgs negative = PerfArgs.Parse(new[] { "-m3d_maxn", "-1" });

		Assert.That(text.HasMaxNeighbors, Is.False);
		Assert.That(missing.HasMaxNeighbors, Is.False);
		Assert.That(negative.HasMaxNeighbors, Is.False);
		Assert.That(text.Warnings, Is.EqualTo(new[] { "maxn=abc" }));
		Assert.That(missing.Warnings, Is.EqualTo(new[] { "maxn=" }));
		Assert.That(negative.Warnings, Is.EqualTo(new[] { "maxn=-1" }));
	}

	[Test]
	public void ForceRepLogField_PrintsThePassValueOrNa()
	{
		Assert.That(FPSDisplay.ForceRepLogField(null), Is.EqualTo("na"));
		var pass = new BoidNeighborForcePass();
		Assert.That(FPSDisplay.ForceRepLogField(pass), Is.EqualTo("1"));
		pass.ForceRepeatCount = 4;
		Assert.That(FPSDisplay.ForceRepLogField(pass), Is.EqualTo("4"));
		pass.ForceRepeatCount = 0;
		Assert.That(pass.ForceRepeatCount, Is.EqualTo(1));
		pass.ForceRepeatCount = 99;
		Assert.That(pass.ForceRepeatCount, Is.EqualTo(16));
	}

	[Test]
	public void MissingForcePass_OnFieldCollect_DoesNotBlockApply()
	{
		Assert.That(FPSDisplay.IgnoresMissingForcePass(false, true, false), Is.True);
		Assert.That(FPSDisplay.IgnoresMissingForcePass(false, false, true), Is.True);
	}

	[Test]
	public void MissingForcePass_WithoutFieldPass_StillBlocksApply()
	{
		Assert.That(FPSDisplay.IgnoresMissingForcePass(false, false, false), Is.False);
	}

	[Test]
	public void ForcePassPresent_IsNotIgnored()
	{
		Assert.That(FPSDisplay.IgnoresMissingForcePass(true, true, true), Is.False);
		Assert.That(FPSDisplay.IgnoresMissingForcePass(true, false, false), Is.False);
	}

	[Test]
	public void LoggedForceCap_FieldChainWithoutForce_UsesTheRequest()
	{
		string text = FormatLoggedForce(false, true, false, false, 0, true, true, true, 48, false);
		Assert.That(text, Does.StartWith("force=1,render=0,maxn=48,"));
	}

	[Test]
	public void LoggedForceCap_WithoutForceOrField_StaysNa()
	{
		string text = FormatLoggedForce(false, false, false, false, 0, true, true, true, 48, false);
		Assert.That(text, Does.StartWith("force=na,render=0,maxn=na,"));
	}

	[Test]
	public void LoggedForceCap_WithForcePass_UsesThePass()
	{
		string text = FormatLoggedForce(true, true, false, false, 32, true, true, true, 48, true);
		Assert.That(text, Does.StartWith("force=0,render=1,maxn=32,"));
	}

	[Test]
	public void Parse_G4PerfAbsent_KeepsDefaultsAndNoError()
	{
		PerfArgs parsed = PerfArgs.Parse(new string[0]);

		Assert.That(parsed.HasG4Pool, Is.False);
		Assert.That(parsed.HasG4Live, Is.False);
		Assert.That(parsed.G4Pool, Is.EqualTo(PerfArgs.DefaultG4PerfPool));
		Assert.That(parsed.G4Live, Is.EqualTo(PerfArgs.DefaultG4PerfLive));
		Assert.That(parsed.G4PerfError, Is.Null);
	}

	[Test]
	public void Parse_G4PerfPair_ReadsValues()
	{
		PerfArgs parsed = PerfArgs.Parse(new[] { "-m3d_g4_pool", "20000", "-m3d_g4_live", "12000" });

		Assert.That(parsed.HasG4Pool, Is.True);
		Assert.That(parsed.HasG4Live, Is.True);
		Assert.That(parsed.G4Pool, Is.EqualTo(20000));
		Assert.That(parsed.G4Live, Is.EqualTo(12000));
		Assert.That(parsed.G4PerfError, Is.Null);
	}

	[Test]
	public void Parse_G4PerfLiveAbovePool_IsError()
	{
		PerfArgs parsed = PerfArgs.Parse(new[] { "-m3d_g4_pool", "10000", "-m3d_g4_live", "20000" });

		Assert.That(parsed.G4PerfError, Does.Contain("exceeds"));
	}

	[Test]
	public void Parse_G4PerfLiveOnlyAboveDefaultPool_IsError()
	{
		PerfArgs parsed = PerfArgs.Parse(new[] { "-m3d_g4_live", "20000" });

		Assert.That(parsed.G4PerfError, Does.Contain("exceeds"));
	}

	[Test]
	public void Parse_G4PerfPoolAboveMax_IsError()
	{
		PerfArgs parsed = PerfArgs.Parse(new[] { "-m3d_g4_pool", "200001", "-m3d_g4_live", "200001" });

		Assert.That(parsed.G4PerfError, Does.Contain("exceeds max"));
	}

	[Test]
	public void Parse_G4PerfPoolAtMax_IsAccepted()
	{
		PerfArgs parsed = PerfArgs.Parse(new[] { "-m3d_g4_pool", "200000", "-m3d_g4_live", "200000" });

		Assert.That(parsed.G4Pool, Is.EqualTo(200000));
		Assert.That(parsed.G4Live, Is.EqualTo(200000));
		Assert.That(parsed.G4PerfError, Is.Null);
	}

	[Test]
	public void Parse_G4PerfInvalidValues_AreErrors()
	{
		Assert.That(PerfArgs.Parse(new[] { "-m3d_g4_pool", "abc" }).G4PerfError, Is.Not.Null);
		Assert.That(PerfArgs.Parse(new[] { "-m3d_g4_pool", "0" }).G4PerfError, Is.Not.Null);
		Assert.That(PerfArgs.Parse(new[] { "-m3d_g4_live", "-5" }).G4PerfError, Is.Not.Null);
		Assert.That(PerfArgs.Parse(new[] { "-m3d_g4_pool" }).G4PerfError, Is.Not.Null);
		Assert.That(PerfArgs.Parse(new[] { "-m3d_g4_pool", "20000", "-m3d_live", "1" }).G4PerfError, Is.Null);
	}

	private static string FormatLoggedForce(
		bool hasForcePass,
		bool hasFieldCollect,
		bool hasFieldConvolve,
		bool passEnabled,
		int passMaxNeighbors,
		bool hasForceArg,
		bool forceArg,
		bool hasMaxArg,
		int maxArg,
		bool render)
	{
		bool? force;
		int? maxNeighbors;
		FPSDisplay.LoggedForceCap(
			hasForcePass,
			hasFieldCollect,
			hasFieldConvolve,
			passEnabled,
			passMaxNeighbors,
			hasForceArg,
			forceArg,
			hasMaxArg,
			maxArg,
			out force,
			out maxNeighbors);
		return PerfArgs.FormatRun(force, render, maxNeighbors, 60f, 25f, true, true, "B1");
	}
}
