# Status — M3D Framework (Ink Tide G1a)

**Дата:** 2026-12-23  
**Итерация:** `feature/ink-tide`. G1a закрыт владельцем: течение из штриха, жест и удержание роя ([ADR-070](ADR/ADR-070-G1a-Stroke-Current-And-Gesture.md), отчёт [`last/G1a-report.md`](last/G1a-report.md)). G0.5 принят с замечанием ([`last/G0.5-report.md`](last/G0.5-report.md)). Ниже по файлу остаётся журнал R4 от 2026-12-22. R4 принят владельцем ([ADR-069](ADR/ADR-069-R4-Trail-Settings-And-Switch.md)). P8.2-S, S0 принят: `s0d-sep-ws3-w1p2`. P8.1 закрыт 2026-12-10 ([ADR-064](ADR/ADR-064-P8-1-Result-And-Final-Configuration.md)).  
**Тесты:** EditMode после правок G1a, без явных тестов: 820 / 817 / 3. Красные: `Preset_MatchesTwoTeams`, `Preset_MatchesDyeInjectComposition`, `Preset_MatchesDyeInjectVcComposition`. Прогон до G1a: 806 / 803 / 3.  
**Проект:** Unity `6000.5.9f1` / URP / VFX Graph 17.x  
**Сцена:** G1a `Assets/InkTide/Scenes/InkTide_G1_Play.unity` и `InkTide_G1_Perf.unity`. Журнал R4 ниже ссылается на переключатель шлейфа `Assets/Scenes/Boids_Hash_S20k_Sep_s0d-sep-ws3-w1p2_r4_switch_s05.unity` и `..._r4_switch_s10.unity`. Журнал P8 ссылается на `Boids_Hash_2Teams_Sep_s0d-sep-ws3-w1p2` и S20k `Boids_Hash_S20k_Sep_s0d-sep-ws3-w1p2`. Итог P8.1: `Boids_Hash_P400c_Field_Press_Final`. `Test1` / `Physarum_Fluid` остаются пресетом ADR-033.  
**Онбординг:** [`getting-started.md`](getting-started.md) · [`pass-catalog.md`](pass-catalog.md) · [`architecture.md`](architecture.md) · [`capabilities.md`](capabilities.md)  
**ADR / roadmap:** [`adr-001`](ADR/adr-001-field-resources-m2a.md) · [`ADR-002`](ADR/ADR-002-Generic-P2G-Scatter.md) · [`ADR-003`](ADR/ADR-003-Generic-Field-Slot-Naming.md) · [`ADR-004`](ADR/ADR-004-Gradient-Sample-Pass.md) · [`ADR-005`](ADR/ADR-005-Presence-Density-P2G-Scatter.md) · [`ADR-006`](ADR/ADR-006-Diffuse-Field-Pass.md) · [`ADR-007`](ADR/ADR-007-Scalar-Field-Decay.md) · [`ADR-008`](ADR/ADR-008-Multi-Field-Per-Kernel-Binding.md) · [`ADR-009`](ADR/ADR-009-Gray-Scott-Reaction-Diffusion.md) · [`ADR-011`](ADR/ADR-011-Boids-Alignment-DeltaTime-And-Blur.md) · [`ADR-012`](ADR/ADR-012-Kinematic-Heading-Boids.md) · [`ADR-013`](ADR/ADR-013-Sampler-Verification+Velocity-Field-Self-Advection.md) · [`ADR-014`](ADR/ADR-014-GPU-Numeric-Test-Harness.md) · [`ADR-015`](ADR/ADR-015-World-Owned-Repeat-Loop.md) · [`ADR-016`](ADR/ADR-016-Units-By-Pass-Family.md) · [`ADR-017`](ADR/ADR-017-Divergence-Pass-And-Square-Texel-Contract.md) · [`ADR-018`](ADR/ADR-018-Jacobi-Phi-Pass.md) · [`ADR-019`](ADR/ADR-019-Fluid2D-Solver.md) · [`ADR-020`](ADR/ADR-020-Subtract-Phi-Gradient-Pass.md) · [`ADR-021`](ADR/ADR-021-Solid-Wall-Velocity-Pass.md) · [`ADR-022`](ADR/ADR-022-Fluid2D-Preset.md) · [`ADR-023`](ADR/ADR-023-Advect-Scalar-Pass.md) · [`ADR-024`](ADR/ADR-024-Harris-Order-Experiment.md) · [`ADR-025`](ADR/ADR-025-PostFX-HDR-Bloom-ACES.md) · [`ADR-026`](ADR/ADR-026-F2-Small-Scale-Structure.md) · [`ADR-027`](ADR/ADR-027-Vorticity-Confinement-Pass.md) · [`ADR-028`](ADR/ADR-028-Limited-MacCormack-Dye.md) · [`ADR-029`](ADR/ADR-029-Cross-Resolution-Dye.md) · [`ADR-030`](ADR/ADR-030-Particle-Render-Primitives-Binder.md) · [`ADR-031`](ADR/ADR-031-Primitive-Only-And-Value-Palette.md) · [`ADR-032`](ADR/ADR-032-Physarum-Steer.md) · [`ADR-033`](ADR/ADR-033-Physarum-Trail-Advect.md) · [`ADR-034`](ADR/ADR-034-Spatial-Hash-And-Teams.md) · [`ADR-035`](ADR/ADR-035-Vulkan-Dummy-Lut-Bind.md) · [`ADR-036`](ADR/ADR-036-Swarm-Source.md) · [`ADR-037`](ADR/ADR-037-Team-Profile.md) · [`ADR-038`](ADR/ADR-038-Boid-Neighbor-Force.md) · [`ADR-039`](ADR/ADR-039-Team-Heading-Steer.md) · [`ADR-040`](ADR/ADR-040-Boids-Hash-Preset-And-Play-Gate.md) · [`ADR-041`](ADR/ADR-041-Team-Palette.md) · [`ADR-042`](ADR/ADR-042-Two-Team-Preset.md) · [`ADR-043`](ADR/ADR-043-Team-Palette-Followups.md) · [`ADR-045`](ADR/ADR-045-Direction-Coloring-And-Needle.md) · [`ADR-046`](ADR/ADR-046-Perf-Target-And-P6-Closure.md) · [`ADR-047`](ADR/ADR-047-Sorted-Order-Neighbor-Walk.md) · [`ADR-048`](ADR/ADR-048-Default-Walk-Mode.md) · [`ADR-049`](ADR/ADR-049-Swarm-Point-Forces.md) · [`ADR-050`](ADR/ADR-050-Continuous-Dye-Injection.md) · [`ADR-051`](ADR/ADR-051-Vorticity-On-Dye-Inject.md) · [`ADR-052`](ADR/ADR-052-Accepted-Neighbor-Cap.md) · [`ADR-053`](ADR/ADR-053-Sum-Separation.md) · [`ADR-054`](ADR/ADR-054-Classic-Boids-Tail.md) · [`ADR-055`](ADR/ADR-055-Swarm-Spring-Force.md) · [`ADR-056`](ADR/ADR-056-Default-MaxNeighbors.md) · [`ADR-057`](ADR/ADR-057-Align-From-Velocity.md) · [`ADR-058`](ADR/ADR-058-Field-Neighbor-Force.md) · [`ADR-059`](ADR/ADR-059-P8-1-0-Scene-Baseline-Model-Checks.md) · [`ADR-060`](ADR/ADR-060-P400c-Scene-Builder.md) · [`ADR-061`](ADR/ADR-061-P8-1-A-Field-Infrastructure.md) · [`ADR-062`](ADR/ADR-062-P8-1-B-Field-Force-And-Behavior-Probe.md) · [`ADR-063`](ADR/ADR-063-P8-1-B4-Density-Pressure.md) · [`ADR-064`](ADR/ADR-064-P8-1-Result-And-Final-Configuration.md) · [`ADR-065`](ADR/ADR-065-P8-2-S-Short-Range-Separation.md) · [`ADR-066`](ADR/ADR-066-R1-Particle-Mix-Blending.md) · [`ADR-067`](ADR/ADR-067-R2-Particle-Trails.md) · [`ADR-068`](ADR/ADR-068-R3-Particle-Strokes.md) · [`ADR-069`](ADR/ADR-069-R4-Trail-Settings-And-Switch.md) · [`ADR-070`](ADR/ADR-070-G1a-Stroke-Current-And-Gesture.md) · [`roadmap`](last/roadmap_m2a.md)

