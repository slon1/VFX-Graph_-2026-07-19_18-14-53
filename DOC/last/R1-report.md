# R1 — отчёт

Ветка `feature/r1-particle-mix`. Телефон не запускался. `Packages/manifest.json` и `VFX Graph_.slnx` в коммиты не входили.

## Коммиты

| Хеш | Сообщение |
| --- | --- |
| `c18548c` | Soften billboard quads and keep sub-pixel sprites visible. |
| `431ca64` | Cover blend defaults, additive state, and soft-quad coverage. |
| `c0c7251` | Add Play scenes for soft alpha, additive, and the quarter-meter sprite. |
| `b073e94` | Add the mix accumulation and resolve shaders. |
| `8eb0684` | Register mix binders and leave alpha drawing on the other modes. |
| `c87949c` | Draw mix accumulation through a URP renderer feature. |
| `efe5523` | Add the mix feature to the PC and mobile renderers. |
| `e364581` | Cover mix resolve, draw order, and an empty registry. |
| `579fb56` | Add Play scenes for half and full mix resolution. |

Коммит этого отчёта и правки ADR-066 §8 идёт следом.

## EditMode

Явные тесты в сводку не входят. Запись замеров `M3D.P8.WriteMeasure` выключена.

| | Время | Всего | Прошло | Упало |
| --- | --- | --- | --- | --- |
| До кода R1 | 297,69 с | 725 | 722 | 3 |
| После R1.1 и R1.2 | 268,28 с | 750 | 747 | 3 |

Упали те же три: `Preset_MatchesTwoTeams`, `Preset_MatchesDyeInjectComposition`, `Preset_MatchesDyeInjectVcComposition`.

## Формат и MSAA

`SystemInfo.IsFormatSupported(R16G16B16A16_SFloat, Blend | Render)` в этом редакторе (Direct3D12, GeForce GTX 1080) вернуло true. Текстура накопления создаётся с `MSAASamples.None`.

`PC_RPAsset` и `Mobile_RPAsset`: `m_MSAA` = 1 (Disabled). У обоих `m_RendererData` пустой, в списке один Renderer. Пустых слотов, которые пришлось бы заполнять, нет.

| Quality guid | Pipeline | Renderer | Feature |
| --- | --- | --- | --- |
| `4b83569d67af61e458304325a23e5dfd` | `PC_RPAsset` | `PC_Renderer` | Screen Space Ambient Occlusion, M3D Particle Mix |
| `5e6cbd92db86f4b18aec3ed561671858` | `Mobile_RPAsset` | `Mobile_Renderer` | M3D Particle Mix |

`injectionPoint` у обеих feature = 450 (`BeforeRenderingTransparents`). При сохранении `Mobile_Renderer` Unity поднял `m_AssetVersion` с 2 до 3 и дописал поля текущей версии (prepass mask, форматы глубины, `m_TileOnlyMode` 0). Поле `m_UseNativeRenderPass` текущий сериализатор URP больше не пишет ни в PC, ни в Mobile. У SSAO на PC `m_ObjectHideFlags` стал 1.

## Тесты

Отдельный максимум отклонения не снимался: проверки ниже прошли внутри указанных допусков.

| Проверка | Допуск |
| --- | --- |
| Мягкость 0: центр и внутренняя точка квада | альфа совпадает ±0,02 |
| Мягкость 1: центр | 1 ±0,02 |
| Мягкость 1: радиус 0,9 | 0,036 ±0,02 |
| Мягкость 1: вне квада | 0 |
| Минимальный размер 2 при кваде ~0,3 px | хотя бы один пиксель с альфой > 0 |
| Resolve против CPU, включая a = 0 | 2e-3; при a = 0 альфа 0, без NaN и Inf |
| Красный + синий, равный вес | rgb (0,5, 0, 0,5) ±0,01 |
| Альфа 0,75 и 0,25 | rgb (0,75, 0, 0,25) ±0,01 |
| Обратный порядок индексов | относительный 1e-3 |
| Пустой реестр | `LastRecordedPassCount` = 0 |
| Зарегистрированный биндер через RenderGraph | покрытие есть, счётчик проходов > 0 |

