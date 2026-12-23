# G1a — отчёт

Ветка `feature/ink-tide`. HEAD `ac5f4c7`. `Packages/manifest.json` и `VFX Graph_.slnx` не коммитились. Пуша не было. Коммитов G1a нет.

**Закрытие:** 2026-12-23, решение владельца. Результаты записаны в [ADR-070](../ADR/ADR-070-G1a-Stroke-Current-And-Gesture.md) §7. Этот отчёт вердикт не содержит.

## 1. Коммиты

Этапы 1–5 и правки ревью лежат в рабочем дереве. Первая сборка телефона: штамп APK `build=ac5f4c7`, `dirty=1`, `dirtyhash=96f165e9`, `lastUpdateTime=2026-12-23 04:45:00`. Повтор Play после правок: `lastUpdateTime=2026-12-23 18:10:26`, рабочее дерево `dirtyhash=49fe5d24`.

| Хеш | Сообщение |
| --- | --- |
| `ac5f4c7` | Include mix and trail shaders in the player so trail captures can run on device. |

## 2. EditMode

| | Всего | Прошло | Упало |
| --- | ---: | ---: | ---: |
| До G1a | 806 | 803 | 3 |
| После этапов 1–5 | 819 | 816 | 3 |
| После этапа 6 | 819 | 816 | 3 |
| После правок ревью | 820 | 817 | 3 |

Красные те же: `Preset_MatchesTwoTeams`, `Preset_MatchesDyeInjectComposition`, `Preset_MatchesDyeInjectVcComposition`.

Добавлены 13 тестов: 7 пасса, 4 мира, 1 жеста, 1 обычный зонд. После правок ревью добавлен тест пропуска второй петли. Матрица `[Explicit]` в полный прогон не входила; CSV и MD уже записаны.

## 3. Максимальное отклонение тестов пасса

Поле 256 × 128, 128 × 64 м.

| Тест | Величина | Максимум | Допуск |
| --- | --- | ---: | ---: |
| 1. Прямая 1 vs 4 отрезка | max Δ поля | 0 | 3e-3 |
| 1. Прямая 1 vs 16 отрезков | max Δ поля | 0 | 3e-3 |
| 1. 16 отрезков по кадрам | max Δ поля | 9.78e-4 | 3e-3 |
| 2. Формула, weight 1 | max Δ к CPU double | 6.76e-4 | 3e-3 |
| 2. Формула, weight 0.5 | max Δ к CPU double | 3.38e-4 | 3e-3 |
| 3. Сила на оси | min длина | 1 | ≥ 0.95 |
| 3. Длина поля | max длина | 0.9807 | ≤ 1.001 |
| 3. Дальше R | ненулевых текселей | 0 | ровно 0 |
| 4. Направление на оси | угол | 0° | ≤ 1° |
| 4. Наклон на 0.5R, обе стороны | угол | 21.801°, ошибка 0° | ≤ 1° от `atan(0.5·Pull)` |
| 5. Встречный штрих | длина на оси / угол | 0.963 / 0° | ≥ 0.9 / ≤ 1° |
| 6. Ноль отрезков | max Δ поля | 5.46e-5 | 1e-4 |
| 6. Отрезок нулевой длины | max Δ поля | 5.46e-5 | 3e-3 |
| 7. Затухание 2 с, λ 0.5 | max Δ к `exp(−1)` | 1.14e-4 | 5e-3 |

Тесты мира 8–10 и жест 11 прошли без числового допуска сверх равенств ТЗ. Очередь: 100 отрезков ушли как 64 и 36; 100 кадров без выделений. Рабочая копия сохранила JSON исходного ассета.

Обычный зонд, seed 1, r 8, 60 кадр/с: `INK_PROBE captured=1178 share3=0.856 share4=0.716`.

## 4. Матрица зонда

Папка `DOC/MEASURE/ink-tide/loop-ac5f4c7/`. Коммит на момент матрицы: `ac5f4c7`.