---

## G1a — штрих, течение и жест, закрыт (2026-12-23)

Владелец закрыл G1a. Поле `current` (Velocity, RG16F, 256 × 128, 128 × 64 м) хранит направление и силу 0…1. `StrokeInjectFieldPass` впечатывает отрезки штриха и замещает старое значение. Мир принимает отрезки через `EnqueueStroke`, до 64 за кадр. При `useRuntimeCopy` игра меняет рабочую копию эффекта. Сцены `InkTide_G1_Play` и `InkTide_G1_Perf`, меню `Tools/InkTide/Create G1 Scenes`. Зонд: медиана удержания через 3 с 0,859 при 60 кадр/с и 0,868 при 30 кадр/с; контроль 0,027 и 0,021. Повтор Play на S10: медиана первых пяти числовых петель 0,777; жесты 19/20, 20/20, 19/20, 20/20. Кадр A на исходной сборке G1a: 16,72 мс. Параметры ADR-070 §3.3 в ассет не переносились. Код G1a ещё в рабочем дереве, коммита нет. Дальше G1b: Stam на той же арене. Подробности: [ADR-070](ADR/ADR-070-G1a-Stroke-Current-And-Gesture.md) §7, [`last/G1a-report.md`](last/G1a-report.md), план [`Чернильный прилив план майлстоуна и разведка.md`](Чернильный%20прилив%20план%20майлстоуна%20и%20разведка.md).

## R4 — настройки шлейфа и переключатель, принято (2026-12-22)

Владелец принял ADR-069. `ParticleTrailSettings` и `TrailParams` разбирают параметры шлейфа. Живая ссылка `trailSettings` проверяется вместо прежних полей эффекта, ошибки с префиксом `trailSettings: `. `SetTrailOverride` подменяет параметры в `PushTrailFrame` и в часах шлейфа и в ассеты не пишет. `ParticleTrailController` стартует с Soft и по `Toggle()` проходит Soft → Stroke → Soft. В копиях `r4_switch_s05` и `r4_switch_s10` поле `trailEnabled` выключено. Play в редакторе дольше 5 с на каждой сцене без ошибок и предупреждений: Soft дал `T` 512×512, Stroke дал 1024×1024. Затухание с новым `τ` разошлось на 7,91e-5. `PushTrailFrame` за 100 вызовов выделил 0 байт. Сцены: `Assets/Scenes/Boids_Hash_S20k_Sep_s0d-sep-ws3-w1p2_r4_switch_s05.unity` и `..._r4_switch_s10.unity`. Подробности: [`last/R4-report.md`](last/R4-report.md).

## P8.2-S — короткое разделение, S0 принят (2026-12-13)

Владелец выбрал `s0d-sep-ws3-w1p2` по Play. Давление h = 0,16, `W` = 1,2, `G0` = 5, Jitter включён, интервалы 1/1; веса команд `w_sep` = 3, alignment 0,8, cohesion 0,6, `Radii.w` = 4. Замер малой сцены (60 кадр/с, 5 seed): `stack` 0,0024, `nnP05` 0,197, `nnMed` 0,393, `rhoMed` 2,8, `contact` 5,4%, `enemy` 0,19%, `turn × FPS` 1,47. Сцены сравнения (`ws1p8-w1p2`, `ws6-w1p2`, `ws12-w2` и калибровка A2) не удалялись. S1 и S2 не выполнялись. Подробности: [ADR-065](ADR/ADR-065-P8-2-S-Short-Range-Separation.md) §8, отчёт [`P8.2-S-report.md`](last/P8.2-S-report.md), резерв в [`Techdebt.md`](last/Techdebt.md) (раздел P8.2-S).

## P8.1 закрыт (2026-12-10)

Сила от поля (тексель 1 м) плюс давление плотности (тексель 0,25 м, вес 0,8, `G0` 25, интервалы 2/2) вместо обхода соседей с капом. Сцена `Boids_Hash_P400c_Field_Press_Final`, меню `Tools/M3D/Create Boids Hash Final Effects`. На S10 при 400 тыс. и размере частицы 0,25: кадр без рендера 16,98 мс против 19,20 у капа 48, с рендером 27,80 против 29,89. Подробности: [ADR-064](ADR/ADR-064-P8-1-Result-And-Final-Configuration.md), [`P8.1-close.md`](last/P8.1-close.md).

## P8.2 — просмотр Play

`DOC/last/play-P8.2.md` нет. В ADR-064 §7 место под вердикт владельца пустое. Наблюдение, из которого вырос P8.2-S: в Play итоговой конфигурации стаи слипаются в линию или в точку (ADR-065, 2026-12-12).

## P8 начат (2026-11-03)

P8 начат на `feature/p8-field-neighbors`. План [`plan-P8-field-neighbors.md`](plan-P8-field-neighbors.md), [ADR-058](ADR/ADR-058-Field-Neighbor-Force.md) и [ADR-059](ADR/ADR-059-P8-1-0-Scene-Baseline-Model-Checks.md) предложены.

## P9.4.2 — пресет alignment по скорости (2026-10-31)

`Boids_hash_classic_vel`: рецепт classic без точек и флаг `AlignFromVelocity`. Сцена `Boids_HashClassicVel`. EditMode после А0: 488/484/4, после пресета: 493/489/4, красные те же четыре. Метрики и пустые наблюдения: [play-p9-classic.md](last/play-p9-classic.md), раздел P9.4.2. Подробности: [ADR-057](ADR/ADR-057-Align-From-Velocity.md) §7.

## P9.4.1 — alignment по скорости (2026-10-30)

На ветке `experiment/align-from-velocity` флаг `AlignFromVelocity` (по умолчанию выключен) просит хэш писать `inertialVelocity.xz` и считает alignment как `(средняя скорость соседей − своя) / maxSpeed · wAlign`. Нет снимка, ядра, `WalkMode` 1 или включённого `Team Classic Steer` — ошибка, без отката на курс. Пресета нет. EditMode до кода 469/465/4, после 486/482/4, красные те же четыре. Подробности: [ADR-057](ADR/ADR-057-Align-From-Velocity.md) §7.

## P9 закрыт (2026-10-30)

Владелец принял `Boids_Hash`, `Boids_HashClassic` и `Boids_HashClassicPoints` как есть. P9.3 отложена. Четыре красных теста (`Preset_MatchesTwoTeams`, `Chain_ThreeHundredFrames_StaysFiniteInsideBox`, `Preset_MatchesDyeInjectComposition`, `Preset_MatchesDyeInjectVcComposition`) остаются долгом ассетов. Подробности: [ADR-054](ADR/ADR-054-Classic-Boids-Tail.md) §8.

