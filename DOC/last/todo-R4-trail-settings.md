# ТЗ: R4, настройки шлейфа вне эффекта и переключатель Soft/Stroke

**Исполнитель:** Grok. **Ревью:** Claude и владелец.
**Куда положить:** `DOC/last/todo-R4-trail-settings.md`.
**Основа:** [ADR-069](../ADR/ADR-069-R4-Trail-Settings-And-Switch.md) (всё), [ADR-067](../ADR/ADR-067-R2-Particle-Trails.md), [ADR-068](../ADR/ADR-068-R3-Particle-Strokes.md), ТЗ [`todo-R3-strokes.md`](todo-R3-strokes.md) (общие правила, формат отчёта), отчёт `DOC/last/R3-report.md`, код `EffectAsset.cs`, `SimulationWorld.cs` (`PushTrailFrame`, `AdvanceTrailStep`), `PrimitiveParticleBinder.cs` (`SetTrail`), `M3DTrailUpdate.cs`, `M3DDemoTools.cs`. Общие правила ТЗ Б §0 и ТЗ R1 §0 действуют.

## Контекст (одним абзацем)

Параметры шлейфа лежат как `[SerializeField]` поля `EffectAsset`, `SimulationWorld.PushTrailFrame` читает их каждый кадр и передаёт в биндер. Нужно: вынести параметры в общий ассет настроек `ParticleTrailSettings` (с необязательной ссылкой из `EffectAsset`, существующие сцены не меняются), добавить временное переопределение шлейфа в `SimulationWorld` (в ассеты не пишется) и компонент сцены `ParticleTrailController` с переключателем `Soft`/`Stroke` (программным, без ввода с клавиатуры), пресетами и отладочной панелью. Заодно исправить значение `strokeWidth` по умолчанию в коде на 0,25 (ADR-068).

## 0. Условия

Ветка: создать `feature/r4-trail-settings` от головы `feature/r3-strokes`; не пушить без слова владельца; не коммитить в `experiment/align-from-velocity`. Показать состояние репозитория как в ТЗ Б §0.1. Файлы `VFX Graph_.slnx` и `Packages/manifest.json` не коммитить и поводом для остановки не считать; также три R1-ассета Alpha/Additive с пересериализацией градиента. Неотслеживаемые документы (`ADR-069`, этот файл и обновлённые `ADR-068`, `todo-R3-strokes.md` с `strokeWidth` 0,25) закоммитить отдельным коммитом документов в начале. Красные тесты (известные три: `Preset_MatchesTwoTeams`, `Preset_MatchesDyeInjectComposition`, `Preset_MatchesDyeInjectVcComposition`) не чинить; базовое число EditMode: 786 / 783 / 3. Телефон не запускать.

**Менять можно:** `EffectAsset.cs`, `SimulationWorld.cs` (шлейф), `PrimitiveParticleBinder.cs` (только значение по умолчанию `strokeWidth`), `M3DDemoTools.cs` (только добавление нового меню), новые классы и ассеты настроек, Build Settings, тесты.

**Не менять:** `M3DTrailUpdate.cs`, шейдеры, `ParticleMixRegistry`, симуляцию, режимы `Alpha`, `Additive`, `Mix` и поведение шлейфа при существующих настройках; существующие сцены и эффекты (кроме добавления новых).

## 1. Старт

Вывод §0.1; полный EditMode до правок.

## 2. `ParticleTrailSettings` и `TrailParams`

`ParticleTrailSettings : ScriptableObject` (меню `Create/M3D/Particle Trail Settings`): поля `trailEnabled`, `trailMode`, `trailLifetime`, `trailIntensity`, `trailSizeScale`, `trailTexelSize`, `trailSampleStride`, `trailPlaneY`, `strokeWidth` (по умолчанию 0,25), `strokeEdge`, `strokeMaxLength`; значения по умолчанию как в `EffectAsset`; те же правила проверки и тексты ошибок, что сейчас в `EffectAsset`. Структура `TrailParams` (readonly struct) с теми же полями, методы `FromSettings` и `Validate`. `EffectAsset`: необязательное поле `trailSettings`, метод `ResolveTrail()` возвращает `TrailParams` из ассета настроек, если ссылка задана, иначе из прежних полей; прежние поля и `SetTrail` остаются; `Validate` объединяет ошибки. `SimulationWorld.PushTrailFrame` и `AdvanceTrailStep` берут значения через `ResolveTrail()` (или переопределение, §3); других прямых чтений `effect.Trail*` не оставлять.

Значение `strokeWidth` по умолчанию 0,25 в `EffectAsset`, `SetTrail` (обе перегрузки) и в биндере. Тесты, которые зависели от 0,2 как умолчания, обновить без ослабления.

Два пресета в `Assets/Settings/Trail/`: `Trail_Soft` (`Soft`, `trailEnabled` true, время жизни 1,5, интенсивность 0,6, тексель 0,25, `trailSizeScale` 1) и `Trail_Stroke` (`Stroke`, `trailEnabled` true, время жизни 1,5, интенсивность 1,0, тексель 0,125, `strokeWidth` 0,25, `strokeEdge` 1,0, `strokeMaxLength` 4,0).

## 3. Переопределение в `SimulationWorld`

`SetTrailOverride(in TrailParams)` и `ClearTrailOverride()`; пока переопределение задано, `PushTrailFrame` и `AdvanceTrailStep` используют его вместо ассета; в `EffectAsset` и `ParticleTrailSettings` ничего не пишется. Переопределение не должно создавать нагрузку на сборщик мусора в кадре (проверка в тестах). Смена режима или текселя в переопределении ведёт к тому же пересозданию и очистке `T`, что и смена в ассете; смена только времени жизни, интенсивности, ширины и края очистки не вызывает. Сброс симуляции (`generation`) переопределение не снимает.

