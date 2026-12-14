# ТЗ: R1, смешивание частиц (мягкий спрайт и взвешенное накопление, вариант B)

**Исполнитель:** Grok. **Ревью:** Claude и владелец.
**Куда положить:** `DOC/last/todo-R1-particle-mix.md`.
**Основа:** [ADR-066](../ADR/ADR-066-R1-Particle-Mix-Blending.md) (§2 текущий рендер, §3 решение, §4 ступени, §5 риски), ТЗ [`todo-P8.1-B4.md`](todo-P8.1-B4.md) (общие правила §0, формат отчёта), код `PrimitiveParticleBinder.cs`, `ParticleBillboard.shader`, `SimulationWorld.cs` (`SetupBinders`), `EffectAsset.cs`. Общие правила ТЗ Б §0 действуют.

## Контекст (одним абзацем)

Сейчас частицы рисуются плоскими квадратами с обычной альфой без сортировки: при перекрытии цвета не смешиваются, квад меньше пикселя мерцает. Владелец выбрал вариант B: цвета перекрывающихся частиц смешиваются взвешенным средним, результат не зависит от порядка рисования. Работа в двух ступенях подряд, без остановки между ними: **R1.1** (мягкий спрайт, режимы `Alpha` и `Additive`, минимальный экранный размер) и **R1.2** (режим `Mix`: накопление в `RGBA16F` и разрешение в `ScriptableRendererFeature`). Вариант C (порог по плотности), накопление направления и слои по командам в это ТЗ не входят.

## 0. Условия

Ветка: создать `feature/r1-particle-mix` от текущей головы `feature/p8-field-neighbors`; не пушить без слова владельца; не коммитить в `experiment/align-from-velocity`. Показать состояние репозитория как в ТЗ Б §0.1. Файл `VFX Graph_.slnx` не коммитить и поводом для остановки не считать. Красные тесты (известные три: `Preset_MatchesTwoTeams`, `Preset_MatchesDyeInjectComposition`, `Preset_MatchesDyeInjectVcComposition`) не чинить; ожидаемое число взять из последнего отчёта `DOC/last/P8.2-S-report.md`. Телефон не запускать, замеры на S10 делает владелец.

**Менять можно:** `ParticleBillboard.shader`, `PrimitiveParticleBinder.cs`, `EffectAsset.cs`, `SimulationWorld.cs` (только передача параметров в `SetupBinders`), новые шейдеры и include, новые классы рендера, Renderer asset URP (только добавление feature), `M3DDemoTools.cs` (только добавление нового меню и билдеров), Build Settings, новые тесты.

**Не менять:** симуляцию (пассы, `FieldDensityPressure`, веса, ассеты симуляции), существующие сцены и ассеты предыдущих фаз (кроме добавления новых), `VfxParticleBinder`, палитру (`ParticlePalette.hlsl`) и её результат, `Tools/s10`.

## Часть A: R1.1, мягкий спрайт и минимальный размер

### 1. Старт

Вывод §0.1; полный EditMode до правок (число, прошло, упало, имена).

### 2. Шейдер `M3D/ParticleBillboard`

Добавить свойства материала (значения по умолчанию воспроизводят текущий рендер):

- `_SrcBlend` (по умолчанию `SrcAlpha`), `_DstBlend` (по умолчанию `OneMinusSrcAlpha`), в шейдере `Blend [_SrcBlend] [_DstBlend]`;
- `_Softness` (0…1, по умолчанию 0): вес спрайта `k = lerp(1, (1 − r²)², _Softness)`, где `r² = 4·dot(uv, uv)`, `uv` от −0,5 до 0,5 (передаётся интерполированно из вершинного шейдера); итоговая альфа `color.a · k`;
- `_MinPixelSize` (пиксели, по умолчанию 0): размер квада `sizeEff = max(size, _MinPixelSize · pxWS)`, где `pxWS = positionCS.w · 2 / (UNITY_MATRIX_P._m11 · _ScreenParams.y)`; при `sizeEff > size` альфа умножается на `(size / sizeEff)²`.

Цвет остаётся `nointerpolation`, палитра не меняется. Динамические ветки по свойствам допустимы, ключевые слова не нужны.

### 3. `EffectAsset` и биндер

В `EffectAsset`: `ParticleBlendMode { Alpha, Additive }` (значение `Mix` добавляется в части B, оно будет последним), `particleBlendMode` (по умолчанию `Alpha`), `particleSoftness` (0…1, 0), `particleMinPixelSize` (≥ 0, 0). `SimulationWorld.SetupBinders` передаёт их в `PrimitiveParticleBinder`. Биндер при `Initialize` и при изменении (как `SetSize`) выставляет `material.SetInt` для `_SrcBlend` / `_DstBlend` (`Alpha`: `SrcAlpha` / `OneMinusSrcAlpha`; `Additive`: `SrcAlpha` / `One`) и `SetFloat` для `_Softness` и `_MinPixelSize`. Блендинг нельзя задавать через `MaterialPropertyBlock`, только через материал.