## P9.1 — классический хвост (2026-10-28)

`TeamClassicSteer` на `feature/classic-boids`: `inertialVelocity`, `TeamParams` 64 байта, коридор скорости команды. Пресет, сцена и Play не делались. EditMode до кода: 420 тестов, прошло 410, упало 10. После: 441, прошло 431, упало те же 10 (грязные ассеты и ожидания впереди кода). Подробности: [ADR-054](ADR/ADR-054-Classic-Boids-Tail.md) §8.

## P9.2 — пресеты классического хвоста (2026-10-29)

`Boids_hash_classic` повторяет рецепт `Boids_hash` с `TeamClassicSteer`. `Boids_hash_classic_points` добавляет нормализованный `SwarmPointForce` и три точки. Сцены `Boids_HashClassic` и `Boids_HashClassicPoints`. EditMode до кода: 459 тестов, прошло 455, упало 4. После: 467, прошло 463, упали те же 4. Подробности: [ADR-054](ADR/ADR-054-Classic-Boids-Tail.md) §8. `CurlNoise2DPassTests.Preset_IsSwarmCurlOnXZ` на закоммиченном ассете падает: пассов 4, тест ждёт 3, лишний пасс — `SwarmPointForce` (два прогона на `6c2e2ba`, 2026-10-29). В несохранённом `CurlNoise2D.asset` три пасса (`CurlNoise2D`, `Integrate`, `BoxBounds`) и параметры завитка как в тесте; прогон на этом файле прошёл. Тест не менялся, несохранённый ассет в коммит не входил.

## S1 — пружина точек (2026-10-29)

`SwarmSpringForce` читает тот же список точек, что `SwarmPointForce`. Старое ядро остаётся нормализованным. EditMode до кода: 444 теста, прошло 434, упало 10. После: 459, прошло 455, упало 4 теста пресетов. Подробности: [ADR-055](ADR/ADR-055-Swarm-Spring-Force.md) §6.

## Замеры S10 недействительны (2026-10-14)

Телефон Samsung SM-G973F был в режиме энергосбережения. Arm Streamline 2026.5 (Streamline 9.9) показал GPU около 370 МГц в этом режиме и около 680 МГц после выключения. Все прогоны в `DOC/MEASURE/` до E1a и все миллисекунды и FPS по S10 в этом файле сняты в том режиме. Сырые логи не удалять. Для сравнений кода и для решений по стаям их не использовать. Новая база — [`MEASURE/6ac1cad-f3017014/`](MEASURE/6ac1cad-f3017014/), протокол в [`MEASURE/README.md`](MEASURE/README.md).

Таблицы ниже оставлены как история. Errata 6 и 7: [ADR-040](ADR/ADR-040-Boids-Hash-Preset-And-Play-Gate.md).

---

## 5.24 — ADR-025 HDR + Bloom + ACES (готово)

Generic desktop post-FX, не fluid-specific. `Tools/M3D/Setup Post-Processing`: `M3D Volume` + `M3DVolumeProfile` (Bloom `0.8/0.4/0.65`, ACES) в `Test1`; камера `renderPostProcessing=1`; `m_VolumeProfile` снят с PC/Mobile RP asset. Runtime: `M3DVolumeMobileGate`. Сквозная проверка `hdrIntensity` на Fluid2D dye. Мобильный рантайм не гонялся.

## F2.0 — baseline production (готово)

EditMode: R16-цепочка 128²/32, `A=h=0.25`, 8 периодов: afterChain interior 0.168 → 0.078; odd-even dye `E=1`; Nyquist `E(u.x)` 0.100 → 0.0089; wall-clock `0.21 ms/кадр` CPU/driver. `Rebuild()` на `Fluid2D.asset` зелёный.

**Visual (2026-09-06):** только Fluid2D, мазок ×3, 30 с. Inf/шахматки нет. Create 0.08 к 30 с почти гаснет; читаемый freeze — больший диск, ушёл в ассет (**0.16**). F2.1: то же число на обоих SO.

## F2.1 — vorticity confinement (готово)

Пасс + `Fluid2D_Vorticity.asset`. EditMode: ε=0 identity, D кадр 1 0.98× / кадр 8 8.16× (гейт 10×), KE 3.54×, Nyquist не растёт, 0.272 ms.

**Visual (2026-09-16):** A=Fluid2D vs B=Vorticity, `radiusUV=0.16`, ε=1, 30 с ×3. Inf/шахматки нет. Интерьер dye B не тоньше (клубы как A). Velocity B — постоянные потоки/торнадо **у рамки**, не успех look. Production не меняли.

## F2.1b — маска силы (готово)

`BorderMargin=2` на живом ассете. Visual: торнадо рамки нет (clamp-curl); dye — клубы как F2.1; look не взят. [`play-F2.1b-touch.md`](last/play-F2.1b-touch.md). `m` не ширить. F2.2 не стопорить.

## F2.2 — limited MacCormack dye (готово)

Пасс-цепочка + `Fluid2D_MacCormackDye.asset`. Scratch `dyeMacScratch`, не Role C. Limiter: clamp к `{φ0,φ_f,φ_b}` в `p` + `φ*≥0` (5-точка φ0 отклонена). Off-grid `(1.7,0)` 8 шагов: dCOM 13.26 vs bilinear 13.59; пик 0.756 > 0.744. UAV-Load `u=0` bitwise.

**Visual (2026-09-18):** B=Vorticity vs C=MacCormackDye, `radiusUV=0.16`, ε=1, m=2, 30 с ×3. Inf/шахматки/новых колец нет. Dye C — клубы как B; нить не тоньше. Look не взят. [`play-F2.2-touch.md`](last/play-F2.2-touch.md). Vorticity / Fluid2D / Harris не трогали. Production нет.

## F2.3 — production decision (готово)

`ScriptedTouchStroke` + Harris `radiusUV` 0.16. Visual 2026-09-20: скрипт вертикаль, `_4` wait **10 с**. A/B/C/D — макро-клубы; хребет F1.8b нет. VC: жилки внутри C, не филамент. MacCormack силуэт не сменил. Inf/колец нет. `Fluid2D.asset` **оставлен**. [`play-F2.3-touch.md`](last/play-F2.3-touch.md).

## F3.0 — cross-resolution dye (готово)

`Fluid2D_HighResDye.asset`: Stam как Fluid2D, `dye` 512² / `velocity` 128², Size 32, без VC/MacCormack. Opt-in `AllowResolutionMismatch` только на `AdvectScalarPass.velocity`. Оракул UV-гаусс, carrier `(1.7,0)`, 8 шагов: peak256 **0.979** > peak64 **0.744**; dCOM ≈13.59 на 64/128/256. `elapsedMs/N=0.184`. `Rebuild()` зелёный.

**Visual (2026-09-20):** A=Fluid2D vs B=HighResDye, тот же `ScriptedTouchStroke` F2.3, `radiusUV=0.16`. B безусловно острее; макро-гриб тот же; ножка жеста на 512² читается нитью. Inf/шахматки нет. `Fluid2D.asset` **оставлен**. [`play-F3.0-touch.md`](last/play-F3.0-touch.md).

## F3.1 — впрыск dye вдоль жеста (готово, 2026-10-21)

