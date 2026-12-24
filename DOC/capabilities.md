# Возможности проекта — M3D Framework

**Снимок:** 2026-10-14. Числа S10 до 2026-10-12 недействительны (энергосбережение). Визуальная приёмка C1 действует. Фазы по этим числам ждут новой базы.  
**Стек:** Unity 6 · URP · VFX Graph · UniTask  
**Онбординг:** [`getting-started.md`](getting-started.md) · [`pass-catalog.md`](pass-catalog.md) · [`architecture.md`](architecture.md) · [`status.md`](status.md) · [`roadmap`](last/roadmap_m2a.md)

---

## Что это

GPU playground / фреймворк: источники → SoA particles + grid fields → compute passes → Primitive-квады / debug quad.

```
Source → ParticleSet + FieldSet → SimPass pipeline → Binders
```

---

## Что умеет сейчас

### Particles / источники

| `DataSourceKind` | Поведение |
| --- | --- |
| Cube / Mesh / Bitmap | Заполняют `restPosition`, задают `ParticleSet` capacity |
| **None** | 0 частиц (`NoneSource`); field-only эффекты; particle-пассы no-op; если на объекте есть `VisualEffect` — `SpawnCount=0` |
| **Swarm** | Спавнит диски с `teamId` и курсом. Сила соседей и курс из команды есть в пресете `Boids_hash` |
| **teams** | Список команд на эффекте, максимум 8. Буфер читают сила соседей и курс. Цвет — `TeamProfile.Color`, его читает билборд |
| **Boid Neighbor Force** | Сила соседей есть. Пресет `Boids_hash`. `walkMode` по умолчанию 1; режимы 0 и 2 заморожены (ADR-048). Режим 2 читает упакованную запись и откатывается на 1, если пакета в кадре нет, или на 0, если радиус больше ячейки. Флаг `AlignFromVelocity` (выкл., ADR-057) считает alignment по скорости соседей и без снимка, ядра, `WalkMode` 1 или радиуса в ячейке бросает ошибку, а не откатывается на курс. Пресет `Boids_hash_classic_vel` включает флаг на рецепте classic без точек. `-m3d_forcerep N` (1..16) повторяет выбранный кернел в скрэтч и не входит в `HasOverride`; `RepeatCount` остаётся 1 |
| **Team Heading Steer** | Курс и скорость берутся из команды. Пресет `Boids_hash` |
| **Swarm Point Force** | Точки редактора. Вес равен длине силы (направление нормализовано). Пресеты `Boids_hash_points`, `Boids_hash200k_points` |
| **Swarm Spring Force** | Те же точки, вес это жёсткость: длина силы `расстояние · |weight| · профиль`. Вместе со `Swarm Point Force` нельзя: список один |
| **Team Classic Steer** | Вместо `Team Heading Steer`, после силы соседей и `Swarm Point Force`. До пасса `velocity` — сумма сил, после — реальная скорость в коридоре команды (`minSpeed`, `maxSpeed`, `maxForce`, `forceGain`; старт 4 / 8 / 12 / 5). Пресеты `Boids_hash_classic`, `Boids_hash_classic_points` |
| **Hash Counts To Field** | Гистограмма ячеек хэша в скалярное поле `hashCount`. Пресет `Boids_hash`, меню `Tools/M3D/Create Boids Hash Effect` |

Builtins: `restPosition`, `position`, `velocity`, **`heading`**, `value`, `inertialVelocity` (скорость между кадрами классического хвоста; ноль значит «ещё не было шага»).  
Авторегистрация атрибутов по Reads/Writes — **пропускается** при Capacity=0 (None).