| Вариант | Захвачено мед/мин/макс | Доля 3 с мед/мин/макс | Доля 4 с мед/мин/макс |
| --- | --- | --- | --- |
| main60 | 1177 / 1172 / 1188 | 0.859 / 0.845 / 0.896 | 0.753 / 0.716 / 0.758 |
| main30 | 1176 / 1168 / 1186 | 0.868 / 0.854 / 0.907 | 0.755 / 0.726 / 0.781 |
| control60 | 1165 / 1162 / 1175 | 0.027 / 0.01 / 0.055 | 0.003 / 0 / 0.009 |
| control30 | 1170 / 1157 / 1175 | 0.021 / 0.009 / 0.067 | 0.003 / 0 / 0.004 |
| r5 | 999 / 995 / 1044 | 0.724 / 0.679 / 0.75 | 0.503 / 0.448 / 0.524 |
| r12 | 1235 / 1232 / 1242 | 0.899 / 0.888 / 0.936 | 0.758 / 0.717 / 0.783 |
| W3 | 1172 / 1167 / 1186 | 0.626 / 0.607 / 0.674 | 0.442 / 0.402 / 0.494 |
| W9 | 1177 / 1171 / 1188 | 0.943 / 0.928 / 0.967 | 0.861 / 0.827 / 0.879 |
| Pull0 | 1166 / 1158 / 1183 | 0.643 / 0.641 / 0.683 | 0.44 / 0.419 / 0.481 |
| Pull04 | 1175 / 1166 / 1186 | 0.754 / 0.721 / 0.777 | 0.611 / 0.561 / 0.616 |
| L03 | 1177 / 1172 / 1188 | 0.959 / 0.947 / 0.975 | 0.916 / 0.89 / 0.934 |
| L08 | 1177 / 1171 / 1188 | 0.638 / 0.605 / 0.675 | 0.355 / 0.324 / 0.373 |
| drift2 | 1175 / 1171 / 1188 | 0.872 / 0.844 / 0.894 | 0.744 / 0.705 / 0.762 |

Основной вариант: медиана через 3 с 0.859 при 60 кадр/с и 0.868 при 30 кадр/с. Параметры не подбирались.

## 5. Play в редакторе

`InkTide_G1_Play`: 19.9 с, ошибок 0, предупреждений 0. Мышью нарисована петля и сделан тап. Счётчики после проверки: штрих 1, тап 1. Лог петли: `INK_LOOP n=1 captured=108 kept=105 share=0.972 r=9.843 dt=3.051`.

`InkTide_G1_Perf`: 17.7 с, ошибок 0, предупреждений 0. Скрипт петли и `FPSDisplay` работали.

Снимки:

- `DOC/MEASURE/ink-tide/g1a-play/play_before.png` — рой до петли
- `DOC/MEASURE/ink-tide/g1a-play/play_loop.png` — петля в поле `current`
- `DOC/MEASURE/ink-tide/g1a-play/play_after.png` — через 3 с, на панели `0.972`
- `DOC/MEASURE/ink-tide/g1a-play/perf_10s.png` — Perf после 10 с

## 6. Телефон

S10 `RF8N31SLV7N`, `low_power=0`, экран логов `1520x720`, `ROTATION_270`, зарядка USB. Папка `DOC/MEASURE/ac5f4c7-96f165e9/`.

Перед пробой и перед замером в `logcat` единственная строка `E Unity`: `AssetPackManager` `ClassNotFoundException`, как в G0.5. Строк `not found` для шейдеров, `Mix requires` и `MeshCollider` нет. Мир Play: 5000 точек, 15 пассов. Мир Perf: 10000 точек, 15 пассов, камера 22,5.

| | Заряд | AP, °C | BAT, °C | SKIN, °C |
| --- | ---: | ---: | ---: | ---: |
| Перед серией `ABABAB` | 48 | 44,2 | 32,1 | 31,5 |
| После серии, перед Streamline | 46 | — | 31,9 | — |
| После всех замеров | 45 | 33,3 | 32,1 | 30,5 |

`thermal` во всех точках харнесса и в обоих захватах Streamline: 0.

### 6.1 Play

Первая сессия 04:46, лог `g1a-phone/g1a_play_owner_logcat.txt` и `g1a_play_gesture_check_logcat.txt`. Петли:

| n | captured | kept | share |
| ---: | ---: | ---: | --- |
| 1 | 1586 | 1157 | 0.73 |
| 2 | 856 | 301 | 0.352 |
| 3 | 235 | 178 | 0.757 |
| 4 | — | — | строки нет |
| 5 | 145 | 136 | 0.938 |
| 6 | 379 | 150 | 0.396 |
| 7 | 384 | 244 | 0.635 |
| 8 | 969 | 917 | 0.946 |
| 9 | 1133 | 1119 | 0.988 |
| 10 | 1087 | 888 | 0.817 |
| 11 | 683 | 464 | 0.679 |