### 4. Тесты R1.1 (EditMode, GPU допустим как в Б3)

1. Значения по умолчанию `EffectAsset`: `Alpha`, 0, 0.
2. Равенство текущему рендеру при значениях по умолчанию: после `Initialize` материал имеет `_SrcBlend` = `SrcAlpha`, `_DstBlend` = `OneMinusSrcAlpha`, `_Softness` = 0, `_MinPixelSize` = 0.
3. `Additive`: `_DstBlend` = `One`.
4. Шейдер компилируется, один пасс, свойства из §2 присутствуют.
5. Рендер малого квада в `RenderTexture` 64 × 64 (матрицы заданы через `CommandBuffer`, ортографическая): при `_Softness` 0 центр и точка у края квада имеют одинаковую альфу; при `_Softness` 1 центр ≈ 1 (допуск 0,02), точка на 0,9 радиуса ≈ 0,036 (допуск 0,02), вне квада 0.
6. `_MinPixelSize` 2 при квадe размером около 0,3 пикселя даёт ненулевое покрытие (хотя бы один пиксель с альфой > 0).

### 5. Сцены R1.1

Меню `Tools/M3D/Create Particle Blend Test Effects`: из ассета S20k варианта `s0d-sep-ws3-w1p2` три ассета и три сцены (в Build Settings, симуляция не меняется): `..._r1_alpha_soft` (`Alpha`, `particleSize` 0,5, `particleSoftness` 1, `particleMinPixelSize` 2), `..._r1_add` (то же, `Additive`), `..._r1_s025` (`Alpha`, `particleSize` 0,25, softness 1, min 2). Константы и 30 кадров конечны как в Б3; Play в редакторе 5 с на каждой без ошибок и предупреждений.

## Часть B: R1.2, режим Mix

### 6. Шейдеры

Общий include `ParticleMixKernel.hlsl` с функциями `MixKernel(uv)` (= `(1 − saturate(r²))²`, `r² = 4·dot(uv, uv)`) и `MixResolve(acc, gain)` (формулы ADR-066 §3), используемый шейдерами и тестами.

- `M3D/ParticleMixAccum`: те же буферы, палитра и вершинная часть, что у `ParticleBillboard` (включая `_MinPixelSize`), фрагмент выводит `float4(w·rgb, w)`, где `w = color.a · MixKernel(uv) · energy`; `Blend One One`, `ZTest Always`, `ZWrite Off`, `Cull Off`.
- `M3D/ParticleMixResolve`: полноэкранный треугольник; `a = acc.a`, `rgb = acc.rgb / max(a, 1e-4)`, `alpha = 1 − exp(−_MixGain · a)`; `Blend SrcAlpha OneMinusSrcAlpha`, `ZTest Always`, `ZWrite Off`, `Cull Off`; чтение текстуры накопления билинейно.

### 7. Режим `Mix` в биндере

Добавить `Mix` в `ParticleBlendMode`, поля `mixGain` (> 0, по умолчанию 2,0) и `mixResolution` (`Full`, `Half`; по умолчанию `Half`) в `EffectAsset`. `ParticleMixRegistry` (статический): биндер в режиме `Mix` регистрируется в `Initialize` и снимается в `Dispose`. В режиме `Mix` `Execute` готовит `MaterialPropertyBlock` как сейчас, но `Graphics.RenderPrimitives` не вызывает; выставляет данные для рисования (материал накопления, блок свойств, число экземпляров, усиление, масштаб). Если feature не активна в рендерере камеры, биндер рисует как `Alpha` и один раз пишет предупреждение «Mix requires M3DParticleMixFeature». Режимы `Alpha` и `Additive` поведение не меняют.

### 8. `M3DParticleMixFeature`

`ScriptableRendererFeature` и `ScriptableRenderPass` на RenderGraph (по документации URP установленной версии Unity 6000.5.9f1). Два прохода с именами и `ProfilingSampler`: `M3D.MixAccum` (рисует все зарегистрированные биндеры инстансным `DrawProcedural`, 6 вершин на частицу, в текстуру `R16G16B16A16_SFloat`, очищенную нулём, без глубины, размер = размер цели камеры × масштаб `Half`/`Full`) и `M3D.MixResolve` (накладывает результат на цветовую цель камеры). `renderPassEvent` сериализуется, по умолчанию `BeforeRenderingTransparents`. Выполняется только для камер `Game` и `SceneView`; если реестр пуст, проход не добавляется и текстура не создаётся. Перед выбором формата проверить `SystemInfo.IsFormatSupported(GraphicsFormat.R16G16B16A16_SFloat, GraphicsFormatUsage.Blend | GraphicsFormatUsage.Render)` и записать в отчёт. Проверить, что рисование инстансов с `GraphicsBuffer` из `MaterialPropertyBlock` работает в растровой команде RenderGraph; если нет, остановка и отчёт (запасной путь, отдельная камера с целевой текстурой и `renderParams.camera`, только по слову владельца).