Present частиц ([ADR-031](ADR/ADR-031-Primitive-Only-And-Value-Palette.md)): при `Count > 0` всегда `PrimitiveParticleBinder` + `M3D/ParticleBillboard`. `VisualEffect` для `Build` не нужен. Инспекторные **Particle Size / Color / Gradient / Value Scale** читаются при сборке мира. **Particle Render Mode** и меню Enable/Disable пишут ассет и на кадр не влияют (`VfxParticleBinder` не создаётся). По умолчанию цвет берётся из вертикали скорости (мировая +Z): есть атрибут `velocity` — LUT по `DirectionToValue`, `_UseDirection=1`. Нет скорости — прежний путь: есть `value` — LUT 256×1, `_UseLut=1`; нет — плоский `_Color`, `_UseLut=0`. `particleSize` — мировые единицы квада: при 0.05 и рое на весь кадр квад меньше пикселя и мигает (проверено 2026-09-25 без LUT; 0.2 почти убрало мигание). Писатели `value`: `SpeedToValue`, `HeadingToValue`. `TeamToValue` — класс без ядра, `Initialize` падает.

### Fields (M2a)

- Декларация на EffectAsset (`FieldDescriptor`: format, resolution, plane basis).
- `FieldAccess`: Read / WriteInPlace / WritePingPong (World-owned Swap, только после реального dispatch).
- Пассы: ClearField, TouchInjectVelocity, **StrokeInjectField**, DecayField / **DecayFieldScalar**, SampleVelocityField, **SteerToVelocityField**, **AddNormalizedVelocityField**, **AddNormalizedGradientField**, **SampleGradientField**, **DiffuseField**, **DiffuseVelocityField**, **AdvectVelocityField**, **AdvectScalarPass**, **DivergenceFieldPass**, **JacobiPhiPass**, **ZeroMeanScalarPass**, **SubtractPhiGradientPass**, **SolidWallVelocityPass**, **VorticityConfinementPass**, **ClearVelocity**, **HeadingSteer**.
- Очередь отрезков: `SimulationWorld.EnqueueStroke`, до 64 за кадр. `useRuntimeCopy` держит рабочую копию эффекта. Поле `current` и жест G1a: [ADR-070](ADR/ADR-070-G1a-Stroke-Current-And-Gesture.md).
- Texture slots: `FieldRead` / `FieldWrite` (single-field); multi-field: `FieldReadA/B` + `FieldWriteA/B` (ADR-008 / M2c).
- `RepeatCount` (ADR-015): World повторяет `Execute + Swap` N раз за кадр (итерации решателя, не субшаги `dt`). Default 1; `JacobiPhiPass` переопределяет (дефолт 40).
- Единицы по семействам (ADR-016): RD/boids-диффузия — **texel** Laplacian без `/h²`; G2P-градиент — **UV** без `/Size`; fluid — **world**. Существующие texel/UV не меняются. `RequiresSquareTexel` проверяется на Build (`SquareTexelValidator`, ADR-017).
- Debug: `FieldDebugQuadsBinder` + `M3D/FieldDebug` — слоты (`VectorRg` / `ScalarHeatmap` + Gradient LUT + hdrIntensity), layout по AxisU. Desktop post-FX: global `M3D Volume` + `M3DVolumeProfile` (Bloom + ACES); на мобилке Volume выключает `M3DVolumeMobileGate` (ADR-025).

### Multi-field kernel (M2c)

- `FieldSlotRole` A/B на `FieldRequest`; `FieldRequestSets.Pair`.
- Multi-role: plane always matches (hard error). Resolution — у write и у `Load`; UV-read по контракту может отличаться (ADR-001 §8 / поправка ADR-008). `ValidateMatchingFieldGeometry` по умолчанию всё ещё требует matching Resolution у всех ролей; снятие для UV-read — **точечный opt-in-флаг** `AllowResolutionMismatch` на конкретном запросе (не общее правило для всех Read-ролей — сломало бы изолированные тесты `JacobiPhiPass`/`SubtractPhiGradientPass`). Флаг стоит только на `AdvectScalarPass.velocity` — F0.5, закрыт через [ADR-029](ADR/ADR-029-Cross-Resolution-Dye.md) (F3.0). `RequiresSquareTexel` (ADR-017) оставляет matching для fluid-`Load`. Proof `SwapFieldsPass`.