`Fluid2D_DyeInject.asset`: Stam как HighResDye, сид `RadiusUV=0.04`, пасс `TouchInjectScalar` после сида. G1–G9 и живая цепочка зелёные. Пик на оси в прогоне без сида 0.78–0.92 при оценке 0.71. `elapsedMs/N=0.373` (cpu/driver, не порог). Visual принят владельцем 2026-10-21. [`ADR-050`](ADR/ADR-050-Continuous-Dye-Injection.md), [`play-F3.1-touch.md`](last/play-F3.1-touch.md).

## F5.3 — серия капа на S10 (2026-10-27)

Сборка `521a98b`, `dirty=0`. S200 и S100×4, сила без рендера, `walk` 1, `forcerep` 4 и 8. Цена одного обхода на S200: кап 48 по шести прогонам — 6,99 мс GPU, кап 128 — 18,92 мс (в 2,71 раза, крайние отношения 2,52–3,28, оценка 2,7 лежит внутри диапазона), кап 192 — 28,96 мс. На плотной стае `capfrac` около 0,998 даже при капе 192. Циклы опорных захватов: обход капа 48 — 23,60 на частицу, капа 192 — 99,90. Кадр без рендера при `forcerep` 1: 41,35 и 126,79. У капа 48 на vsync циклы поделены на `frameAvg` 16,72 мс, не на `gpuAvg` 14,76 мс. Пара `forcerep` 1 и 4 этого капа по `activeMHz` не сравнивается (расхождение 27% при допуске 5%), поэтому его `d` и `zeroCost_cyc` в вывод не входят. На капе 192 `d` 4,57%, `zeroCost_cyc` 13,68, обнуление скрэтча счётчиками учитывается. M2 по циклам режима «сила без рендера» не закрыта: кап 48 ниже полосы 45–58 на 3,7, кап 192 выше на 68,79. `walk` 2 не понадобился. Значение капа не выбрано. Отчёт: [`F5-report.md`](MEASURE/521a98b-a9d40c4d/F5-report.md).

EditMode на чистом worktree головы `d52d092` (от `79cdb9f` этот коммит отличается только логами замеров): 420 тестов, прошло 413, упало 7 — `BoidsHashTwoTeamsPresetTests.Preset_MatchesTwoTeams`, `SwarmPointForceTests.AddsToExistingVelocity`, `Profile_PlateauFalloffAndUnbounded`, `Sum_AddsPoints_AndDropsTheSeventeenth`, `VerticalPosition_DoesNotChangeVelocityY`, `Weight_ScalesSpring_AndFlipsSign`, `Wrap_UsesShortestVector_WrapOffUsesStraightDifference`. Часть ожиданий в `BoidsHashTwoTeamsPresetTests` и `SwarmPointForceTests` идёт впереди кода по решению владельца (коммит `521a98b`). Тесты, шейдер и ассеты не менялись.

Значение по умолчанию 128 для новых пресетов, старые на 48, [ADR-056](ADR/ADR-056-Default-MaxNeighbors.md) предварительный.

## F5.2 — Play капа (2026-10-23)

Владелец: кап 128 не принят, кап 192 принят. Кап 48 визуально худший. Опорные ячейки F5.3 — 48 и 192.

## F5.1b — SeparationSum вынесен (2026-10-23)

SeparationSum снят с `feature/reynolds-boids` и лежит в `experiment/sum-separation`. ADR-053 отложен.

## F5.1 — повтор пасса силы (готово, 2026-10-23)

`-m3d_forcerep` 1..16 повторяет выбранный кернел силы в скрэтч внутри `OnDispatched`. `RepeatCount` остаётся 1, иначе мир прибавил бы силу к `velocity`. `CapHits` читается после повторов. Кернелы обхода не менялись. Серия и Play не запускались.

## F3.4 — VC поверх DyeInject (готово, 2026-10-21)

`Fluid2D_DyeInjectVC.asset`: цепочка DyeInject плюс `VorticityConfinement` перед Divergence, на пресете `EpsilonVc = 25`. Гейты гонялись при `ε=1`: P1, P2, L1–L3 зелёные, `max|uV1−uV0|=2.218` на кадре 179, к 3 с кольцо рамки 0.636 против 0.455, `elapsedMs/N=0.563` (cpu/driver, не порог). Visual принят: завитки вдоль нити, нить распадается на клубы, торнадо у рамки нет, жизнь вихря зависит от `DissipationRate`. [`ADR-051`](ADR/ADR-051-Vorticity-On-Dye-Inject.md), [`play-F3.4-touch.md`](last/play-F3.4-touch.md).

## ADR-040 — гистограмма хэша (EditMode)

`Hash Counts To Field` пишет число частиц в ячейке в скалярное поле. Пресет `Assets/Effects/Boids_hash.asset` и сцена `Assets/Scenes/Boids_Hash.unity` создаёт меню `Tools/M3D/Create Boids Hash Effect` (3000 частиц, `maxNeighbors` 48). 5c закрыт: порог 1% снят замером (86–99.8% на трёх конфигурациях), на диске первая. Журнал: [`play-5c-boids-hash.md`](last/play-5c-boids-hash.md).

## ADR-039 — курс из команды (EditMode)

`Team Heading Steer` берёт `cruise` и `turn` из слота команды. Пресет — `Boids_hash`.

## ADR-038 — сила соседей (EditMode)

`Boid Neighbor Force` читает снимок хэша и прибавляет силу к `velocity`. Курс из команды — ADR-039. Пресет — `Boids_hash`.

## ADR-037 — команды (EditMode)

На `EffectAsset` список `teams`, не больше 8. Мир держит буфер из восьми `TeamParams` и перезаливает его каждый кадр. Цвет команды читает билборд (ADR-041). Буфер читают сила соседей (ADR-038) и курс из команды (ADR-039).

## ADR-036 — SwarmSource (EditMode)

`DataSourceKind.Swarm` спавнит диски на XZ: `restPosition`, единичный `heading`, `teamId`. `velocity` источник не пишет. Сила и курс собраны в пресете `Boids_hash`.

## ADR-034 P1 — spatial hash (EditMode)

`BuildSpatialHashPass` строит сетку XZ и снимок `position` / `heading` / `teamId`. Ресурс `SpatialHashSet` принадлежит пассу и доступен через `SimContext.SpatialHash`. Пробник: меню `Tools/M3D/Create Spatial Hash Probe`, сцены `HashProbe_30k` и `HashProbe_100k`. Снимок читают `Hash Counts To Field` и сила соседей. Курс читает живые `heading` и `velocity`.

**Замер Samsung S10 (2026-10-03), Vulkan, квады включены.** Потолок экрана 60 FPS, выше цифры не поднимались. Пара — FPS с хэшем / без хэша.

| Сцена | Частиц | hash / без |
| --- | --- | --- |
| `HashProbe_30k` | 31³ = 29 791 | 60 / 60 |
| `HashProbe_100k` | 46³ = 97 336 | 60 / 60 |
| `HashProbe_500k` | 79³ = 493 039 | 43 / 49 |
| `HashProbe_1000k` | 100³ = 1 000 000 | 21 / 25 |

30k и 100k упёрлись в 60, стоимость хэша на них не видна. На 500k хэш стоит около 6 FPS, на 1M около 4 FPS. Гипотеза «20–30k и не ниже 50 FPS» проходит с запасом: 100k ещё на потолке. Режимы с выключенным рендером не снимались.