## 4. `ParticleTrailController`

`MonoBehaviour` сцены: ссылка на `SimulationWorld` (по умолчанию ищется в сцене в `Awake`), ссылки на пресеты `softPreset` и `strokePreset`, `startMode`, рабочая копия параметров как поля Inspector (`trailLifetime`, `trailIntensity`, `strokeWidth`, `strokeEdge`, `strokeMaxLength`; тексель и режим только для чтения в Inspector). Публичные методы `SetMode(TrailMode)`, `Toggle()`, `ApplyPreset(ParticleTrailSettings)`. `SetMode` и `Toggle` загружают значения пресета выбранного режима и вызывают `SetTrailOverride`; правка полей Inspector в Play (через `OnValidate`) применяется на лету. `OnEnable` применяет `startMode`; `OnDisable` вызывает `ClearTrailOverride`. Ширина штриха в рабочей копии не опускается ниже `2 · тексель` (значение поднимается без предупреждения в консоли, в панели помечается).

## 5. Панель

Чтения клавиш и зависимости от Input System нет: ручное переключение с клавиатуры не нужно. Режим задаёт `startMode` и публичные методы контроллера. Отладочная панель `OnGUI` (только `#if UNITY_EDITOR || DEVELOPMENT_BUILD`, поле `showPanel` по умолчанию true): кнопки `Soft` и `Stroke`, ползунки времени жизни, интенсивности, ширины и края (ширина с нижней границей `2 · тексель`), подпись с текущим режимом, текселем и размером `T`.

## 6. Тесты (EditMode)

1. `TrailParams` и разбор: ссылка на `ParticleTrailSettings` задана, значения берутся из неё; ссылки нет, значения из прежних полей; значения по умолчанию совпадают с прежними, кроме `strokeWidth` (0,25).
2. Проверки `ParticleTrailSettings` совпадают с проверками `EffectAsset` (каждое правило, текст ошибки).
3. Переопределение: после `SetTrailOverride` биндер при следующем кадре получает значения переопределения; после `ClearTrailOverride` значения ассета; ни `EffectAsset`, ни `ParticleTrailSettings` не изменены (сравнить сериализованные значения до и после).
4. Контроллер: `Toggle` дважды проходит `Soft` → `Stroke` → `Soft`; после каждого переключения режим в реестре `ParticleMixRegistry.DrawCall` изменился; `T` очищена при смене режима (значение 0), не очищена при смене только времени жизни.
5. Правка времени жизни на лету: следующее обновление затухает с новым `τ` (допуск 2e-3), без очистки.
6. Ширина штриха по умолчанию 0,25 при текселе 0,125 не вызывает предупреждения «stroke width raised to two texels».
7. Нет выделений памяти в кадре: `PushTrailFrame` с переопределением и без него не выделяет память (замер `GC.GetAllocatedBytesForCurrentThread` за 100 вызовов).
8. Все тесты R1, R2, R3 зелёные без правок ожиданий, кроме значений, зависящих от умолчания 0,2, которое заменено на 0,25 (три известных красных остаются).

Максимальные отклонения каждой проверки записать в отчёт.

## 7. Сцены

Меню `Tools/M3D/Create Trail Switch Demo Effects`: из ассетов `..._r3_stroke_s05` и `..._r3_stroke_s10` два ассета и две сцены (в Build Settings, симуляция не меняется): `..._r4_switch_s05`, `..._r4_switch_s10`. В каждой сцене объект с `ParticleTrailController` (пресеты `Trail_Soft` и `Trail_Stroke`, `startMode` `Soft`, панель включена); шлейф в эффекте включается переопределением, `trailEnabled` в ассете эффекта не используется. Константы и 30 кадров симуляции конечны, Play в редакторе 5 с на каждой без ошибок и предупреждений; в Play прогнать переключение `Soft` → `Stroke` → `Soft` через `Toggle()` без ошибок (запись в отчёт).

## 8. Сдача

1. Один полный EditMode после (ожидание: 786 + новые тесты, три известных красных).
2. Коммиты логические (документы; настройки и `TrailParams`; значение по умолчанию; переопределение; контроллер и панель; тесты; пресеты и сцены; отчёт), сообщения по-английски; без `manifest.json` и `slnx`.
3. Отчёт `DOC/last/R4-report.md`: коммиты, EditMode до и после, максимальные отклонения, результат замера выделений памяти, список сцен, Play 5 с, `git status`. **Вердикт и причины не писать.**

**Остановка.** Сразу, если: смена режима из переопределения во время работы приводит к ошибкам RenderGraph или утечке текстуры; контроллер нельзя подключить без правки `M3DTrailUpdate`; новые падения EditMode. После сдачи остановка; плавный переход между режимами, вывод тексела в ползунок и пересборка существующих сцен на общий ассет только по слову владельца.

## Не делать

Не добавлять чтение клавиш и зависимость от Input System; не менять `M3DTrailUpdate.cs`, шейдеры и симуляцию; не писать в `EffectAsset` и `ParticleTrailSettings` из контроллера или переопределения; не мигрировать существующие сцены на общий ассет; не добавлять вторую текстуру шлейфа; не запускать телефон; не пушить без слова владельца.

## Гейт сдачи

`ParticleTrailSettings`, `TrailParams`, `ResolveTrail`; два пресета; переопределение в `SimulationWorld`; контроллер и панель; тесты; две сцены; отчёт; EditMode без новых падений.