### Gray-Scott (M2c.1)

- `GrayScottPass` — dual Scalar U/V, WritePingPong; `GrayScottPasses.compute`.
- `SeedScalarDiskPass` — one-shot disk (ShouldDispatch / hasFired, reset на Initialize).
- Рекомендация: N=1–4 GrayScottPass за кадр при Speed=1 (калибровать эмпирически). ADR-009.
- Пресет: **`Assets/Effects/Gray-Scott.asset`** — `Source Kind = None`, поля **XZ**, `TouchInjectGrayScott` после React, debug quads U/V.
- Гибрид: **`Assets/Effects/Gray-Scott-Boids.asset`** — boids + `agentPresence` Replace P2G → `AgentBoost`/`AgentErode` (gain 0.3); U/V/presence res 128 / size 50.
- One-way: **`Assets/Effects/Gray-Scott-Agents.asset`** — движение частиц + presence → GS; **без** flock-полей и SampleVelocity/Gradient.

### P2G (M2b.1)

- `FieldAccumBuffer` + ClearAccum / ScatterVelocity / NormalizeVelocity (average per texel).
- Композиция: accumulate-onto-decaying vs Replace (ClearField + ClearAccum + Scatter + Normalize).
- Демо: **AgentFieldEcho**.
- Normalize пишет в `FieldWrite` (generic slot).

### Density P2G (M2b.2.1)

- `ScatterDensity` / `NormalizeDensityAccum` — sum (∝ count), Scalar field; `DensityPasses.compute`.
- **Replace:** ClearField(density) каждый кадр.  
- **Accumulate-onto-decaying:** без ClearField; после Normalize — `DecayFieldScalar` (M2b.3.1 / ADR-007).

### G2P gradient (M2b.2)

- `SampleGradientFieldPass` — Force: `velocity += ∇φ * Strength * dt` (Scalar field, ADR-004).
- Kernel в `GradientPasses.compute` (`Texture2D<float> FieldRead`).

### Diffuse (M2b.3) + velocity blur (ADR-011)

- `DiffuseFieldPass` — 5-point explicit Laplacian, WritePingPong, Scalar; `DiffusePasses.compute`.
- `DiffuseVelocityFieldPass` — тот же Laplacian на `float2` Velocity (`FieldPasses.compute`); для blur `flockVel` перед alignment.
- Рекомендация: `NormalizeDensity → несколько мягких Diffuse подряд в кадре → SampleGradient` (не «больше кадров ожидания»). Дальнодействие = rate × число Diffuse/кадр × размер текселя; вялость между далёкими кластерами — ожидаемая сходимость, не баг. ADR-006 / [`status.md`](status.md).

### Kinematic heading boids (ADR-012)

- `ClearVelocityPass` — GPU zero `velocity` (force accumulator reset).
- `AddNormalizedVelocityFieldPass` / `AddNormalizedGradientFieldPass` — unit direction × weight, **без dt**.
- `HeadingSteerPass` — nlerp `heading`, flatten Y, snap `velocity = heading * CruiseSpeed`.
- `Boids_mk1`: P2G → Clear → AddNormalized* → HeadingSteer → Integrate → Wrap (Speed=20) → `HeadingToValue` (present, без dt). **Не** Newton (Curl/Drag/Limit/Steer/SampleGradient).

### Alignment G2P (ADR-011)

- `SteerToVelocityFieldPass` — Force: Reynolds `v += (fieldVel − v) * strength * dt`. Gray-Scott-Boids / legacy.
- `DiffuseVelocityFieldPass` — blur `flockVel` перед G2P.

### Scalar Decay (M2b.3.1)

- `DecayFieldScalarPass` — `value * exp(-rate·dt)`, WritePingPong, Scalar; `DecayPasses.compute` (Load).
- Пайплайн памяти: `ClearAccum → ScatterDensity → NormalizeDensity → DecayFieldScalar → [Diffuse…] → SampleGradient`.

### Pass library