**Errata (2026-10-07) к абзацу выше.** Фраза «гипотеза проходит с запасом: 100k ещё на потолке» относилась к проходу хэша без силы, steer и пресета. Для полной цепочки `Boids_hash` (хэш, сила, steer, рендер) это неверно для 100k: на 1520×720 кадр 20,04 мс (nn48) и 16,72 мс только при nn32; на 2280×1080 28,72 мс (nn32) и 33,80 мс (nn48); на 3040×1440 31,59 мс (nn32). Для 30k при nn48 запас подтверждён на всех трёх разрешениях (16,72–16,80 мс). Старый текст оставлен выше. Полная таблица и errata к выводам про nn48/nn64, `gpuMs` и цену рендера: ADR-040, «Замеры S10 пресета `Boids_hash`».

## ADR-040 — замеры S10 полной цепочки `Boids_hash` (2026-10-06)

Samsung SM-G973F, Mali-G76, Vulkan, ландшафт, `Render Scale` 0,8, отладочное поле выкл, `thermal` 0 (два прогона 30k стартовали при 1). Кадр, мс, среднее за 30 с после прогрева (`frameAvg`); потолок 16,7. Исходные строки: `DOC/MEASURE/`.

| Частиц | nn | Рендер | 1520×720 | 2280×1080 | 3040×1440 |
| --- | --- | --- | --- | --- | --- |
| 3000 | 48 | вкл | 16,72 | 16,75 | 16,74 |
| 30 000 | 48 | вкл | 16,72 | 16,80 | 16,74 |
| 100 000 | 32 | вкл | 16,72 | 28,72 | 31,59 |
| 100 000 | 48 | вкл | 20,04 | 33,80 | |
| 100 000 | 64 | вкл | 24,85 | | |
| 100 000 | 48 | без рендера | 17,52 | 18,37 | |

**Итог.** 30k при nn48 держат 60 fps на всех разрешениях, включая 3040×1440; пятиминутный прогон 100k на 1520×720 троттлинга не показал (`thermalMax` 0, кадр 19,7 → 20,6 мс). `maxNeighbors` — рабочий рычаг: на 100k доля пропущенных vsync растёт с соседями (1520×720: 0% → 19,9% → 48,3% при nn32 / 48 / 64). Выключение рендера на 2280×1080 заметно снижает долю пропущенных vsync; причина не выяснена (P7). **Исправление (2026-10-07, ADR-040 errata 4):** прежние формулировки этого абзаца «+16 соседей добавляют 3–5 мс» и «рендер 100k стоит около 15 мс против 2,5 мс» неверны: средний кадр выше 16,7 мс при frame pacing — доля кадров по 33,3 мс, а не время GPU. Размер эффекта в мс не определён.

Числа этого абзаца недействительны (энергосбережение).

| 100 000 частиц, `maxNeighbors` 48, сборка `6ac1cad`, `dirtyhash=f3017014` | 1520×720 | 2280×1080 | 3040×1440 |
| --- | --- | --- | --- |
| сила и рендер, мс | 19,77 | 20,34 | 21,90 |
| только сила, мс | 17,80 | 18,58 | 20,46 |
| только рендер, мс | 16,72 | 16,79 | 16,77 |
| частота GPU по Streamline, МГц | 690,0 | 676,5 | 624,9 |

Источник: `DOC/MEASURE/6ac1cad-f3017014/` и `DOC/MEASURE/README.md`.

**Исправление прежних выводов (не стирать).** Утверждения «48 и 64 не различаются» (обсуждение 2026-10-05), «`gpuMs` как мера цены на S10» и «пиксельная часть рендера мала» опровергнуты замером. Трактовка и причины ошибок: ADR-040, errata 1–3.

**Инструмент замера.** `Assets/Scripts/FPSDisplay.cs` — экранное окно для билдов на устройстве. Пока нет аргументов командной строки, окно 30 с прогрева и 30 с замера. Аргументы `-m3d_force`, `-m3d_render`, `-m3d_maxn`, `-m3d_warmup`, `-m3d_measure`, `-m3d_autorun`, `-m3d_quit`, `-m3d_tag` читает `PerfArgs`. Серия E1b задаёт прогрев 60 с и замер 25 с. Пока компонент включён, `Screen.sleepTimeout` равен `NeverSleep`, при выключении возвращается прежнее значение. В лог пишутся среднее, p95, максимум и доля длинных кадров, `cpuMain` / `cpuRender` / `gpu` из `FrameTimingManager`, статус троттлинга Android, бакеты по 10 с. Кнопки `MaxN 32/48/64`, сила, рендер, отладочное поле, перезапуск окна и сцены; смена конфигурации сбрасывает окно. Строки `M3D_PERF` идут в `adb logcat -s Unity` и в `m3d_perf.csv` (`persistentDataPath`). `M3D_PERF_INFO` один раз после применения аргументов дописывает `applied`, `dirtyhash`, `scene`, `camera`, `build`, `dirty`, `powersave`, `battery`, `charging`, `tag`, `args`, `devbuild` (`Debug.isDebugBuild`). `CountCapHits` не включает. Правки значений в редакторе возвращаются при выходе. `gpu` на S10 равен кадру, пока тот упирается в vsync (ADR-040, errata 2). `thermal` по-прежнему только статус ОС. База следующих тестов: `Assets/Scenes/Boids_Hash_test.unity`, камера 46, и `Assets/Effects/Boids_hash100k.asset` (100 000, 48 соседей). Частицы за кадром допустимы: при большем размере камеры частица меньше текселя.

## ADR-041 — палитра по командам (EditMode + Play)

Принято 2026-10-08. `PrimitiveParticleBinder` при непустом списке команд и атрибуте `teamId` печёт LUT `256 × teamCount` из `TeamProfile.Color`. `Boids_hash` задаёт команде циан → синий, как у команды 0 `Boids_hash_2teams`. EditMode 295/295 дважды. Снимки на 15 с: [`play-6a-before.png`](last/play-6a-before.png), [`play-6a-after.png`](last/play-6a-after.png), вид огня совпал. Замер S10 (30 000, nn48, 3040×1440 и 2280×1080; база 16,74 и 16,80 мс) остаётся за владельцем.

## ADR-042 — две стаи (EditMode + Play)

Принято 2026-10-08. Меню `Tools/M3D/Create Boids Hash 2 Teams Effect` создаёт `Boids_hash_2teams` и сцену `Boids_Hash_2Teams`: RedBlue (циан → синий) и YellowGreen (жёлтый → оранжево-красный) по 1500, диски на ±22, курсы навстречу, множитель чужих 4. `Boids_hash` не менялся. EditMode 298/298. На 15 с две стаи соприкасаются в центре и остаются двух цветов. Повтор ×8 не запускался. Журнал: [`play-6b-two-teams.md`](last/play-6b-two-teams.md).

## ADR-035 — пустая привязка LUT

Без атрибута `value` биндер привязывает буфер из одного float и текстуру 1×1. Иначе Vulkan пропускает кадр квадов. Путь с `value` не менялся.

## ADR-033 — перенос следа Physarum (EditMode)

`AdvectScalarPass.wrapUv`, дефолт false: clamp и `saturate`, как раньше. `true` — `sampler_linear_repeat` без `saturate` и без `frac`. Флаг уходит и в ветке `reverse`. Fluid2D флаг не включает.

Пресет `Assets/Effects/Physarum_Fluid.asset` (меню `Tools/M3D/Create Physarum Fluid Effect`): touch → decay скорости 0.4 → осаждение `trail` → AdvectScalar wrap → decay/diffuse следа → PhysarumSteer. `Physarum.asset` без `velocity` и без адвекции. EditMode: старый гаусс `dCOM_x ≈ 8`, шаг через правый край, `Rebuild` без `VisualEffect`.

