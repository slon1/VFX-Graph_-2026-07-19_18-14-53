# R4 — отчёт

Ветка `feature/r4-trail-settings` от `e8c78df` (`feature/r3-strokes`). `experiment/align-from-velocity` остаётся `d58fc64`. Телефон не запускался. `Packages/manifest.json` и `VFX Graph_.slnx` в коммиты не входили.

## Коммиты

| Хеш | Сообщение |
| --- | --- |
| `204c9c2` | Record the trail settings design and the stroke width default. |
| `7388a5e` | Add trail settings and resolve them from the effect. |
| `41a0993` | Raise the default stroke width to a quarter metre. |
| `750ad43` | Drive the trail clock and binder from a runtime override. |
| `5bf0805` | Add the trail mode controller and the debug panel. |
| `ec8a6c4` | Cover trail settings, the override clock, and the mode switch. |
| `97cf68f` | Add trail switch presets and two demo scenes. |

Коммит этого отчёта идёт следом.

Значение `strokeWidth` 0,25 в `EffectAsset` вошло в коммит настроек вместе с `ResolveTrail`. Отдельный коммит умолчания меняет биндер и тест `Defaults_AndValidators`.

## Решение по копиям

В копиях `r4_switch_s05` и `r4_switch_s10` поле `trailEnabled` выключено. Шлейф включается переопределением контроллера. После `OnDisable` контроллер снимает переопределение, и мир возвращается к выключенному ассету.

## EditMode

Явные тесты в сводку не входят. `M3D.P8.WriteMeasure` выключен.

| | Время | Всего | Прошло | Упало |
| --- | --- | --- | --- | --- |
| До кода R4 | 271,39 с | 786 | 783 | 3 |
| После R4 | 273,21 с | 797 | 794 | 3 |

Упали те же три: `Preset_MatchesTwoTeams`, `Preset_MatchesDyeInjectComposition`, `Preset_MatchesDyeInjectVcComposition`.

## Отклонения

| Проверка | Измерено |
| --- | --- |
| Разбор настроек и умолчание `strokeWidth` | 0,25 |
| Тексты проверки `ParticleTrailSettings` и префикс `trailSettings: ` | совпали |
| Переопределение до биндера: lifetime 0,7, ширина 0,4 | допуск 1e-5 |
| После `ClearTrailOverride` режим Stroke и тексель 0,125 из ассета настроек | допуск 1e-5 |
| JSON эффекта и ассета настроек после переопределения | без изменения |
| Часы при выключенном ассете: два шага, `pendingTrailDt` 0,3 | допуск 1e-5 |
| Затухание с новым `τ` 2 с за 0,1 с | 7,91e-5 при допуске 2e-3; посев 0,432128906, после шага 0,411132813 |
| Смена только времени жизни | пик 0,0888671875, до смены 0,0624084473 |
| Ширина 0,25 при текселе 0,125 | предупреждения «stroke width raised to two texels» нет |
| 30 кадров копий | 20000 точек, координаты конечны |

## Память

`GC.GetAllocatedBytesForCurrentThread` за 100 вызовов `PushTrailFrame`: без переопределения 0 байт, с переопределением 0 байт.

## Сцены

Меню `Tools/M3D/Create Trail Switch Demo Effects`. Копии `r3_stroke_s05` и `r3_stroke_s10`, симуляция та же. Пресеты `Assets/Settings/Trail/Trail_Soft.asset` и `Trail_Stroke.asset`. В каждой сцене `ParticleTrailController`, `startMode` Soft, панель включена. Обе сцены в Build Settings. `logMixStats` в файлах сцен равен 0.

| Сцена | Эффект | Размер частицы |
| --- | --- | --- |
| `Assets/Scenes/Boids_Hash_S20k_Sep_s0d-sep-ws3-w1p2_r4_switch_s05.unity` | `r4_switch_s05` | 0,5 |
| `Assets/Scenes/Boids_Hash_S20k_Sep_s0d-sep-ws3-w1p2_r4_switch_s10.unity` | `r4_switch_s10` | 1 |

## Play

Редактор, Direct3D12, GeForce GTX 1080. Окно игры в строке `M3D_PERF` первой сцены: 1113×644. На каждой сцене Play дольше 5 с. Ошибок и предупреждений нет. `Toggle()` прошёл Soft → Stroke → Soft. Soft дал `T` 512×512, Stroke дал `T` 1024×1024, возврат в Soft снова 512×512. `logMixStats` после Play остался 0.

## git status

После коммитов сцен, до коммита отчёта:

```
 M Packages/manifest.json
?? "VFX Graph_.slnx"
```
