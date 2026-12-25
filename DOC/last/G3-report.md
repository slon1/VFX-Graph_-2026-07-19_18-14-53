# G3 — черновик отчёта

Ветка `feature/ink-tide`. HEAD принятого G2 — `b81c27f`. Правки G3 лежат в рабочем дереве. Коммита G3 нет. Пуша нет. APK и телефон не запускались. `Packages/manifest.json` и `VFX Graph_.slnx` вне коммита. Вердикт оставляет архитектор.

## 1. База

До правок G3: HEAD `b81c27f`, полный EditMode **851 / 848 / 3**. Красные те же: `Preset_MatchesTwoTeams`, `Preset_MatchesDyeInjectComposition`, `Preset_MatchesDyeInjectVcComposition`. Приёмка G2 — [ADR-072, раздел «Результат»](../ADR/ADR-072-G2-Fire-And-Particle-Pool.md#результат).

После первой сдачи G3: полный EditMode **859 / 856 / 3**. Новых красных нет. Добавлены 8 тестов `InkTideG3Tests`. `InkTideG2Tests` — 14 из 14.

После фикса финиша партии полный EditMode **860 / 857 / 3**. Новых красных нет. `InkTideG3Tests` — 9 из 9, включая `Match_StaleSnapshotKeepsOneHp_FinalStepZeroIsDefeat`. `InkTideG2Tests` — 14 из 14.

## 2. Сцены и запуск

| Сцена | Назначение |
| --- | --- |
| `Assets/InkTide/Scenes/InkTide_G3_Play.unity` | партия, пустой старт, HUD |
| `Assets/InkTide/Scenes/InkTide_G3_Perf.unity` | нагрузка: полный пул, штрих, огонь, пополнение, маяк |

Обе в Build Settings. Арена 128 × 64 м, камера 22,5, 10 000 слотов. Притяжение `(0, 0)`, вес 0,6, радиус 80 м, край 0,25. Сцены G2 сохранены.

Запуск Play: открыть `InkTide_G3_Play`. До «Начать» шаги стоят. Параметры: `-inkG3AutoStart`, `-inkG3Bonus 0|1`, `-inkG3MatchSeconds <секунды>`.

Парное сравнение на той же сцене: `-inkG3Pair <индекс> -inkG3Branch prepared|direct -inkG3Bonus 0|1`. Горизонт `[0, 16)`. По пробному прогону первой волны зафиксированы: петля с 4,2 с за 1 с, центр `(-26, 0)`, радиус 8 м, тап на 5,9 с в `(-18, 0)`; прямые тапы с 1,2 с каждые 0,8 с по пути центроида. На замере пара держит шаги до горизонта, даже если здоровье маяка уже 0.

Perf: открыть `InkTide_G3_Perf`. Seed пополнений — номер пополнения с 1. База seed `1`. Нагрузка не закрывает партию при нуле здоровья маяка.

## 3. Правила партии

Старт: 0 живых и 10 000 мёртвых (`teamId = 7`). Волны по 500 на 1, 16, …, 286 с. Первая слева, далее стороны чередуются. Seed волны равен её номеру 1–20. Диски выбранной стороны, `DiskCount = 2`. Фактический спавн — `min(счётчик GPU, размер запроса)`: счётчик считает все мёртвые слоты, которые прошли ядро, а не только принятые.

Чернила: потолок 100, восстановление 5/с, штрих 0,5/м, огонь 15, кулдаун 0,75 с. Маяк: 100 здоровья, радиус 3 м, слот 8. Огни остаются в восьми слотах и идут в шаг раньше маяка.

Финиш: при остановке мира фиксируется `SimulationStep`. Исход «Победа» или «Поражение» объявляется только после успешного чтения счётчиков, которое покрывает этот шаг. Более ранний снимок может списать попадания и не закрывает партию.

## 4. Проверки в редакторе

Пауза до старта: шаг 0, время 0, живых 0, чернила 100, здоровье 100. После старта первая волна слева на 1 с, фактический спавн 500, курс внутрь по X. Правая волна по расписанию на 16 с (`side=R seed=2`) и отдельный правый запрос тоже идут к маяку. Попадание в маяк уменьшает здоровье один раз; подтверждённый ноль останавливает шаги и пишет «Поражение». «Играть снова» начинает новую партию с тем же рядом seed.

Огонь по живой волне дал вспышку 30 и всего 40 убийств, списание 15. Повторный тап до кулдауна получает «Огонь перезаряжается». Отрезок 4 м списал 2 чернила. Переполнение очереди списание не делает.

Без штрихов первая волна доходит до маяка примерно за 9–10 с и снимает все 100 здоровья. Это наблюдение для калибровки, параметры стартовые не менялись.

Имитация указателя не нажала кнопку «Начать»: IMGUI не получил событие. Старт и повтор проверялись вызовом `BeginMatch` / `PlayAgain`. Кнопки на экране видны.

Сценарии для телефона, прогнанные в редакторе на `InkTide_G3_Play`:

- Победа: `MatchSeconds = 2`, без действий игрока. `INK_G3 result Победа hp=100 ink=100 stroke=0 fire=0 bonus=0 step=162 final=162`. Кадр: `DOC/last/g3-editor-victory.png`.
- Поражение: полные 300 с, без действий. Первая волна сняла здоровье к `t ≈ 9,9`. `INK_G3 result Поражение hp=0 ink=100 stroke=0 fire=0 bonus=0 step=1155 final=1155`. Кадр: `DOC/last/g3-editor-defeat.png`.
- Повтор: `PlayAgain` после поражения. Новая партия: здоровье 100, чернила 100, время 0, живых 0, поколение мира 3. Первая волна снова `seed=1`, фактический спавн 500. Кадр: `DOC/last/g3-editor-rematch.png`.

Пробный прогон первой волны без действий, центроид живых:

| t, с | центроид X | живых |
| --- | --- | --- |
| 2,05 | −49,76 | 500 |
| 4,06 | −38,09 | 500 |
| 6,05 | −26,38 | 500 |
| 8,05 | −14,63 | 500 |
| 9,05 | −8,74 | 500 |

Завершённые пары, бонус выключен, горизонт 16 с:

| Ветка | принято | отклонено | убийства | маяк | HP | штрих | огонь | бонус | шаг |
| --- | --- | --- | --- | --- | --- | --- | --- | --- | --- |
| prepared | 1 | 0 | 134 | 338 | 0 | 25,092 | 15 | 0 | 1916 |
| direct | 11 | 8 | 127 | 63 | 37 | 0 | 165 | 0 | 1797 |

Логи: `INK_G3_PAIR done pair=0 branch=prepared bonus=0 accepted=1 rejected=0 kills=134 beacon=338 hp=0 ink=100 step=1916` и `INK_G3_PAIR done pair=0 branch=direct bonus=0 accepted=11 rejected=8 kills=127 beacon=63 hp=37 ink=9,005 step=1797`. Кадры: `DOC/last/g3-editor-pair-prepared.png`, `DOC/last/g3-editor-pair-direct.png`.

Окно Perf на `InkTide_G3_Perf`: `INK_G3_PERF cycle=3 live=9766 fireShare=0,63 beacon=6352 refill=2`, `INK_FIRE slot=0 flash=170 total=170`, `INK_G3_PERF refill live=4001 need=5999 seed=2 queued=1`. Позже `cycle=9 live=9516 fireShare=0,619 beacon=15814 refill=8` и `refill live=8879 need=1121 seed=8 queued=1`. Кадр с краской, огнём и роем: `DOC/last/g3-editor-perf.png`.

## 5. S10

Устройство: Galaxy S10 `RF8N31SLV7N`, `low_power=0`, экран логов `1520×720`, Vulkan / Mali-G76. Сырые данные: [`DOC/MEASURE/b81c27f-00d5d5da/`](../MEASURE/b81c27f-00d5d5da/) (`apk-stamp.txt`, `g3-phone/`, `g3-perf/`). Серия пар: скрипт [`Tools/s10/run-g3-pair-batch.ps1`](../Tools/s10/run-g3-pair-batch.ps1), сводка [`pair-metrics-summary.txt`](../MEASURE/b81c27f-00d5d5da/g3-phone/pair/pair-metrics-summary.txt).

### APK

| Поле | Значение |
| --- | --- |
| Файл | `Build/mk_gameG3.apk` |
| SHA256 | `8367CAE5C4692F9DBE120FE3157D87E3EAA525DA37E4335AD03A6B8CD45D67EE` |
| Штамп в логе | `build=b81c27f` `dirty=1` `dirtyhash=00d5d5da` |
| `devbuild` в `M3D_PERF_INFO` | `0` (release-сборка; harness `run-series.ps1` помечает точки **invalid**, числа frame ниже — из логов `M3D_PERF phase=DONE`) |
| Установка | `2026-12-24 22:00:40` |

Команда Play без автозамера:

```text
adb -s RF8N31SLV7N shell am start -n com.slonInc.vfx/com.unity3d.player.UnityPlayerGameActivity -e unity "-m3d_scene InkTide_G3_Play"
```

Пары:

```text
adb ... -e unity "-m3d_scene InkTide_G3_Play -inkG3Pair <0..4> -inkG3Branch prepared|direct -inkG3Bonus 0|1"
```

Автопоражение (UI / `PlayAgain`, не замена ручной партии):

```text
adb ... -e unity "-m3d_scene InkTide_G3_Play -inkG3AutoStart -inkG3Bonus 0"
```

### §3.1 Задержка огня (gate)

Артефакты: `g3-phone/fire-delay/` (`fire-delay-logcat3.txt`, `fire-delay.mp4`).

Пример 1 (ручной сценарий после «Начать», тап по рою):

| Событие | t, с | step |
| --- | --- | --- |
| `INK_FIRE place` | 10,854 | 325 |
| `INK_FIRE burn_start` | 11,122 | 333 |
| `INK_FIRE readback` flash=22 | 11,122… | 337 (readback) |
| `INK_FIRE burn_end` | 12,626 | 375 |

Δt(place→burn_start) ≈ **0,27 с**, Δstep = **8** (≈0,27 с при 30 Гц симуляции, в допуске ±1 шага от ожидаемой задержки). Длительность burn_start→burn_end ≈ **1,50 с**. Повторный тап в том же логе — те же порядки величин.

Пример 2 (пара `prepared`, автотап 5,9 с): place step=351 t=5,907 → burn_start step=369 t=6,207 (Δstep=18, Δt≈0,30 с) → burn_end t=7,712 (≈1,51 с). Readback в этом прогоне дал `flash=0`, убийства пошли после финального readback (критерий §3 — опора на `burn_start`); зачёт gate — по шагу/t, не по readback.

**Итог gate:** пройден, серия §3 продолжена.

### §3.1.1 Исчезновение частиц до вспышки (Development APK, 2026-12-25)

Сценарий: `InkTide_G3_Play`, `-inkG3Bonus 0`, ручное «Начать», один тап по плотной части волны 1 вдали от маяка. Preflight + штамп: [`g3-phone/fire-visual-diag/stamp.txt`](../MEASURE/b81c27f-00d5d5da/g3-phone/fire-visual-diag/stamp.txt) (`devbuild=1`, `build=b81c27f`, `dirtyhash=1628cf2b`).

| Артефакт | Путь |
| --- | --- |
| Logcat | [`fire-visual-logcat.txt`](../MEASURE/b81c27f-00d5d5da/g3-phone/fire-visual-diag/fire-visual-logcat.txt) |
| Видео | [`fire-visual.mp4`](../MEASURE/b81c27f-00d5d5da/g3-phone/fire-visual-diag/fire-visual.mp4) |
| Разбор | [`fire-visual-analysis.txt`](../MEASURE/b81c27f-00d5d5da/g3-phone/fire-visual-diag/fire-visual-analysis.txt) |

Лог (`slot=0`, позиция `x=-22,822 z=6,559`):

| Событие | t, с | step |
| --- | --- | --- |
| `INK_FIRE place` | 6,837 | 400 |
| `INK_FIRE burn_start` | 7,121 | 416 |
| `INK_FIRE readback` flash=151 | — | 420 |
| `INK_FIRE burn_end` | 8,625 | 499 |

Δt(place→burn_start)=**0,284 с**, Δstep=**16** (в допуске 0,3 с ±1 шаг). **flash=151** на readback сразу после `burn_start` (для задержки readback не использовался).

**Вердикт: урон начинается на вспышке.** На видео (~9,75 с от начала записи) виден только **заряд** (голубой круг), частицы в рое остаются синими; на ~9,95–10,05 с **оранжевая вспышка** и обесцвечивание/пропажение в зоне совпадают по кадру с началом горения в логе. Счётчик «убийства» на кадрах вспышки ещё **0** (отставание HUD); опора — `burn_start` и `flash=151` в logcat. Отдельного исчезновения роя **до** вспышки не видно.

### §3.2 Ручной Play (владелец)

Чеклист на устройстве (ощущения и полная 5-мин партия — владелец):

- Штрих 0,5/м, огонь 15, кулдаун 0,75 с; чернила восстанавливаются.
- Волны по расписанию, петля боя, победа / поражение / «Играть снова», seed волны.
- Кнопка «Начать» снимает паузу; замер кадров **только** после «Начать» (`FPSDisplay.holdUntilMatchStart`).

Контроль автопоражения: `g3-phone/play-autodefeat/autodefeat.txt` — `INK_G3 result Поражение` на step≈590 (~12,8 с wall при `phase=DONE`), не 300 с. Сегменты замера с «Начать»:

| Интервал, с | frames | frameAvg, мс | frameP95, мс |
| --- | --- | --- | --- |
| 0–60 | 593 | 21,64 | 16,80 |
| 60–180 | 0 | — | — |
| 180–300 | 0 | — | — |

Полный 300-с замер кадров партии — отдельный ручной прогон владельца + `adb pull` `m3d_perf.csv`.

### §3.3 Парное сравнение (20 прогонов)

Порядок: `bonus` 0, затем 1; пары 0…4; в паре `prepared`, затем `direct`. Горизонт 16 с. Строки `INK_G3_PAIR metrics` во всех 20 файлах `g3-phone/pair/pair{N}_{branch}_b{bonus}.txt`.

**bonus=0**

| pair | ветка | stroke | fire | bonusInk | flashKills | kills | beacon | hp | ink |
| --- | --- | --- | --- | --- | --- | --- | --- | --- | --- |
| 0 | prepared | 25,092 | 15 | 0 | 0 | 139 | 336 | 0 | 100 |
| 0 | direct | 0 | 165 | 0 | 103 | 124 | 76 | 24 | 8 956 |
| 1 | prepared | 25,092 | 15 | 0 | 0 | 154 | 318 | 0 | 100 |
| 1 | direct | 0 | 165 | 0 | 96 | 123 | 79 | 21 | 8 960 |
| 2 | prepared | 25,092 | 15 | 0 | 0 | 145 | 333 | 0 | 100 |
| 2 | direct | 0 | 165 | 0 | 96 | 123 | 76 | 24 | 8 959 |
| 3 | prepared | 25,092 | 15 | 0 | 0 | 152 | 315 | 0 | 100 |
| 3 | direct | 0 | 165 | 0 | 105 | 127 | 75 | 25 | 8 962 |
| 4 | prepared | 25,092 | 15 | 0 | 0 | 149 | 329 | 0 | 100 |
| 4 | direct | 0 | 165 | 0 | 106 | 128 | 79 | 21 | 8 960 |

**bonus=1**

| pair | ветка | stroke | fire | bonusInk | flashKills | kills | beacon | hp | ink |
| --- | --- | --- | --- | --- | --- | --- | --- | --- | --- |
| 0 | prepared | 25,092 | 15 | 0 | 0 | 151 | 322 | 0 | 100 |
| 0 | direct | 0 | 165 | 1 | 102 | 128 | 73 | 27 | 9 961 |
| 1 | prepared | 25,092 | 15 | 0 | 0 | 143 | 333 | 0 | 100 |
| 1 | direct | 0 | 165 | 1 | 103 | 125 | 88 | 12 | 9 966 |
| 2 | prepared | 25,092 | 15 | 0 | 0 | 148 | 328 | 0 | 100 |
| 2 | direct | 0 | 165 | 1 | 98 | 123 | 74 | 26 | 9 953 |
| 3 | prepared | 25,092 | 15 | 0 | 0 | 142 | 327 | 0 | 100 |
| 3 | direct | 0 | 165 | 1 | 98 | 119 | 80 | 20 | 9 956 |
| 4 | prepared | 25,092 | 15 | 0 | 0 | 150 | 326 | 0 | 100 |
| 4 | direct | 0 | 165 | 0 | 107 | 132 | 71 | 29 | 8 958 |

Качественно совпадает с редактором (§4): prepared снимает маяк, direct оставляет HP и тратит чернила на серию огней.

### §3.4 Play-кадры и бюджет Perf (режим A)

**Perf** `InkTide_G3_Perf`, 10 000 точек, прогрев 60 с + замер 25 с, режим A (`force=1` `render=1`). Логи: `g3-perf/G3A{1..3}-720.txt` (ручной добор после остановки harness на `devbuild=0`).

| Точка | frameAvg, мс | frameP95, мс | лимит 33,3 мс |
| --- | --- | --- | --- |
| G3A1 | 16,71 | 16,80 | ок |
| G3A2 | 16,72 | 16,81 | ок |
| G3A3 | 16,72 | 16,80 | ок |

В логах Perf присутствуют `INK_G3_PERF` / `INK_FIRE` / refill (см. `G3A2-raw.log`).

**Streamline — зачётные точки (Development APK, 2026-12-25)**  
Preflight: [`verified-dev-preflight.txt`](../MEASURE/b81c27f-00d5d5da/g3-perf/verified-dev-preflight.txt). Штамп в захвате: `build=b81c27f` `dirtyhash=1628cf2b` `devbuild=1` `scene=InkTide_G3_Perf` `res=1520x720`. APK `lastUpdateTime=2026-12-25 00:32:32`. Режим A, окно CSV **60–85 с**, 10 000 слотов, камера 22,5.

| Точка | APC raw | frameAvg (DONE) | GPU циклы/кадр | activeMHz | Лимит 15,8 М | Лимит 33,3 мс |
| --- | --- | --- | --- | --- | --- | --- |
| **A1 VerifiedDev** | ~20,8 МБ | **16,72** | **2 781 504** | **166,4** (`INVALID <600`) | **ок** | **ок** (~60 FPS) |
| **A2 VerifiedDev** | ~21,1 МБ | **16,72** | **2 763 997** | **165,3** (`INVALID <600`) | **ок** | **ок** |

Артефакты A1: лог [`Capture_G3_Perf_A1_VerifiedDev-log.txt`](../MEASURE/b81c27f-00d5d5da/g3-perf/Capture_G3_Perf_A1_VerifiedDev-log.txt), CSV [`Capture_G3_Perf_A1_VerifiedDev.csv`](../MEASURE/b81c27f-00d5d5da/g3-perf/Capture_G3_Perf_A1_VerifiedDev.csv), метрики [`Capture_G3_Perf_A1_VerifiedDev-gpu-metrics.csv`](../MEASURE/b81c27f-00d5d5da/g3-perf/Capture_G3_Perf_A1_VerifiedDev-gpu-metrics.csv), CLI [`Capture_G3_Perf_A1_VerifiedDev-capture-cli.log`](../MEASURE/b81c27f-00d5d5da/g3-perf/Capture_G3_Perf_A1_VerifiedDev-capture-cli.log). Нагрузка в окне: [`Capture_G3_Perf_A1_VerifiedDev-load-window.txt`](../MEASURE/b81c27f-00d5d5da/g3-perf/Capture_G3_Perf_A1_VerifiedDev-load-window.txt) (`INK_FIRE` flash>0, `INK_G3 beacon`, refill, live≈9,4–9,5k).

Артефакты A2: лог [`Capture_G3_Perf_A2_VerifiedDev-log.txt`](../MEASURE/b81c27f-00d5d5da/g3-perf/Capture_G3_Perf_A2_VerifiedDev-log.txt), CSV [`Capture_G3_Perf_A2_VerifiedDev.csv`](../MEASURE/b81c27f-00d5d5da/g3-perf/Capture_G3_Perf_A2_VerifiedDev.csv), метрики [`Capture_G3_Perf_A2_VerifiedDev-gpu-metrics.csv`](../MEASURE/b81c27f-00d5d5da/g3-perf/Capture_G3_Perf_A2_VerifiedDev-gpu-metrics.csv), CLI [`Capture_G3_Perf_A2_VerifiedDev-capture-cli.log`](../MEASURE/b81c27f-00d5d5da/g3-perf/Capture_G3_Perf_A2_VerifiedDev-capture-cli.log).

**Итог GPU-бюджета G3 Perf A:** обе точки **валидны** (сырой APC, CSV 25 с / 2500 строк, `gpu-metrics` отработал). По циклам и frameAvg — **в лимите**. **Не хватает** только доверия к **absolute activeMHz** (шаблон `with-metrics` без частоты Mali в CSV → ~166 МГц и флаг `INVALID activeMHz below 600`; на G2 reexport та же пометка). `clockMHz` / `utilization` / `computePerFrame` по skill остаются `na`.

**Streamline — невалидные / исторические** (release APK или пустой APC, **не** для бюджета):

| Артефакт | Путь |
| --- | --- |
| APC A1/A2 (дек.) | `Capture_G3_Perf_A1.apc`, `Capture_G3_Perf_A2.apc` — `0000000000`=0, `[-1]` |
| Логи | [`Capture_G3_Perf_A1-log.txt`](../MEASURE/b81c27f-00d5d5da/g3-perf/Capture_G3_Perf_A1-log.txt), [`Capture_G3_Perf_A2-log.txt`](../MEASURE/b81c27f-00d5d5da/g3-perf/Capture_G3_Perf_A2-log.txt) |

Повторный **только экспорт** `-report` (без телефона, без нового capture), 2026-12-24:

```text
"F:\streamline\Streamline-cli.exe" -report "<APC>" -timeline=Capture_G3_Perf_A1.csv -scale 100 -start 60 -stop 85 -default-template with-metrics -format csv -output "Tools/s10/out"
```

| APC | Код | CSV в `g3-perf/` | Лог экспорта |
| --- | --- | --- | --- |
| A1 | 1 | **нет** | [`Capture_G3_Perf_A1-export-log.txt`](../MEASURE/b81c27f-00d5d5da/g3-perf/Capture_G3_Perf_A1-export-log.txt) |
| A2 | 1 | **нет** | [`Capture_G3_Perf_A2-export-log.txt`](../MEASURE/b81c27f-00d5d5da/g3-perf/Capture_G3_Perf_A2-export-log.txt) |

На **обеих** командах `-report`: `Invalid control code [-1]`, `Failed` (данные APC не разбираются Streamline 9.9 — та же ошибка, что при live capture). **`gpu-metrics.ps1` по G3 CSV не запускался**.

**Контроль CLI (2026-12-24, без телефона):** повторный `-report` по заведомо рабочему `C:\Users\User\Documents\Streamline\Capture_G2_G2_Fire_A1.apc` тем же `F:\streamline\Streamline-cli.exe` **9.9.0.v20260901_1940** — **код 0**, CSV [`Capture_G2_G2_Fire_A1-reexport.csv`](../MEASURE/b81c27f-00d5d5da/g3-perf/Capture_G2_G2_Fire_A1-reexport.csv) (1 214 480 байт, окно 25 с). Исходный [`f1b7b90-b4b653f0/g2-streamline/Capture_G2_G2_Fire_A1.csv`](../MEASURE/f1b7b90-b4b653f0/g2-streamline/Capture_G2_G2_Fire_A1.csv) не трогали. Лог: [`Capture_G2_G2_Fire_A1-reexport-log.txt`](../MEASURE/b81c27f-00d5d5da/g3-perf/Capture_G2_G2_Fire_A1-reexport-log.txt). `gpu-metrics` на reexport: [`Capture_G2_G2_Fire_A1-reexport-gpu-metrics.csv`](../MEASURE/b81c27f-00d5d5da/g3-perf/Capture_G2_G2_Fire_A1-reexport-gpu-metrics.csv) — `gpuCyclesPerFrame≈2 992 931`, **`INVALID activeMHz below 600`** (как в G2).

| | G2 Fire A1 APC | G3 Perf A1 APC |
| --- | --- | --- |
| `0000000000` (сырые кадры) | ~21 МБ | **0 байт** |
| Каталоги `report/`, `report-new/`, `db` | есть | **нет** |
| Live capture (дек.) | без `[-1]` в типичном логе | `Invalid control code [-1]` при `-capture` |
| `-report` сейчас | ок | `[-1]` |

Вывод: **CLI и шаблон with-metrics исправны**; G3 APC **пустой/битый на диске** (`0000000000`=0), а не «сломан только экспорт».

**Повтор захвата Dev APK (2026-12-24):** `Build/mk_gameG3_dev.apk` → `Capture_G3_Perf_A_Dev1.apc` — снова **`[-1]`** на `-capture`, **0 байт** сырых кадров, CSV **нет**. Логи: [`Capture_G3_Perf_A_Dev1-capture-cli.log`](../MEASURE/b81c27f-00d5d5da/g3-perf/Capture_G3_Perf_A_Dev1-capture-cli.log), [`Capture_G3_Perf_A_Dev1-diagnosis.txt`](../MEASURE/b81c27f-00d5d5da/g3-perf/Capture_G3_Perf_A_Dev1-diagnosis.txt). `gpu-metrics` **не запускался**. Диагностика: связка **Streamline 9.9 / gator на S10** (не сцена G3 и не только release APK).

**Контроль G2 Perf A на той же Dev APK (2026-12-25):** `Capture_G2_Perf_A_Ctrl_Dev.apc` — те же **`[-1]`**, **`0000000000` = 0**, **CSV нет**. Команда и CLI: [`Capture_G2_Perf_A_Ctrl_Dev-capture-cli.log`](../MEASURE/b81c27f-00d5d5da/g3-perf/Capture_G2_Perf_A_Ctrl_Dev-capture-cli.log). Сводка: [`Capture_G2_Perf_A_Ctrl_Dev-diagnosis.txt`](../MEASURE/b81c27f-00d5d5da/g3-perf/Capture_G2_Perf_A_Ctrl_Dev-diagnosis.txt). Logcat в [`Capture_G2_Perf_A_Ctrl_Dev-log.txt`](../MEASURE/b81c27f-00d5d5da/g3-perf/Capture_G2_Perf_A_Ctrl_Dev-log.txt) пустой (сцена **не подтверждена** в этом артефакте). Сравнение с успешным [`f1b7b90-b4b653f0/g2-streamline/Capture_G2_G2_Fire_A1-log.txt`](../MEASURE/f1b7b90-b4b653f0/g2-streamline/Capture_G2_G2_Fire_A1-log.txt): там **~21 МБ** сырых кадров, полный `M3D_PERF` и `devbuild=1`. **Повторный захват G3 не делать** до починки live gator; отличие G2/G3 по сцене не ищем — оба падают одинаково.

Harness (для справки):

```text
powershell -File Tools/s10/run-series.ps1 -Scene InkTide_G3_Perf -Series "A A A" -Tag G3
powershell -File Tools/s10/capture-streamline.ps1 -Scene InkTide_G3_Perf -Mode A -ApcName Capture_G3_Perf_A1.apc -FixtureOut DOC/MEASURE/b81c27f-00d5d5da/g3-perf/Capture_G3_Perf_A1.csv
```

### Отклонения

| Тема | Факт |
| --- | --- |
| `devbuild=0` | Точки `run-series` invalid; frameAvg взяты из DONE вручную |
| Автопоражение < 300 с | Сегменты 60–180 / 180–300 пустые |
| Streamline CSV | **Зачёт:** A1/A2 VerifiedDev (Development APK). **Невалид:** старые A1/A2/Dev1, G2 Ctrl на Release — `[-1]`/пустой APC. **MHz:** только относительные циклы; `activeMHz` из шаблона — `INVALID <600` |
| Ручная 5-мин партия | Не снималась агентом — ожидается владелец |