**Play пальцем не закрыт.** `decayRate` 0.4 и `colorScale` квадов не крутили. Вихря нет: проекции в пресете нет.

## ADR-032 — Physarum steer + пресет (EditMode)

`PhysarumSteerPass` / `PhysarumPasses.compute`: три сенсора по `trail`, поворот на фиксированный угол за вызов, без `dt`. Пресет `Assets/Effects/Physarum.asset` (меню `Tools/M3D/Create Physarum Effect`): куб 32³, поле 128², decay 0.8, diffuse ×2, Wrap `(16,0,16)`, `HeadingToValue`. EditMode: контракт, пять GPU-шагов курса, пресет, `Rebuild` без `VisualEffect` (32768 частиц).

**Play-сеть не закрыта.** Стартовые числа не крутили. Квадратный след и столбик по Y — известный старт, не дефект пасса.

## ADR-031 — Primitive-only + LUT по `value` (EditMode)

`SetupBinders` всегда ставит `PrimitiveParticleBinder`. `Build()` больше не требует `VisualEffect` (если компонент есть — `SpawnCount=0`+`Reinit()`). `VfxParticleBinder` остаётся в репозитории и не создаётся. Меню Enable/Disable пишут `ParticleRenderMode` в ассет; мир это поле не читает.

Палитра: `SpeedToValue` / `HeadingToValue` в `DynamicsPasses` (без dt). `TeamToValue` — класс без ядра, `Initialize` падает. На `Boids_mk1` в конец добавлен только `HeadingToValue` (после BoxBounds) и явный fire-градиент; `particleRenderMode` на диске по-прежнему `Vfx` (игнорируется). `_Values` при отсутствии атрибута `value` не биндится (`_UseLut=0`).

**Visual не закрыт:** Play `Boids_mk1` — цвета по курсу (fire-LUT), без второго VFX-облака.

**Мерцание квада (2026-09-25, коммит до палитры, без `HeadingToValue`):** при `particleSize` 0.05 ленты Primitive реже и мигают относительно VFX Point на тех же пассах. Число инстансов совпало с числом точек. `particleSize` 0.2 почти убрал мигание: квад в мировых единицах, на экране он меньше пикселя, и растеризатор его выбрасывает. VFX Point держит минимум пиксель. Это не солвер и не потерянные инстансы. Размер читается при сборке мира.

## ADR-030 — замер Primitive vs VFX (opt-in снят ADR-031)

Замер 2026-09-21, когда `ParticleRenderMode` ещё выбирал биндер. С ADR-031 поле в инспекторе на кадр не влияет.

Desktop fullscreen Windows Editor: Vfx = Primitive ≈ **20 FPS**. Editor switch Windows→Android: ~20→100 — backend. Samsung S10 Vulkan: VFX **20–30 FPS**, Primitive **40–50 FPS**. До 60 не дошли (fill-rate).

## F2 — F2.0–F2.3 закрыты; production без смены

[ADR-026](ADR/ADR-026-F2-Small-Scale-Structure.md): look (тонкая нить) не взят. Stam Project→Advect остаётся. Эксперименты Harris / Vorticity / MacCormackDye не production. Вне фазы: viscosity, MAC, velocity-MacCormack, F0.7. F0.5 закрыт в F3.0.

---

## Цель

```
EffectAsset (Fields + Passes)
    → ParticleSet + FieldSet (+ FieldAccumBuffer)
    → SimPass pipeline (World-owned ping-pong swap)
    → Render binders (Primitive quads / FieldQuad)
```

Доменные симуляции = композиции Pass, не подсистемы.  
Simulation Resources (`ParticleSet`, `FieldSet`) ≠ services (Input, GPU, binders).  
Частицы рисует только `PrimitiveParticleBinder`. `VfxParticleBinder` в репозитории есть, `SetupBinders` его не создаёт. `ParticleRenderMode` пишется в ассет и не читается.

---

## Milestone 2a — foundation (готово)

FieldSet / FieldAccess / ClearField / TouchInject / Decay / SampleVelocity. Policy C.

---

## Milestone 2b.1 / 2b.1.1 — P2G velocity + generic slots (готово)

`FieldAccumBuffer`, Scatter/Normalize **velocity** (average), `FieldRead`/`FieldWrite`. Демо AgentFieldEcho.

---

## Milestone 2b.2 — Gradient sample (готово)

`SampleGradientFieldPass` + `GradientPasses.compute`. Force: `∇ * Strength * dt`. ADR-004.

---

## Milestone 2b.2.1 — Density P2G (готово)

`ScatterDensityToFieldPass` / `NormalizeDensityAccumPass` + `DensityPasses.compute`.  
Sum decode (∝ count), Scalar/`density`. ADR-005.  
Тест: `ScatterDensityFieldPassTests`.

---

## Milestone 2b.3 — Diffuse Field (готово)

`DiffuseFieldPass` + `DiffusePasses.compute`. Explicit 5-point Laplacian, WritePingPong, Scalar.  
CFL: `rate·dt ≲ 0.2–0.25`. ADR-006. Тест: `DiffuseFieldPassTests`.

### Рекомендация: дальнодействие Diffuse-cohesion

Дальнодействие cohesion через Diffuse — компромисс между **rate**, **числом `DiffuseFieldPass` за кадр** и **разрешением поля**.

«Несколько мягких Diffuse лучше одного большого rate» значит именно **несколько пассов подряд в одном EffectAsset / одном кадре**, а не «подождать больше кадров симуляции». Чем крупнее тексель, тем быстрее (в числе текселей) фронт добегает до соседа.

MCP mid-smoke (res=64, rate=0.15, dt=1, пики на texel 10 и 50): mid `grad` до Diffuse ≈0; после N≈40–80 шагов `grad.x` к большему пику, но \|g\| растёт медленно. Если в итоговой cohesion-демке притяжение между далёкими кластерами вялое — это не баг, а следствие этой сходимости. Лечится: несколько последовательных `DiffuseFieldPass` в кадре, более грубое поле, или выше rate в пределах CFL (≲0.25).

---

## Milestone 2b.3.1 — Scalar Decay (готово)

`DecayFieldScalarPass` + `DecayPasses.compute` (Load). `SimShaderIds.DecayFactor` общий с velocity Decay.  
Default rate 1.5. ADR-007. Тест: `DecayFieldScalarPassTests`.

**Replace:** ClearField(density) каждый кадр → ClearAccum → Scatter → Normalize → …  
**Accumulate-onto-decaying:** ClearAccum → Scatter → Normalize → **DecayFieldScalar** → [Diffuse…] → SampleGradient (без ClearField).

---

## Milestone 2c — Multi-field-per-kernel (готово)

`FieldSlotRole` A/B, `FieldRequestSets.Pair`, слоты `FieldReadA/B`/`FieldWriteA/B`.  
Single-role пассы остаются на `FieldRead`/`FieldWrite`. Multi-role: geometry hard error (Resolution + plane).  
Proof: `SwapFieldsPass` + `MultiFieldTestPasses.compute`. ADR-008.  
Тесты: `FieldSlotNamingTests`, `SwapFieldsPassTests`.

---

## Milestone 2c.1 — Gray-Scott (готово)

