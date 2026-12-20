# R3 — отчёт

Ветка `feature/r3-strokes` от `77ef28e` (`feature/r2-trails` после коммита документов). `experiment/align-from-velocity` остаётся `d58fc64`. Телефон не запускался. `Packages/manifest.json` и `VFX Graph_.slnx` в коммиты не входили.

## Коммиты

| Хеш | Сообщение |
| --- | --- |
| `77ef28e` | Record the trail and stroke design documents. |
| `405c088` | Pass stroke mode and width from the effect into the binder. |
| `55adffc` | Draw a max-blended capsule along the particle path. |
| `0a5b24e` | Update the trail with a stroke when the binder asks for it. |
| `9800b44` | Cover stroke shape, max blend, and the velocity buffer. |
| `22eaa9c` | Add the three particle stroke demo scenes. |

Коммит этого отчёта идёт следом.

## Состояние до правок

```
feature/r3-strokes
77ef28e21d58c4c4c018a911f61bfd73094c5c85
d58fc64a0a84ddc53545bf3a0bcded0efa5e4fc9
```

После отката владельца в рабочем дереве оставались только `Packages/manifest.json` и `VFX Graph_.slnx`.

## EditMode

Явные тесты в сводку не входят. `M3D.P8.WriteMeasure` выключен.

| | Время | Всего | Прошло | Упало |
| --- | --- | --- | --- | --- |
| До кода R3 | 280,2 с | 770 | 767 | 3 |
| После R3 | 348,97 с | 786 | 783 | 3 |

Упали те же три: `Preset_MatchesTwoTeams`, `Preset_MatchesDyeInjectComposition`, `Preset_MatchesDyeInjectVcComposition`.

## BlendOp Max

Цель `R16G16B16A16_SFloat`, `BlendOp Max`, `Blend One One`. Посев `(0.2, 0.8, 0.1, 0.4)`, поверх `(0.5, 0.3, 0.9, 0.2)`.

| Канал | Прочитано | Ожидание max | Отклонение |
| --- | --- | --- | --- |
| r | 0.5 | 0.5 | 0 |
| g | 0.799804688 | 0.8 | 0.000195312 |
| b | 0.899902344 | 0.9 | 0.000097656 |
| a | 0.399902344 | 0.4 | 0.000097656 |

## Скорость в биндере

`PrimitiveParticleBinder.Initialize` берёт `BuiltinAttributes.Velocity` через `ParticleSet.TryGet` и хранит буфер в `velocitiesBuffer`. `Execute` кладёт этот буфер в `_Velocities`, если атрибут есть. `ParticleMixRegistry.DrawCall.Props` — тот же `MaterialPropertyBlock`. Проверка: буфер биндера совпадает с `particles.Get(BuiltinAttributes.Velocity)`, блок свойств совпадает с блоком в `TryCopyDraw`.

## Максимальные отклонения

| Проверка | Максимум |
| --- | --- |
| Круг: центр, допуск 0.02 | 0, покрытие 1 |
| Круг: за `h + e`, допуск 0.02 | 0 |
| Край круга около `e` = 0.125 | ширина 0.15625, отклонение 0.03125 |
| Длина вдоль пути, покрытие | 1, порог 0.95 |
| Длина за концами | 0 |
| Измеренная длина `L + 2h`, допуск 1 тексель | 0.125 м |
| Направление +X и +Z | голова в `p`, покрытие 1; центр масс на 4 текселя против скорости |
| Красный и синий, покомпонентный максимум | `(0.999023438, 0, 1)`, каналы ≤ 1 |
| Пять повторных обновлений | 0 |
| Затухание без нового вклада, допуск 2e-3 | 0.000371 |
| 60 и 30 кадр/с, голова и хвост, допуск 5% | голова 0, хвост 0.04637 |
| Шаг длиннее 4 текселей | минимальное покрытие 1 |
| Пропущенный шаг, `v·dtSum` | 0.075 м |
| Потолок `strokeMaxLength` 1.5 м | 0.125 м |
| `dt = 0` | текстура в допуске 2e-3, проход не записан |
| Смена `generation` | старый тексель очищен |
| Смена `trailMode` | старый тексель 0 |
| Край мира | дальний тексель 0, NaN и Inf нет |
| Разрешение, центр масс, допуск 1.5 пикселя | 0.856 |
| Разрешение, ширина границы | 2 пикселя |
| Stroke без `trailEnabled` | текстуры нет, проход не записан |

Камера положения: `(0, 40, 0)`, поворот 90° вокруг X, ортографическая, плоскость XZ.

## Сцены

Меню `Tools/M3D/Create Particle Stroke Demo Effects`. Копии `r2_trail_s05` и `r2_trail_s10`, симуляция та же. `trailMode` Stroke, тексель 0.125, `strokeWidth` 0.25, `strokeEdge` 1, `strokeMaxLength` 4, `trailIntensity` 1, `mixGain` 3. `r3_stroke_s05` и `r3_stroke_s10`: lifetime 1.5 с. `r3_stroke_s10_long`: 4.0 с. Все три в Build Settings. `logMixStats` в файлах сцен равен 0.

`T` у всех трёх: 1024×1024.

Play в редакторе, Direct3D12, GeForce GTX 1080. Окно игры в строке `M3D_PERF` первой сцены: 1113×520. Накопление 445×208. Ошибок и предупреждений нет.

| Сцена | Overdraw | Шлейф |
| --- | --- | --- |
| `r3_stroke_s05` | 0.1383 | 1024×1024, 20000, Stroke |
| `r3_stroke_s10` | 0.5532 | 1024×1024, 20000, Stroke |
| `r3_stroke_s10_long` | 0.5532 | 1024×1024, 20000, Stroke |

Константы сцен и 30 кадров симуляции конечны.

## git status

После коммитов сцен, до коммита отчёта:

```
 M Packages/manifest.json
?? "VFX Graph_.slnx"
```