Квад ~0,3 px: ортокамера, размер 1, цель 64×64, мировая высота 2. Размер квада `0,3 × 2 / 64` = 0,009375. В знаменателе `pxWS` стоит модуль `UNITY_MATRIX_P._m11`.

Чтение формулы разрешения в EditMode идёт вторым проходом шейдера `M3D/ParticleMixResolve` (`Blend One Zero`). Feature рисует первый проход (`SrcAlpha OneMinusSrcAlpha`).

`mixGain` проверяет `EffectAsset.ValidateParticleFields`. `SpatialHashValidator` не менялся.

## Сцены

Источник копий: `Boids_hash_S20k_sep_s0d-sep-ws3-w1p2`. Симуляция та же (10 проходов, давление h = 0,16, W = 1,2, G0 = 5, w_sep = 3). Все шесть сцен в Build Settings. В коммите у трёх Mix `logMixStats` = 0; флаг включался только на время Play.

| Сцена | Режим | Размер | Прочее |
| --- | --- | --- | --- |
| `..._r1_alpha_soft` | Alpha | 0,5 | softness 1, min pixel 2 |
| `..._r1_add` | Additive | 0,5 | softness 1, min pixel 2 |
| `..._r1_s025` | Alpha | 0,25 | softness 1, min pixel 2 |
| `..._r1_mix_s05` | Mix | 0,5 | gain 2, Half |
| `..._r1_mix_s10` | Mix | 1,0 | gain 2, Half |
| `..._r1_mix_s10_full` | Mix | 1,0 | gain 2, Full |

## Play 5 с

Автотик редактора 16 мс, без записи в SessionState. Ошибок и предупреждений, включая «Mix requires M3DParticleMixFeature», нет. `ready`: 20000 точек, 10 проходов.

| Сцена | Сим. время в `M3D_PERF` |
| --- | --- |
| `r1_alpha_soft` | t 11,8 → 20,0 |
| `r1_add` | t 12,5 → 20,0 |
| `r1_s025` | t 11,7 → 20,0 |
| `r1_mix_s05` | t 11,0 → 20,0 |
| `r1_mix_s10` | больше 8 с после входа в Play |
| `r1_mix_s10_full` | больше 8 с после входа в Play |

## Заполнение из лога `logMixStats`

20000 экземпляров. Цель камеры в этих Play дала половинный буфер 360×232 и полный 720×464.

| Сцена | Буфер | OverdrawEstimate |
| --- | --- | --- |
| `r1_mix_s05` | 360×232 | 0,1907 |
| `r1_mix_s10` | 360×232 | 0,7627 |
| `r1_mix_s10_full` | 720×464 | 0,7627 |

## git status

После коммита документов в дереве остаются изменённый `Packages/manifest.json` (`com.unity.pipeline` 1.0.1 → 1.1.0) и неотслеживаемый `VFX Graph_.slnx`.

## R1-fix

Коммиты: `495fa47` (положение), `3dcd298` (высота цели накопления), `68f05e0` (минимальный размер 2 в трёх сценах Mix). Шейдер разрешения не менялся.

### Положение

Тест `Feature_PositionMatchesAlphaPath` снят до правок шейдеров. Оба квадранта совпали с расстоянием 0,0000, поэтому п. 2 ТЗ не применялся.

| Четверть | Ожидание | Alpha | Mix | Расстояние |
| --- | --- | --- | --- | --- |
| верх-лево, мир (−0,5, +0,5) | (16,00, 16,00) | (16,00, 16,00) | (16,00, 16,00) | 0,0000 |
| низ-право, мир (+0,5, −0,5) | (48,00, 48,00) | (48,00, 48,00) | (48,00, 48,00) | 0,0000 |

Координата Y чтения ниже мирового +Y: проекция в RenderTexture на этом редакторе переворачивает Y, и оба пути попадают в одну и ту же точку. Опорный кадр Alpha — материал билборда биндера, нарисованный матрицами той же камеры. `Graphics.RenderPrimitives` в цель без экрана кадр не заполнил: после чистки альфа была равномерной, центр масс оставался в середине кадра.