`GrayScottPass` (U+V multi-role WritePingPong) + `SeedScalarDiskPass` (one-shot via `ShouldDispatch`/`hasFired`).  
`GrayScottPasses.compute`. Defaults Du/Dv/F/k калибровочные. `saturate` на выходе — clamp, не замена CFL. ADR-009.  
Рекомендация: **N=1–4 `GrayScottPass` подряд за кадр** — компромисс скорость реакции vs стабильность; калибровать при Speed=1.  
Тесты: `GrayScottPassTests`, `SeedScalarDiskPassTests`.  
Пресет: `Assets/Effects/Gray-Scott.asset`.

### Field-only: `DataSourceKind.None`

`NoneSource` → `ParticleSet` capacity 0. Авторегистрация particle-атрибутов пропускается; particle-пассы no-op (`Count==0`); VFX `SpawnCount=0`.  
Для RD / grid-only эффектов (Gray-Scott) — **Source Kind = None**, не «куб с 1 частицей».

---

## ADR-012 — Kinematic heading boids (готово)

`ClearVelocityPass`, `AddNormalizedVelocityFieldPass`, `AddNormalizedGradientFieldPass`, `HeadingSteerPass` + атрибут `heading`.  
Kinematic integrator (Rivalry modern): force accumulator без dt → nlerp heading → **snap** `velocity = heading * CruiseSpeed`.  
`Boids_mk1`: P2G (cruise v) → Clear → AddNormalized (align 0.8 / coh +0.6 / sep −1.2) → HeadingSteer (turn 0.15, cruise 4) → Integrate → Wrap. Speed=20, `flockVel` 64×64, 6× DiffuseVelocity. **Без** Curl/Drag/Limit/Steer/SampleGradient.  
Пресет: `Tools/M3D/ADR-012 Reconfigure Boids_mk1`. Тесты: `ClearVelocityPassTests`, `AddNormalizedVelocityFieldPassTests`, `AddNormalizedGradientFieldPassTests`, `HeadingSteerPassTests`.

---

## ADR-011 — Boids alignment Steer + DiffuseVelocity (готово)

`SteerToVelocityFieldPass` (Force, Reynolds) — **остаётся в каталоге**; на `Boids_mk1` заменён ADR-012 AddNormalized*.  
`DiffuseVelocityFieldPass` — Laplacian на Velocity `float2` (`FieldPasses.compute`); по-прежнему на `Boids_mk1` перед G2P.  
Gray-Scott-Boids: Speed=50, blur+Steer. Тесты: `SteerToVelocityFieldPassTests`, `DiffuseVelocityFieldPassTests`.

---

## ADR-013 — Sampler + Advect Velocity (готово)

`sampler_linear_clamp` подтверждён численно (Scalar 64×64, SampleLevel между текселями: obtained = bilinear, Δ=0; |Δ| to nearest = ¼–½ текселя). Переименование не требуется.  
`AdvectVelocityFieldPass` — semi-Lagrangian self-advection, WritePingPong Velocity ×2, `FieldPasses.compute`. `dissipationRate` как Decay: CPU `exp(-rate·dt)`, 0=выкл.  
MCP: uniform `(1,0)` max|Δ|=0; integer bump `vx=2` на фоне `(1,0)` за 8 шагов пик `x: 20→28`, val Δ=0 (backtrace по сетке). Fractional Gaussian extra на carrier `1.7`: амплитуда extra `0.999→0.605` (−39%) — диссипация bilinear. Позиция COM при amp=1 `+14.94` vs passive `13.6` — не ошибка backtrace, а self-advection лишней скорости. amp=0.05: overshoot **0.100** (`R32G32F`, внутри потолка `N·A/2=0.200`); **0.26** на `R16G16F` превышает потолок — half непригоден для измерения. MCP `13.75` не подтверждён. Dye/pressure/vorticity и wiring в пресет — вне скоупа. Контракт: `AdvectVelocityFieldPassTests`. Численно: `HarnessAdvectTests`.

---

## ADR-014 — GPU numeric test harness (готово)

EditMode-харнес `FieldTestHarness`: test-only `HarnessProbes.compute` (не в Pass Library), `GraphicsBuffer.GetData`, цикл Execute + Swap как у World.  
Миграция ручных MCP-чисел: `HarnessSamplerTests` (bilinear `sampler_linear_clamp`), `HarnessDiffuseTests` (Σ / max-principle / CFL / CPU-оракул), `HarnessAdvectTests` (uniform / integer bump / Gaussian COM). Инфра: `HarnessClearTests`.

---

## ADR-015 — World-owned repeat loop (готово)

`SimPass.RepeatCount` (virtual, default 1, без `[SerializeField]` в базе). `SimulationWorld.Update` повторяет `Execute + Swap` N раз внутри одного `ProfilingScope`; проверка `LastExecuteDispatched` — по итерации. `RepeatCount < 1` — ошибка Build (`RepeatCountValidator`, ADR-015 §4). Первый потребитель: `JacobiPhiPass` (дефолт 40). Тесты: `RepeatCountTests`.

---

## ADR-016 — Единицы по семействам пассов (документация)

Три соглашения: texel (Diffuse / DiffuseVelocity / GrayScott, без `/h²`), UV (G2P-градиент, без `/Size`), world (Advect + fluid F1). Существующие texel/UV не меняются. Fluid-проекция: `fluidD` / `fluidPhi`, квадратный тексель (`RequiresSquareTexel`, F1.1). Тест: `HarnessDiffuseTests.Diffuse_OneStepDelta_IsTexelLaplacian_WhenHIsNotOne` (`Size=10`, 32², центр −3).

---

## ADR-019 — Fluid2D solver, постфактум (готово)

Сводка Stam без нового кода: collocated cell-centered, Jacobi×40, `fluidD`/`fluidPhi` R32, free-slip после Subtract и Advect. Known limitation — **несогласованность дискретных операторов div/grad/Jacobi** (замер: ADR-020 §3). Odd-even интерьера на dye не виден — MAC не открывали. Файл: [`ADR-019-Fluid2D-Solver.md`](ADR/ADR-019-Fluid2D-Solver.md).

## F1.8 / F1.8b — Harris-order (закрыто, production без смены)

λ=4: confound Jacobi k=16, не голос про порядок. λ=8 A=1: гейт 4 ок, B ниже A на 8/8 (`B/A` 0.55–0.72), ≥2× нет. Visual: Harris — тонкий хребет, Fluid2D — пух/разрыв; Inf/шахматки нет. **Вердикт [ADR-024 §7](ADR/ADR-024-Harris-Order-Experiment.md):** гипотеза по направлению верна, по силе нет; `Fluid2D.asset` остаётся Project→Advect. Scope: TG + R32, 8 кадров; visual на боевом R16. Не доказано, что Project→Advect лучше «в целом». Follow-up до production-решений F2: R16-цепочка ([Techdebt 8i](last/Techdebt.md)); smoke Build — [8j](last/Techdebt.md).

---

## F1.7 — AdvectScalarPass (готово)

`AdvectScalarPass` в `FieldPasses.compute` (`#ifdef KERNEL_ADVECTSCALAR`): пассивный `dye_next = sample(dye, saturate(uv − u·dt/Size)) * Dissipation`. Dye WritePingPong A, velocity Read B. Пресет Fluid2D: Seed после Touch, AdvectScalar после второго SolidWall; dye R16, 128², dye-quad. Тесты 3.1–3.5: dCOM_x=7.99997902 (ожидание 8), velocity bitwise, odd-even интерьера **не виден**. F0.5 / краска тачем / MAC — вне скоупа.

---

## F1.6 — Fluid2D пресет (готово)

