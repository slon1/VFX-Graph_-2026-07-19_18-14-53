# G4 Perf — подготовка сцены стресс-теста (Ember)

Ветка `feature/ink-tide`. Сборка APK и запуск на S10 — по отдельному указанию владельца (здесь не делались). Сцены `InkTide_G4_Play` и `InkTide_G3_Perf` не тронуты; сцена Perf после проверок чиста (`isDirty=false`).

## Что сделано

- **Сцена** `Assets/InkTide/Scenes/InkTide_G4_Perf.unity` — по образцу G3 Perf: камера (ortho 22.5), FPSDisplay-харнесс (режим A: warmup/measure/autorun/quit), хост `InkTide G4 Perf` (SimulationWorld + InkFireController + InkMatchController + InkBeaconVisual + InkPerfLoop + InkG4PerfDriver). Добавлена в Build Settings. Создаётся меню `Tools/InkTide/Create G4 Perf Scene` (`InkTideG4PerfTools`).
- **Эффект** `Assets/InkTide/Effects/InkTide_G4_Perf.asset` — копия G4 Play ассета (актуальные пассы и рендер G4, 27 пассов), отдельный экземпляр: правки пула его не портят и Play-ассет не трогают.
- **Компоновка как G3 Perf:** трёхсекундный цикл, петля и огонь в (−18, 0), маяк в (0, 0) радиус 3 м, рост выключен (`beaconGrowthTrial=false`). Матч в режиме `perfLoad`: стартует в Phase.Match, игровых волн нет, при HP=0 нагрузка продолжается (поражение и тайм-аут подавлены самим `perfLoad`).
- **Огонь и поле:** радиус огня 5 м, заряд 0,5 с (при включённом trial-поле `ActiveChargeSeconds` = 0,5 штатно), отталкивание при вспышке с затуханием до конца горения, сила 10 / радиус 10 м / край 0,25 (дефолты ребаланса на компоненте матча).
- **Драйвер** `InkG4PerfDriver`: раз в цикл — тап огня в центре петли и асинхронный подсчёт живых (TeamId ≤ 1); в 2,4 с цикла — пополнение до цели обычным GPU-спавном (`MixTeams=1`, `MixPeriod=10`, т.е. состав G4 с 10% скоростных). Начальное заполнение — тот же GPU-спавн на цель после очистки исходного роя источника (все team 0), подготовка в первом Update (матч пересобирает мир в своём Start). Подсчёт — асинхронное чтение буфера раз в цикл; в редакторе пиков кадра на нём не видно (замеры — по логам циклов; на устройстве смотреть совпадение пиков с refill-строками).

## Параметры запуска (одна APK)

Аргументы в `PerfArgs`: `-m3d_g4_pool <N>` и `-m3d_g4_live <N>`. Без аргументов — 10000 / 10000. Валидация разрешённой пары: `0 < live ≤ pool ≤ 200000` (лимит поднят 2026-12-26 после точки 100k на S10). Невалидное значение (не число, ≤0, live > pool, pool > 200000, нет значения) → строка `INK_G4_PERF_ERROR reason=...`, спавн/огонь/пополнение не запускаются, FPSDisplay отключается (зачётное окно не стартует), арена пуста.

Размер пула применяется в Awake драйвера (execution order −1000) на runtime-клоне эффекта (`useRuntimeCopy`), пропорционально по четырём спавнам источника, — до первого `SimulationWorld.Build`. Цель живых действует при начальном заполнении и пополнении.

Команда запуска (режим A, как `Tools/s10/run-g3-perf-point.ps1`, сцена заменена):

```
adb shell "am start -n com.slonInc.vfx/com.unity3d.player.UnityPlayerGameActivity -e unity '-m3d_force 1 -m3d_render 1 -m3d_maxn 48 -m3d_warmup <WARMUP> -m3d_measure <MEASURE> -m3d_autorun -m3d_quit -m3d_tag <TAG> -m3d_scene InkTide_G4_Perf -m3d_g4_pool <POOL> -m3d_g4_live <LIVE>'"
```

Для точек стресса обычно `POOL = LIVE = N`; сцена `-m3d_scene InkTide_G4_Perf` работает и одиночно.

## Проверки в редакторе (Play, override вместо аргументов)

Одноразовый editor override: `InkG4PerfDriver.SetEditorOverride(pool, live)` (SessionState, потребляется один раз на старте Play).