Медиана десяти записанных долей: 0.7435. Проба жестов: `INK_GESTURE_DONE ok=16/20`. Четыре задания `want=tap` дали `got=stroke` (`i=1,2,4,5`). Строки `INK_PARAMS` в этой сессии нет.

Повтор 05:08 по просьбе владельца, лог `g1a-phone/g1a_play_owner2_logcat.txt`. Петли:

| n | captured | kept | share | r |
| ---: | ---: | ---: | --- | ---: |
| 1 | 2167 | 1548 | 0.714 | 16.157 |
| 2 | 1745 | 1269 | 0.727 | 19.38 |
| 3 | 1892 | 1165 | 0.616 | 24.668 |
| 4 | 50 | 48 | na | 10.238 |
| 5 | 533 | 522 | 0.979 | 11.84 |
| 6 | 2710 | 2618 | 0.966 | 23.522 |
| 7 | 1147 | 897 | 0.782 | 19.553 |

Медиана шести числовых долей: 0.7545. На панели последние пять числовых: 0.727, 0.616, 0.979, 0.966, 0.782, медиана 0.782.

Проба жестов, первый прогон: `INK_GESTURE_DONE ok=18/20`. `i=6 want=stroke got=tap`; `i=7 want=tap got=stroke`. Второй прогон: `INK_GESTURE_DONE ok=20/20`.

`INK_PARAMS` в сессии 05:08 нет: после пяти строк петель кнопка обрезана окном панели. Отдельный запуск 05:12, лог `g1a-phone/g1a_play_params_logcat.txt`:

`INK_PARAMS W=6 lambda=0.5 Pull=0.8 R=3 drift=0 A=0.6 cruise=6 turn=4 points=1`

Снимки: `g1a_play_owner2.png`, `g1a_play_params.png`. Выписка: `g1a_play_owner2_extract.txt`.

### 6.2 Кадр, `InkTide_G1_Perf`, `ABABAB`

`DOC/MEASURE/ac5f4c7-96f165e9/20261223-0514/`. `-ExpectBuild ac5f4c7`. `-Psize` и `-Cam` не передавались. `count=10000`, камера 22,5. Все точки `valid=1`, метка `vsync`.

| Режим | n | frameAvg медиана / мин / макс | frameP95 медиана / мин / макс | long медиана | точек |
| --- | ---: | --- | --- | ---: | ---: |
| A | 3 | 16,72 / 16,72 / 16,73 | 16,80 / 16,79 / 16,80 | 0,001 | 10000 |
| B | 3 | 16,72 / 16,71 / 16,72 | 16,80 / 16,80 / 16,81 | 0,000 | 10000 |

`gpuAvg` на vsync ценой работы не считается.

### 6.3 Streamline, режим A

`DOC/MEASURE/ac5f4c7-96f165e9/g1a-streamline/`. `gpu-metrics.ps1` на обоих захватах вышел с кодом 1 и строкой `INVALID activeMHz below 600`. Циклы на кадр записаны.

| Захват | frameAvg DONE | циклы/кадр | на 10000 | non-fragment | fragment | activeMHz |
| --- | ---: | ---: | ---: | ---: | ---: | ---: |
| A1 | 16,72 | 2101565 | 210,16 | 0,604 | 0,451 | 125,7 |
| A2 | 16,73 | 1898616 | 189,86 | 0,646 | 0,415 | 113,5 |

### 6.4 Повтор Play после правок ревью

S10, APK `lastUpdateTime=2026-12-23 18:10:26`, папка `DOC/MEASURE/ac5f4c7-49fe5d24/g1a-phone/`. Сессия 18:15, лог `g1a_play_session_logcat.txt`, выписка `g1a_play_session_extract.txt`. Экран `1520x720`, `ROTATION_270`. Мир Play: 5000 точек, 15 пассов. Единственная строка `E Unity`: `AssetPackManager`. Строк `not found` для шейдеров, `Mix requires` и `MeshCollider` нет. Замер Perf в этом повторе не запускался.

Порядок в сессии: три петли, две пробы жестов, `INK_PARAMS`, ещё две пробы жестов, затем петли. Владелец сообщил, что дважды перепутал тап и штрих.

Петли:

| n | captured | kept | share | r |
| ---: | ---: | ---: | --- | ---: |
| 1 | 3324 | 3028 | 0.911 | 18.112 |
| 2 | 3670 | 2758 | 0.751 | 18.67 |
| 3 | 375 | 368 | 0.981 | 12.203 |
| 4 | 59 | 53 | na | 12.89 |
| 5 | 615 | 139 | 0.226 | 16.338 |
| 6 | 743 | 577 | 0.777 | 25.44 |
| 7 | 168 | 164 | 0.976 | 13.835 |

Между n=5 и n=6: `INK_LOOP skip n=7 reason=busy`. `share=na` на панель не пишется. После n=7 на панели последние пять числовых долей: 0.751, 0.981, 0.226, 0.777, 0.976, медиана 0.777. Медиана шести числовых долей сессии: 0.844.

Пробы жестов: `19/20`, `20/20`, `19/20`, `20/20`. Оба промаха: `want=stroke got=tap`. Проба 1, `i=12`: `dur=0.067 move=2.045 frac=0.001`. Проба 3, `i=12`: `dur=0.091 move=0.511 frac=0`. Строк `got=none` нет.

`INK_PARAMS` в той же сессии:

`INK_PARAMS W=6 lambda=0.5 Pull=0.8 R=3 drift=0 A=0.6 cruise=6 turn=4 points=1`

Снимки: `g1a_play_retry2.png`, `g1a_play_done.png`, `g1a_play_done2.png`.

## 7. Отклонения от ADR и ТЗ

1. В тестах направления и встречного штриха линия стоит на ряде текселей `z = 0.25`: у поля 128 × 64 м нет центра текселя на `z = 0`.
2. Обычный тест зонда пишет долю в лог и проверяет только конечность и захват ≥ 300, как в ТЗ.
3. На момент сдачи отчёта ADR-070 §7 не заполнялся. После закрытия владельцем §7 заполнен.
4. В первой сессии Play нет строки `INK_LOOP n=4`.
5. На первой сборке окно панели высотой 520 после пяти строк петель обрезало кнопку `INK_PARAMS`. Строка снята отдельным запуском, пока список петель пуст.
6. На первой сборке `INK_PARAMS` снят не в той же сессии, что петли и проба жестов.
7. В повторе Play после правок владелец прогнал четыре пробы жестов вместо двух объявленных серий.
8. В повторе Play три петли записаны до проб жестов. `share=na` в список панели не входит.

## 8. git status

На момент записи отчёта, до любых коммитов G1a:

```
 M Assets/Scripts/Editor/M3DDemoTools.cs
 M Assets/Scripts/Passes/FieldPasses.cs
 M Assets/Scripts/Runtime/FieldDebugQuadsBinder.cs
 M Assets/Scripts/Runtime/SimContext.cs
 M Assets/Scripts/Runtime/SimulationWorld.cs
 M Packages/manifest.json
 M ProjectSettings/EditorBuildSettings.asset
?? Assets/InkTide.meta
?? Assets/InkTide/
?? Assets/Scripts/Passes/StrokeFieldPasses.cs
?? Assets/Scripts/Passes/StrokeFieldPasses.cs.meta
?? Assets/Shaders/GPU/Passes/StrokeFieldPasses.compute
?? Assets/Shaders/GPU/Passes/StrokeFieldPasses.compute.meta
?? Assets/Tests/Editor/InkLoopProbe.cs
?? Assets/Tests/Editor/InkLoopProbe.cs.meta
?? Assets/Tests/Editor/InkTideG1GestureTests.cs
?? Assets/Tests/Editor/InkTideG1GestureTests.cs.meta
?? Assets/Tests/Editor/InkTideG1MeterTests.cs
?? Assets/Tests/Editor/InkTideG1MeterTests.cs.meta
?? Assets/Tests/Editor/InkTideG1PassTests.cs
?? Assets/Tests/Editor/InkTideG1PassTests.cs.meta
?? Assets/Tests/Editor/InkTideG1WorldTests.cs
?? Assets/Tests/Editor/InkTideG1WorldTests.cs.meta
?? DOC/MEASURE/ac5f4c7-49fe5d24/
?? DOC/MEASURE/ac5f4c7-96f165e9/
?? DOC/MEASURE/ink-tide/
?? DOC/handoffs/
?? DOC/last/G1a-report.md
?? VFX Graph_.slnx
```