| Категория | Примеры |
| --- | --- |
| Shape / Force / Dynamics | CopyRest, Twist, Gravity, Vortex, **SampleGradient**, **AddNormalizedGradient**, **SteerToVelocityField**, **ClearVelocity**, **HeadingSteer**, Integrate, Bounds, … |
| Emit / Transport | ClearField, **SeedScalarDisk**, TouchInject, Decay / **DecayScalar**, **Diffuse** / **DiffuseVelocity**, **AdvectVelocity**, **AdvectScalar**, **Divergence** / **ZeroMeanScalar** / **Jacobi** / **SubtractPhiGradient** / **SolidWallVelocity** / **VorticityConfinement**, **SwapFields**, **GrayScott**, SampleVelocity, ClearAccum, ScatterVelocity/Density, Normalize |

### Демо-пресеты

| Пресет | Идея |
| --- | --- |
| TwistedCube | shape |
| GalaxySwirl / ReactiveDust | dynamics + touch на частицах |
| **HybridTouchField** | touch → velocity field → particles |
| **AgentFieldEcho** | particles → agentVelocity field (P2G) |
| **Gray-Scott** | field-only RD (`Source Kind = None`, XZ + touch inject) |
| **Boids_mk1** | kinematic heading + fields (ADR-012) + `HeadingToValue` и fire-LUT (ADR-031, EditMode; Play-цвета не закрыты). Primitive безусловный, `particleRenderMode` на диске `Vfx` и игнорируется |
| **Boids_hash** | Swarm 3000, хэш, гистограмма `hashCount`, сила соседей и курс из команды. Меню `Tools/M3D/Create Boids Hash Effect`, сцена `Boids_Hash`. 5c закрыт, порог доли cap снят: [`play-5c-boids-hash.md`](last/play-5c-boids-hash.md). Прежние числа S10 (30 000 при nn48 на потолке 60 Гц, 100 000 при nn32 только на 1520×720) сняты в режиме энергосбережения и базой не являются (2026-10-14, ADR-040 errata 6). Цвет команды — циан → синий, как у команды 0 `Boids_hash_2teams` |
| **Boids_hash_2teams** | Две стаи RedBlue (циан → синий) и YellowGreen (жёлтый → оранжево-красный) по 1500, навстречу. Меню `Tools/M3D/Create Boids Hash 2 Teams Effect`, сцена `Boids_Hash_2Teams`. На 15 с перекрытие двух цветов, множитель чужих 4: [`play-6b-two-teams.md`](last/play-6b-two-teams.md) |
| **Physarum** | след `trail`: ScatterDensity → Decay 0.8 → Diffuse ×2 → `PhysarumSteer` (угол за шаг, без dt) → Integrate → Wrap. Куб 32³, поле 128². EditMode зелёный; Play-сеть не закрыта |
| **Physarum_Fluid** | тот же след плюс `TouchInject` → `DecayField` 0.4 на `velocity` → `AdvectScalar` (`wrapUv`, dissipation 0). Без проекции. EditMode зелёный; Play пальцем не закрыт |
| **Gray-Scott-Boids** | boids → agentPresence → Boost/Erode U/V (+ field→boids) |
| **Gray-Scott-Agents** | agents → GS only (no field feedback) |
| **Fluid2D** | Stam: Touch → Seed(dye) → Divergence → ZeroMean → Jacobi×40 → Subtract → SolidWall → Advect → SolidWall → AdvectScalar (None, GroundXZ, velocity+dye quads) |
| **Fluid2D_Vorticity** | эксперимент: Advect → VC → Project → Wall → dye (`ε_vc=1`, `borderMargin=2`); не production; look интерьера не взят |
| **Fluid2D_MacCormackDye** | эксперимент F2.2: VC-цепочка + limited MacCormack dye (`dyeMacScratch`); не production; look не взят (клубы как Vorticity) |
| **Fluid2D_HighResDye** | эксперимент F3.0: Stam как Fluid2D, `dye` 512² при `velocity` 128² (тот же Size 32); visual: острее, тот же гриб; не production |
| **Fluid2D_DyeInject** | эксперимент F3.1: HighResDye + тонкий сид `RadiusUV=0.04` + `TouchInjectScalar` в `dye`; visual принят 2026-10-21; не production |
| **Fluid2D_DyeInjectVC** | эксперимент F3.4: DyeInject + `VorticityConfinement` (`ε=25`, `m=2`) перед Divergence; visual принят 2026-10-21; не production |