`Assets/Effects/Fluid2D.asset`: Source None, 128² Size 32, XZ, `velocity` R16G16 / `fluidD`+`fluidPhi` R32 / `dye` R16. Живая цепочка (F1.6+F1.7): Touch → Seed(dye) → Divergence → ZeroMean → Jacobi×**40** → Subtract → SolidWall → Advect(`velocity`, DissipationRate=0) → SolidWall → AdvectScalar. Quads: velocity `colorScale=0.125`, dye heatmap. Меню `Create Fluid2D Effect` / `Assign Fluid2D To Scene` (visualEffect не снимать, GroundXZ). Калибровка: Bias=256 хватило (MaxFieldSpeed=20, удержание ~10 с, Inf/NaN нет). Тест: `Fluid2DPresetTests` (не GPU).

---

## F1.4 — SolidWallVelocityPass (готово)

`SolidWallVelocityPass` в `FluidPasses.compute` (`#ifdef KERNEL_SOLIDWALL`): free-slip `u·n = 0` на рамке, WriteInPlace Role A на `velocity`, слот `FieldWrite` (не `FieldWriteA`). Пуассон и ZeroMean не меняются. Тесты 3.1–3.3 зелёные (изолированный харнес только `velocity`). В пресете Fluid2D — после Subtract и ещё раз после Advect.

---

## F1.3 — SubtractPhiGradientPass (готово)

`SubtractPhiGradientPass` в `FluidPasses.compute` (`#ifdef KERNEL_SUBTRACT`): `u ← u* − ((ΦE−ΦW)/4, (ΦN−ΦS)/4)`, WriteInPlace Role A на `velocity`, Read Role B на `fluidPhi`, `u*` из `FieldWriteA`. Тесты 3.1–3.6 зелёные. Цепочка 3.6, k=8, Jacobi×40, 64² Size=32: meanD=−0.0478352606, |mean|/max=0.0183057487, maxBefore=2.61312771, maxAfter=0.58626616, **ratio=4.45723772** (≥3×). Исторически k=8 давал 4.46× на пороге 10× (красный), k=12 — 2.49×. В пресете Fluid2D после Jacobi, перед SolidWall.

---

## F1.2 — JacobiPhiPass (готово)

`JacobiPhiPass` в `FluidPasses.compute` (`#ifdef KERNEL_JACOBI`): `ΦC ← (ΦN+ΦS+ΦE+ΦW − D)/4`, WritePingPong Role A на `fluidPhi`, Read Role B на `fluidD`. `RepeatCount = iterations` (дефолт 40). `fluidPhi` = `R32_SFloat`. Тесты: `JacobiPhiPassTests`. В пресете Fluid2D после ZeroMean, Iterations=40.

### F1.2b — ZeroMeanScalarPass (готово)

`ZeroMeanScalarPass` в `FluidPasses.compute` (`#ifdef KERNEL_ZEROMEAN`): `D ← D − mean(D)` по всем текселям, три кернела в одном Execute (Clear / Accum / Apply), WriteInPlace Role A на `fluidD`, InterlockedAdd uint с Bias=256. Не `FieldAccumBuffer`. Тесты 3.1–3.5 зелёные. 64²: Scale=512; 3.1 meanBefore=1 meanAfter=0 maxAbsAfter=0; 3.4 meanD_after=0 meanPhi=0; 3.5 meanPhi1=0 meanPhi2=0. В пресете Fluid2D между Divergence и Jacobi. World на Teardown вызывает `Dispose` у пассов (`GraphicsBuffer` mean).

---

## F1.1 — DivergenceFieldPass + RequiresSquareTexel (готово)

`SimPass.RequiresSquareTexel` + `SquareTexelValidator` на Build: (a) квадратный тексель, (b) совпадающее Resolution на всех полях пасса (переопределяет послабление `ValidatePassFieldCoordinates`). `DivergenceFieldPass` в `FluidPasses.compute`: `D = uE.x − uW.x + uN.y − uS.y`, clamp-граница, `fluidD` = `R32_SFloat`. Тесты: `DivergenceFieldPassTests`. В пресете Fluid2D после Seed(dye).

---

## F0.4 — точечные фиксы (готово)

`VfxParticleBinder`: `HasGraphicsBuffer("PositionBuffer")` + `LogWarning`, не молчаливый skip. HeadingSteer / BoxBounds wrap: `!(len > eps)` и per-axis wrap при `extents.y=0`. `FieldSet.Release` снимает `RenderTexture.active`. Advect: физическая вилка overshoot, не калиброванный 13.70±0.05.

---

## Файлы (ключевые)

```
Assets/Scripts/Passes/     FieldPasses.cs (… AdvectScalar, CopyScalar, LimitedMacCormackCombine, …), FluidPasses.cs (Divergence, Jacobi, ZeroMeanScalar, SubtractPhiGradient, SolidWallVelocity, VorticityConfinement), DynamicsPasses.cs (ClearVelocity, HeadingSteer, SpeedToValue, HeadingToValue), P2GPasses.cs
Assets/Scripts/Runtime/    SimPass.cs, SimulationWorld.cs, PrimitiveParticleBinder.cs, VfxParticleBinder.cs, ScriptedTouchStroke.cs, RepeatCountValidator.cs, SquareTexelValidator.cs
Assets/Shaders/GPU/Passes/ DynamicsPasses, FieldPasses, FluidPasses, GradientPasses (AddNormalizedGradient)
Assets/Tests/Editor/       ValuePalettePassTests, PrimitiveParticleBinderLutTests, SimulationWorldWithoutVisualEffectTests, PrimitiveParticleBinderTests, BoidsMk1PrimitiveWorldSmokeTests, Fluid2DHighResDyeSmokeTests, Fluid2DHighResDyeCrossResTests, Fluid2DHighResDyePresetTests, Fluid2DHighResDyeWorldSmokeTests, ScriptedTouchStrokeTests, Fluid2DHarrisOrderPresetTests, Fluid2DHarrisOrderWorldSmokeTests, LimitedMacCormackDyeTests, CopyScalarPassTests, Fluid2DMacCormackDyePresetTests, Fluid2DMacCormackDyeWorldSmokeTests, VorticityConfinementPassTests, Fluid2DVorticityPresetTests, Fluid2DVorticityWorldSmokeTests, Fluid2DProductionProfileTests, Fluid2DWorldSmokeTests, HarrisOrderExperimentTests, AdvectScalarPassTests, Fluid2DPresetTests, …
Assets/Scripts/Editor/     M3DDemoTools.cs, Adr030PrimitiveRenderSetup.cs, PostProcessingSetup.cs, Adr012BoidsMk1Setup.cs
Assets/Scripts/Runtime/    …, PostFX/M3DVolumeMobileGate.cs
Assets/Settings/           M3DVolumeProfile.asset (Bloom + ACES; не DefaultVolumeProfile)
Assets/Effects/            Fluid2D.asset, Fluid2D_HarrisOrder.asset, Fluid2D_Vorticity.asset, Fluid2D_MacCormackDye.asset, Fluid2D_HighResDye.asset, Fluid2D_DyeInject.asset, Fluid2D_DyeInjectVC.asset (эксперименты, не production)
```

---

## Вне скоупа (далее)

MAC / Rhie–Chow (триггер — устойчивая шахматка интерьера **после** сравнения с baseline F2.0; F2.0 visual и F1.7 не виден) · Trail/persistence · AggregationMode enum · dt clamp (Techdebt 1b). F3.1 и spatial hash P1 закрыты выше по файлу.