1. **20000/12000:** `allocPool=20000`, циклы 1–2 `live=12000 target=12000`, дальше огонь убивает тысячи за тап, пополнение возвращает к цели:
```
SimulationWorld: effect 'InkTide_G4_Perf' ready (20000 points, 5 fields, source 'Swarm', 27 passes).
INK_G4_PERF start reqPool=20000 allocPool=20000 reqLive=12000 charge=0.5 fireRadius=5 fieldStr=10 fieldRad=10 fieldEdge=0.25
INK_G4_PERF fill prepared target=12000
INK_G4_PERF fill queued=12000 remaining=0 seed=700000
INK_G4_PERF cycle=1 live=12000 target=12000 fireShare=0.705 beacon=0 refill=0
INK_G4_PERF tap cycle=9 ok=1 live=11461
INK_G4_PERF refill live=10156 need=1844 seed=800007 queued=1
INK_G4_PERF cycle=9 live=11667 target=12000 fireShare=0.67 beacon=29778 refill=7
```
2. **Дефолт без аргументов/override:** `allocPool=10000`, `live≈10000`, тапы `ok=1` каждый цикл; нагрузка идёт и при `hp=0` (строки `INK_G3 beacon hit ... hp=0` в том же прогоне — матч не останавливается).
3. **Невалидный 10000/20000:** `INK_G4_PERF_ERROR reason=g4_live=20000 exceeds g4_pool=10000 reqPool=10000 reqLive=20000`, ни одной строки `INK_G4_PERF fill/tap/cycle` и ни одной `M3D_PERF` (FPSDisplay отключён).

Тесты: `PerfArgsTests` — pass (включая новые на `-m3d_g4_pool/-m3d_g4_live`: дефолты, пара, live>pool, только live выше дефолтного пула, pool>лимит, нечисло/ноль/отрицательное/без значения); `InkTideG4Tests.Perf_RescaleSpawnsSumsExactlyToPool` и `Perf_MakePerfSpawnUsesTenthFastShare` — pass.

## Расширение пула до 200000 (2026-12-26)

`PerfArgs.MaxG4PerfPool` поднят 100000 → **200000** (дефолт и валидация пары прежние). Тесты границы: `Parse_G4PerfPoolAtMax_IsAccepted` (200000/200000 — без ошибки) и `Parse_G4PerfPoolAboveMax_IsError` (200001) — pass (фильтр `Parse_G4Perf` 7/7).

Редакторная проверка `pool=live=200000` (override, Play): аллокация ровно 200000, стартовое заполнение **одним запросом** дало ровно 200000 живых — воспроизводимого недобора нет, **чанки не понадобились**, `PumpInitialFill` не менялся. Огонь за цикл на этом масштабе убивает десятки тысяч (петля захватывает большую часть роя), пополнение возвращает численность к цели каждый цикл; отдельного недобора циклового пополнения не видно — срезы на границах циклов 10–21: live 177972–193713 при цели 200000 (тот же внутрицикловый провал, что и на меньших пулах):

```
SimulationWorld: effect 'InkTide_G4_Perf' ready (200000 points, 5 fields, source 'Swarm', 27 passes).
INK_G4_PERF start reqPool=200000 allocPool=200000 reqLive=200000 charge=0.5 fireRadius=5 fieldStr=10 fieldRad=10 fieldEdge=0.25
INK_G4_PERF fill queued=200000 remaining=0 seed=700000
INK_G4_PERF cycle=1 live=200000 target=200000 fireShare=0.705 beacon=0 refill=0
INK_G4_PERF cycle=2 live=200000 target=200000 fireShare=0.672 beacon=0 refill=0
INK_G4_PERF refill live=198878 need=1122 seed=800001 queued=1
INK_G4_PERF cycle=3 live=186706 target=200000 fireShare=0.677 beacon=13329 refill=1
INK_G4_PERF tap cycle=3 ok=1 live=106044
INK_G4_PERF cycle=21 live=187719 target=200000 fireShare=0.665 beacon=897305 refill=19
```

Команда для Composer прежняя (см. выше); контрольная точка 100k на новой APK — по ТЗ Composer. Запуск FPS на S10 остаётся замером Composer.

## Оговорки для Composer

- Внутри цикла число живых колеблется: огонь в центре петли убивает захваченный рой тысячами, пополнение — раз в цикл в его конце. Цикловая строка `live=` — срез на границе цикла; для оценки нагрузки смотреть также `refill live=` (минимумы перед пополнением).
- Один запрос пополнения на весь `need` (проверено до 12000): принят полностью; для больших точек следить за `queued=1` и фактическим `live` в следующих циклах.
- Подсчёт живых — асинхронный; если на устройстве будут видны периодические пики кадра, сверить их метки со строками `INK_G4_PERF refill` (раз в 3 с цикла).