---

### Fluid projection (Stam)

- Кернелы проекции: Divergence / **ZeroMeanScalar** (`fluidD` zero-mean перед Jacobi) / Jacobi / SubtractPhiGradient / **SolidWallVelocity** (free-slip `u·n=0` на рамке). **VorticityConfinement** — look-тикет F2.1 на `Fluid2D_Vorticity.asset` (Harris + VC до проекции), не в production.
- Пресет `Fluid2D` есть (`Assets/Effects/Fluid2D.asset`, меню Create/Assign): Touch → Seed(dye) → project → wall → advect(velocity) → wall → **AdvectScalar**; quads velocity+dye. Сводка Stam: [ADR-019](ADR/ADR-019-Fluid2D-Solver.md). Порядок project→advect измерен ([ADR-024](ADR/ADR-024-Harris-Order-Experiment.md) §7) и подтверждён visual F2.3 — Harris на λ=8 чуть чище по D, look-нить не взят; production не меняли. Эталон: `Fluid2D_HarrisOrder.asset`. F2 закрыта: [ADR-026](ADR/ADR-026-F2-Small-Scale-Structure.md). VC — [ADR-027](ADR/ADR-027-Vorticity-Confinement-Pass.md). F2.2 — [ADR-028](ADR/ADR-028-Limited-MacCormack-Dye.md). Odd-even интерьера на dye **не виден** — MAC не открывали.
- **F3.0 (готово):** `Fluid2D_HighResDye.asset` — тот же Stam-порядок, `dye` 512² при `velocity`/`fluidD`/`fluidPhi` 128² (F0.5 cross-res dye, [ADR-029](ADR/ADR-029-Cross-Resolution-Dye.md)). Visual заметно острее `Fluid2D` на том же жесте, макро-силуэт (гриб) не меняется — меньше bilinear-смаз tracer, не новая топология velocity. Production `Fluid2D.asset` не менялся.

---

## Ограничения

| Тема | Сейчас |
| --- | --- |
| Stable Fluids (Stam-minimum + F2/F3 скоуп) | F1 закрыта ([ADR-019](ADR/ADR-019-Fluid2D-Solver.md)). F2.0–F2.3 закрыты ([ADR-026](ADR/ADR-026-F2-Small-Scale-Structure.md)): look (тонкая нить) не взят VC/MacCormack, production остаётся `Fluid2D` Project→Advect. F3.0 закрыт ([ADR-029](ADR/ADR-029-Cross-Resolution-Dye.md)): cross-res dye (F0.5) численно и визуально острее на `Fluid2D_HighResDye.asset`, эксперимент, не production. MAC / viscosity вне фазы |
| Texel / UV Laplacian и градиент | Параметры Diffuse / GrayScott / SampleGradient зависят от разрешения и `Size` (ADR-016); не «исправлять» `/h²` |
| Нет emitters | lifetime/compaction позже |
| SpatialHash | Есть (ADR-034): сетка XZ, снимок, сила и steer по командам в `Boids_hash`. Нет стабильного отбора соседей при капе (план §5). Цвет команды читает билборд из `TeamProfile.Color` |
| Fields только 2D | R16 / RG16 |
| Policy C для fields | нет runtime autogen |
| P2G average only | Sum/Max — позже; overflow суммы — док, не guard |
| Multi-field kernel ≤2 | Role A/B; Gray-Scott = M2c.1 |
| Present частиц | Всегда Primitive. `ParticleRenderMode` в инспекторе ничего не переключает. Квад `particleSize` 0.05 легко уходит в субпиксель и мигает |
