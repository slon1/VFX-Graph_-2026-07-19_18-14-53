# R2 — отчёт

Ветка `feature/r2-trails` от `8127851` (`feature/r1-particle-mix`). `experiment/align-from-velocity` остаётся `d58fc64`. Телефон не запускался. `Packages/manifest.json` и `VFX Graph_.slnx` в коммиты не входили.

## Коммиты

| Хеш | Сообщение |
| --- | --- |
| `af3d5ba` | Prove a persistent RGBA16F target keeps its value across frames. |
| `900cfbb` | Pass the summed trail step from the simulation into the binder. |
| `9013ef0` | Decay and splat the trail in world space. |
| `deecd3c` | Update one persistent trail texture per simulation step. |
| `405b60c` | Add the trail where the view ray meets the world plane. |
| `f1ccb4a` | Cover trail decay, step gating, and the top-down mapping. |
| `faf14c4` | Add the three particle trail demo scenes. |

Коммит этого отчёта идёт следом.

## Состояние до правок

```
feature/r1-particle-mix
81278519f2d587d2e91189e6f9f098277057a86f
d58fc64a0a84ddc53545bf3a0bcded0efa5e4fc9
```

В рабочем дереве уже лежали шесть эффектов R1, `Packages/manifest.json`, ADR-067, оба todo и `VFX Graph_.slnx`.

## EditMode

Явные тесты в сводку не входят. `M3D.P8.WriteMeasure` выключен.

| | Время | Всего | Прошло | Упало |
| --- | --- | --- | --- | --- |
| До кода R2 | 259,92 с | 752 | 749 | 3 |
| После R2 | 252,0 с | 770 | 767 | 3 |

Упали те же три: `Preset_MatchesTwoTeams`, `Preset_MatchesDyeInjectComposition`, `Preset_MatchesDyeInjectVcComposition`.

## Прототип

Постоянная `RTHandle` `R16G16B16A16_SFloat` импортируется в RenderGraph с `clearOnFirstUse = false` и `discardOnLastUse = false`. Посев `(0.5, 0.25, 0.125, 1)`, затем два кадра `Blend Zero SrcColor` с коэффициентом `0.5`.

| Кадр | Прочитано | Ожидание | Отклонение |
| --- | --- | --- | --- |
| посев | 0.5, 0.25, 0.125, 1 | то же | 0 |
| первое умножение | 0.25, 0.125, 0.0625, 0.5 | то же | 0 |
| второе умножение | 0.125, 0.0625, 0.03125, 0.25 | то же | 0 |

## Границы мира

Берутся из первого включённого `BoxBounds` (`TrailBounds`). У трёх скопированных эффектов центр `(0, 0, 0)`, экстент `(64, 0, 64)`. Плоскость XZ: по Y экстент нулевой, `trailPlaneY` = 0. Полная ширина 128 м. При текселе 0.25 м сторона `T` = 512. Потолок 2048 не достигнут, предупреждения о подъёме текселя не было.

## Максимальные отклонения

| Проверка | Максимум |
| --- | --- |
| Затухание `v·exp(−dt/τ)`, допуск 2e-3 | 0.000371 |
| `dt = 0`, текстура и число проходов | в допуске 2e-3, проход не записан |
| 60 и 30 кадр/с, 3 с, τ 0.5 с | относительное 0.0110 |
| То же значение и вес частицы | относительное 0.0220 |
| Центр масс в `T`, камера сверху | 0 текселей, `(4, 12)` |
| Центр масс разрешения с шлейфом и без | 0 пикселей |
| Путь головы к хвосту | 0.0635, 0.0947, 0.1414, 0.2109, назад не убывает |
| Смена текселя 0.25 → 0.5 | сторона 16 → 8, дальний тексель после очистки < 0.02 |
| Пауза, четыре кадра `dt = 0` | в допуске 2e-3, проход не записан |
| Alpha и Additive при `trailEnabled` | текстуры нет, одно предупреждение `trails require Mix` |
| Шлейф выключен | `TrailUpdate` не записан |
| Два биндера | одна текстура, одно `trail supports one binder per camera` |
| Две камеры, один `stepIndex` | разница центра 0, один проход; новый шаг пишет второй |
| Пропуск, `exp(−0.3/0.5)` | 0.000692 |
| Неподвижная после пропуска, 5% | относительное 0.0181 |
| Подтверждение шага, смена поколения, выключение и повторное включение | сумма обнуляется; после повторного включения в сумме только новый `dt` 0.05 |
| Только `trailSizeScale` | тексель 0.3684 → 0.3557 при `exp(−0.04) = 0.9608`, отношение 0.9656 |
| Смена `generation` | дальний тексель < 0.02 |
| Камера параллельно плоскости | максимум канала 0, NaN и Inf нет |
| Край мира | NaN и Inf в `T` и в кадре нет |

Камера положения: `(0, 40, 0)`, поворот 90° вокруг X, ортографическая, плоскость XZ. Камера вдоль Z шлейф в разрешение не добавляет.

## Сцены

Меню `Tools/M3D/Create Particle Trail Demo Effects`. Копии `r1_mix_s05` и `r1_mix_s10`, `particleMinPixelSize` 2, симуляция та же. `r2_trail_s05` и `r2_trail_s10`: lifetime 1.5 с. `r2_trail_s10_long`: 4.0 с. Остальные параметры шлейфа по умолчанию. Все три в Build Settings. `logMixStats` в файлах сцен равен 0.

`T` у всех трёх: 512×512.

Play в редакторе, Direct3D12, GeForce GTX 1080. Окно игры в строке `M3D_PERF`: 985×392. Ошибок и предупреждений нет.

| Сцена | Накопление | Overdraw | Шлейф |
| --- | --- | --- | --- |
| `r2_trail_s05` | 394×156 | 0.1171 | 512×512, 20000 |
| `r2_trail_s10` | 394×156 | 0.4686 | 512×512, 20000 |
| `r2_trail_s10_long` | 394×156 | 0.4686 | 512×512, 20000 |

Константы сцен и 30 кадров симуляции конечны.

## git status

После коммитов сцен, до коммита отчёта:

```
 M Assets/Effects/Boids_hash_S20k_sep_s0d-sep-ws3-w1p2_r1_add.asset
 M Assets/Effects/Boids_hash_S20k_sep_s0d-sep-ws3-w1p2_r1_alpha_soft.asset
 M Assets/Effects/Boids_hash_S20k_sep_s0d-sep-ws3-w1p2_r1_s025.asset
 M Packages/manifest.json
?? DOC/ADR/ADR-067-R2-Particle-Trails.md
?? DOC/last/todo-R1-fix.md
?? DOC/last/todo-R2-trails.md
?? "VFX Graph_.slnx"
```

Три эффекта Alpha и Additive в этом проходе не менялись. Три mix-эффекта R1 в индекс не входили.