### Минимальный размер

До `_MixTargetSize`, квад 0,3 пикселя накопления, `particleMinPixelSize` 2, центр в углу пикселя, считаются пиксели с `acc.a` > 0:

| Режим | До | После |
| --- | --- | --- |
| Half | 0 пикселей | 4, прямоугольник 2×2, пиксели (15,15)–(16,16) |
| Full | 4, прямоугольник 2×2, (31,31)–(32,32) | 4, прямоугольник 2×2, (31,31)–(32,32) |

Half до правки красный, после — зелёный. Full уже попадал в критерий, потому что высота камеры и высота накопления совпадают.

`ParticleMixAccum` берёт высоту из `_MixTargetSize.y`. Feature перед рисованием накопления ставит `cmd.SetGlobalVector("_MixTargetSize", (width, height, 1/width, 1/height))` и разрешает проходу менять глобальное состояние, иначе растеризатор RenderGraph этот вызов запрещает. `ParticleBillboard` по-прежнему на `_ScreenParams.y`.

### Запасной путь Alpha

`PrimitiveParticleBinder` в режиме Mix рисует Alpha через `RenderPrimitives`, только если `Time.frameCount > 2` и `M3DParticleMixFeature.LastFeatureFrame < Time.frameCount - 1`. `LastFeatureFrame` обновляется, когда feature записала проходы. Если feature нет на рендерере, кадр остаётся −1, и со второго кадра биндер рисует Alpha и один раз пишет «Mix requires M3DParticleMixFeature». Неподдерживаемый формат тоже не записывает проход: `AddRenderPasses` выходит раньше, кадр не обновляется, и срабатывает тот же запасной путь.

### Максимумы проверок R1

Сняты повторным прогоном тех же тестов. Числа — модуль отклонения от ожидаемого значения.

| Проверка | Максимум |
| --- | --- |
| Мягкость 0, центр против внутренней точки | 0 |
| Мягкость 1, центр против 1 | 0,00390625 |
| Мягкость 1, радиус 0,9 против 0,036 | 0,00446631 |
| Мягкость 1, вне квада | 0 |
| Минимальный размер билборда, ~0,3 px | пик альфы 0,02249146 (> 0) |
| Resolve против CPU, максимум по каналам | 0,00040692; при a = 0 ошибка 0 |
| Равный вес, красный и синий | 0,00024414 по R и B, G = 0 |
| Альфа 0,75 и 0,25 | R 0,00146484, G 0, B 0,00097656 |
| Обратный порядок индексов | относительное 0 |
| Положение Mix против Alpha | 0,0000 |

### Play при `particleMinPixelSize` 2

`logMixStats` включался в уже идущем Play и на диск не писался. В сценах флаг остался 0. Ошибок нет. На первом Play один раз прошло известное предупреждение целочисленного модуля в `SpatialHash.hlsl`. Предупреждения «Mix requires M3DParticleMixFeature» нет. Кадр Game View в этом прогоне 890×569.

Оценка overdraw считает номинальный мировой размер, не увеличенный квад. Отличие от таблицы выше — размер кадра этого Play.

| Сцена | Буфер | OverdrawEstimate |
| --- | --- | --- |
| `r1_mix_s05` | 356×227 | 0,1887 |
| `r1_mix_s10` | 356×227 | 0,7546 |
| `r1_mix_s10_full` | 712×455 | 0,7563 |

### EditMode

245,93 с. 752 / 749 / 3. До R1-fix было 750 / 747 / 3. Добавились тесты положения и минимального размера. Упали те же три: `Preset_MatchesTwoTeams`, `Preset_MatchesDyeInjectComposition`, `Preset_MatchesDyeInjectVcComposition`. `M3D.P8.WriteMeasure` был выключен.

`Packages/manifest.json` и `VFX Graph_.slnx` по-прежнему вне коммитов. У трёх эффектов Alpha/Additive в рабочем дереве остаётся прежняя пересериализация градиента, в эти коммиты она не входила.