Feature добавить во все Renderer asset, на которые ссылается активный URP asset по всем уровням Quality; список записать в отчёт; другие feature не трогать. Поведение с MSAA камеры проверить и записать.

### 9. Тесты R1.2 (EditMode, GPU допустим как в Б3)

1. Формула разрешения: текстура накопления 4 × 4 с известными значениями, включая `a = 0`, через материал `ParticleMixResolve` в `RenderTexture`; сравнить с CPU-эталоном (`rgb / max(a, 1e-4)`, `1 − exp(−k·a)`), допуск 2e-3; при `a = 0` альфа 0, без NaN и Inf.
2. Ядро: одна красная частица с альфой 1 через `ParticleMixAccum` в текстуру 64 × 64: вес в центре ≈ 1 (±0,02), на 0,9 радиуса ≈ 0,036 (±0,02), вне квада 0.
3. Среднее: красная и синяя частицы в одной точке с равным весом дают после разрешения `rgb` ≈ (0,5, 0, 0,5) (±0,01); при альфах 0,75 и 0,25 дают ≈ (0,75, 0, 0,25).
4. Независимость от порядка: те же две частицы в обратном порядке индексов дают то же накопление с относительным допуском 1e-3.
5. Реестр: биндер `Mix` регистрируется и снимается при `Dispose`; два биндера рисуются оба; биндеры `Alpha` и `Additive` не регистрируются.
6. Пустой реестр: проход не записывается, текстура не создаётся (проверка счётчика, например `LastRecordedPassCount == 0`).
7. Значения по умолчанию `mixGain`, `mixResolution`; валидатор `mixGain > 0`.
8. Тесты R1.1 и всех предыдущих фаз зелёные без правок ожиданий (три известных красных остаются).

### 10. Оценка заполнения и счётчики

`ParticleMixStats` (статический, без чтения GPU): число экземпляров, размер текстуры накопления, `OverdrawEstimate = instanceCount · sizePx² / (W · H)`; вывод в `Debug.Log` раз в 120 кадров только при включённом поле `logMixStats` на `SimulationWorld` (по умолчанию выключено). Замеров GPU не требуется.

### 11. Сцены R1.2

Меню `Tools/M3D/Create Particle Mix Demo Effects`: из ассета S20k варианта `s0d-sep-ws3-w1p2` три ассета и три сцены (в Build Settings, симуляция не меняется): `..._r1_mix_s05` (`Mix`, `particleSize` 0,5, `mixGain` 2, `Half`), `..._r1_mix_s10` (`Mix`, `particleSize` 1,0, `mixGain` 2, `Half`), `..._r1_mix_s10_full` (то же с `Full`). Константы и 30 кадров конечны как в Б3; Play в редакторе 5 с на каждой без ошибок и предупреждений (в том числе без «Mix requires M3DParticleMixFeature»).

## 12. Сдача

1. EditMode полностью после (ожидание: прежние падения, новых нет).
2. Коммиты логические (шейдер и биндер R1.1; тесты R1.1; сцены R1.1; шейдеры Mix; реестр и биндер; feature и проходы; Renderer asset; тесты R1.2; сцены R1.2; документы), сообщения по-английски.
3. Отчёт `DOC/last/R1-report.md`: коммиты, EditMode до и после, результат проверки формата `R16G16B16A16_SFloat`, список Renderer asset с подключённой feature, поведение с MSAA, таблица тестов и максимальные отклонения, список сцен, Play 5 с, оценка заполнения для трёх сцен Mix (из лога при `logMixStats`), `git status`. **Вердикт и причины не писать.**

**Остановка.** Сразу, если: рисование инстансов с `GraphicsBuffer` не работает в растровой команде RenderGraph; формат `R16G16B16A16_SFloat` не поддерживает блендинг на целевых платформах (записать); EditMode даёт новые падения. После сдачи, остановка; вариант C и дальнейшие ступени только по слову владельца.

## Не делать

Не менять симуляцию и ассеты предыдущих фаз; не добавлять сортировку, списки по пикселям, порог по плотности (вариант C), накопление направления, слои по командам; не менять палитру и `VfxParticleBinder`; не включать и не менять постобработку (Bloom и ACES); не запускать телефон; не пушить без слова владельца; не подбирать параметры под результат вне перечня сцен.

## Гейт сдачи

Часть A: шейдер, `EffectAsset`, биндер, тесты R1.1, три сцены. Часть B: два шейдера, реестр, feature, Renderer asset, тесты R1.2, три сцены, счётчики. Отчёт с разделами A и B; EditMode без новых падений.
